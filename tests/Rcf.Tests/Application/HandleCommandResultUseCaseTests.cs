using Rcf.Application.Dto;
using Rcf.Application.Dto.CommandDtos;
using Rcf.Domain.Commands;

namespace Rcf.Tests.Application;

public class HandleCommandResultUseCaseTests
{
    private static async Task<(UseCaseHarness Harness, Guid WorkerId, Guid CommandId)> DispatchAsync()
    {
        var harness = new UseCaseHarness();
        var worker = await harness.AddOnlineWorkerAsync("w", 10);
        var submit = await harness.Submit.ExecuteAsync(new SubmitCommandRequest("echo ok", null, "client-1"));
        return (harness, worker.Id, submit.CommandId!.Value);
    }

    private static CommandResultDto Result(Guid commandId, CommandStatus status, DateTimeOffset at)
    {
        return new CommandResultDto(commandId, status, 0, "ok", "", null, at, at.AddSeconds(1));
    }

    [Fact]
    public async Task Execute_CompletedResult_CompletesCommandAndNotifiesClient()
    {
        var (harness, workerId, commandId) = await DispatchAsync();

        await harness.HandleResult.ExecuteAsync(new HandleCommandResultRequest(workerId, Result(commandId, CommandStatus.Completed, harness.Time.UtcNow)));

        var stored = await harness.Commands.GetByIdAsync(commandId);
        Assert.Equal(CommandStatus.Completed, stored!.Status);
        Assert.Equal("ok", stored.StdOut);
        Assert.NotNull(stored.StartedAtUtc);
        var sent = Assert.Single(harness.ClientGateway.Results);
        Assert.Equal("client-1", sent.ClientId);
        Assert.Equal(commandId, sent.Result.CommandId);
        Assert.Contains(harness.Log.Entries, entry => entry.CommandId == commandId && entry.Status == CommandStatus.Completed);
    }

    [Theory]
    [InlineData(CommandStatus.Cancelled)]
    [InlineData(CommandStatus.Timeout)]
    [InlineData(CommandStatus.WorkerLost)]
    [InlineData(CommandStatus.Failed)]
    public async Task Execute_MapsFinalStatus(CommandStatus status)
    {
        var (harness, workerId, commandId) = await DispatchAsync();

        await harness.HandleResult.ExecuteAsync(new HandleCommandResultRequest(workerId, Result(commandId, status, harness.Time.UtcNow)));

        var stored = await harness.Commands.GetByIdAsync(commandId);
        Assert.Equal(status, stored!.Status);
    }

    [Fact]
    public async Task Execute_RunningResult_OnlyMarksRunning()
    {
        var (harness, workerId, commandId) = await DispatchAsync();

        await harness.HandleResult.ExecuteAsync(new HandleCommandResultRequest(workerId, Result(commandId, CommandStatus.Running, harness.Time.UtcNow)));

        var stored = await harness.Commands.GetByIdAsync(commandId);
        Assert.Equal(CommandStatus.Running, stored!.Status);
        Assert.Empty(harness.ClientGateway.Results);
    }

    [Fact]
    public async Task Execute_ResultFromAnotherWorker_IsIgnored()
    {
        var (harness, _, commandId) = await DispatchAsync();

        await harness.HandleResult.ExecuteAsync(new HandleCommandResultRequest(Guid.NewGuid(), Result(commandId, CommandStatus.Completed, harness.Time.UtcNow)));

        var stored = await harness.Commands.GetByIdAsync(commandId);
        Assert.Equal(CommandStatus.Dispatched, stored!.Status);
        Assert.Empty(harness.ClientGateway.Results);
    }

    [Fact]
    public async Task Execute_UnknownCommand_IsIgnored()
    {
        var harness = new UseCaseHarness();

        await harness.HandleResult.ExecuteAsync(new HandleCommandResultRequest(Guid.NewGuid(), Result(Guid.NewGuid(), CommandStatus.Completed, harness.Time.UtcNow)));

        Assert.Empty(harness.ClientGateway.Results);
        Assert.Empty(harness.Log.Entries);
    }

    [Fact]
    public async Task Execute_RepeatedResult_IsIgnored()
    {
        var (harness, workerId, commandId) = await DispatchAsync();
        var request = new HandleCommandResultRequest(workerId, Result(commandId, CommandStatus.Completed, harness.Time.UtcNow));

        await harness.HandleResult.ExecuteAsync(request);
        await harness.HandleResult.ExecuteAsync(request);

        Assert.Single(harness.ClientGateway.Results);
    }
}
