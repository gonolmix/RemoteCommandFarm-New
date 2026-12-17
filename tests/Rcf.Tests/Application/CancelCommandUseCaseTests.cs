using Rcf.Application.Dto.CommandDtos;
using Rcf.Domain.Commands;

namespace Rcf.Tests.Application;

public class CancelCommandUseCaseTests
{
    [Fact]
    public async Task Execute_UnknownCommand_ReturnsNotFound()
    {
        var harness = new UseCaseHarness();
        var commandId = Guid.NewGuid();

        var result = await harness.Cancel.ExecuteAsync(new CancelCommandRequest(commandId, "c"));

        Assert.False(result.Success);
        Assert.Equal("Команда не найдена.", result.Message);
        var response = Assert.Single(harness.ClientGateway.CancelResponses);
        Assert.Equal(commandId, response.CommandId);
        Assert.False(response.Success);
    }

    [Fact]
    public async Task Execute_DispatchedCommand_SendsCancelToWorker()
    {
        var harness = new UseCaseHarness();
        var worker = await harness.AddOnlineWorkerAsync("w", 10);
        var submit = await harness.Submit.ExecuteAsync(new SubmitCommandRequest("ping", null, "c"));

        var result = await harness.Cancel.ExecuteAsync(new CancelCommandRequest(submit.CommandId!.Value, "c"));

        Assert.True(result.Success);
        Assert.Equal("Запрос отмены отправлен исполнителю.", result.Message);
        var cancel = Assert.Single(harness.WorkerGateway.Cancelled);
        Assert.Equal(worker.Id, cancel.WorkerId);
        Assert.Equal(submit.CommandId, cancel.CommandId);
        var stored = await harness.Commands.GetByIdAsync(submit.CommandId.Value);
        Assert.True(stored!.IsCancellationRequested);
    }

    [Fact]
    public async Task Execute_NotDispatchedCommand_CancelsLocally()
    {
        var harness = new UseCaseHarness();
        var command = CommandExecution.Create("ping", null, "c", harness.Time.UtcNow);
        await harness.Commands.AddAsync(command);

        var result = await harness.Cancel.ExecuteAsync(new CancelCommandRequest(command.Id, "c"));

        Assert.True(result.Success);
        Assert.Equal("Команда отменена до отправки исполнителю.", result.Message);
        Assert.Equal(CommandStatus.Cancelled, command.Status);
        Assert.Empty(harness.WorkerGateway.Cancelled);
        Assert.Single(harness.Log.Entries);
    }

    [Fact]
    public async Task Execute_FinishedCommand_ReturnsError()
    {
        var harness = new UseCaseHarness();
        var command = CommandExecution.Create("ping", null, "c", harness.Time.UtcNow);
        command.Complete(0, "", "", harness.Time.UtcNow);
        await harness.Commands.AddAsync(command);

        var result = await harness.Cancel.ExecuteAsync(new CancelCommandRequest(command.Id, "c"));

        Assert.False(result.Success);
        Assert.Equal("Команда уже находится в состоянии Completed.", result.Message);
    }

    [Fact]
    public async Task Execute_GatewayError_ReturnsError()
    {
        var harness = new UseCaseHarness();
        await harness.AddOnlineWorkerAsync("w", 10);
        var submit = await harness.Submit.ExecuteAsync(new SubmitCommandRequest("ping", null, "c"));
        harness.WorkerGateway.FailWith = new InvalidOperationException("нет связи");

        var result = await harness.Cancel.ExecuteAsync(new CancelCommandRequest(submit.CommandId!.Value, "c"));

        Assert.False(result.Success);
        Assert.Contains("нет связи", result.Message);
    }
}
