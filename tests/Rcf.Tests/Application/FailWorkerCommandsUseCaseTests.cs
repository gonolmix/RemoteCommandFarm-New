using Rcf.Application.Dto.CommandDtos;
using Rcf.Domain.Commands;

namespace Rcf.Tests.Application;

public class FailWorkerCommandsUseCaseTests
{
    [Fact]
    public async Task Execute_MarksActiveCommandsOfWorkerAsLost()
    {
        var harness = new UseCaseHarness();
        var worker = await harness.AddOnlineWorkerAsync("w", 10, 0, 5);
        var first = await harness.Submit.ExecuteAsync(new SubmitCommandRequest("a", null, "c1"));
        var second = await harness.Submit.ExecuteAsync(new SubmitCommandRequest("b", null, "c2"));

        await harness.FailWorker.ExecuteAsync(worker.Id, "Исполнитель отключился.", CommandStatus.WorkerLost);

        Assert.Equal(CommandStatus.WorkerLost, (await harness.Commands.GetByIdAsync(first.CommandId!.Value))!.Status);
        Assert.Equal(CommandStatus.WorkerLost, (await harness.Commands.GetByIdAsync(second.CommandId!.Value))!.Status);
        Assert.Equal(2, harness.ClientGateway.Results.Count);
        Assert.All(harness.ClientGateway.Results, item => Assert.Equal(CommandStatus.WorkerLost, item.Result.Status));
    }

    [Fact]
    public async Task Execute_UnsupportedStatus_UsesFailed()
    {
        var harness = new UseCaseHarness();
        var worker = await harness.AddOnlineWorkerAsync("w", 10);
        var submit = await harness.Submit.ExecuteAsync(new SubmitCommandRequest("a", null, "c"));

        await harness.FailWorker.ExecuteAsync(worker.Id, "сбой", CommandStatus.Completed);

        var stored = await harness.Commands.GetByIdAsync(submit.CommandId!.Value);
        Assert.Equal(CommandStatus.Failed, stored!.Status);
        Assert.Equal("сбой", stored.Error);
    }

    [Fact]
    public async Task Execute_DoesNotTouchOtherWorkers()
    {
        var harness = new UseCaseHarness();
        await harness.AddOnlineWorkerAsync("w", 10);
        var submit = await harness.Submit.ExecuteAsync(new SubmitCommandRequest("a", null, "c"));

        await harness.FailWorker.ExecuteAsync(Guid.NewGuid(), "сбой", CommandStatus.WorkerLost);

        var stored = await harness.Commands.GetByIdAsync(submit.CommandId!.Value);
        Assert.Equal(CommandStatus.Dispatched, stored!.Status);
        Assert.Empty(harness.ClientGateway.Results);
    }

    [Fact]
    public async Task Execute_EmptyWorkerId_DoesNothing()
    {
        var harness = new UseCaseHarness();

        await harness.FailWorker.ExecuteAsync(Guid.Empty, "сбой", CommandStatus.WorkerLost);

        Assert.Empty(harness.Log.Entries);
    }
}
