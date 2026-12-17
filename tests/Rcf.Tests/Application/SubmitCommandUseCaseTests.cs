using Rcf.Application.Dto.CommandDtos;
using Rcf.Domain.Commands;

namespace Rcf.Tests.Application;

public class SubmitCommandUseCaseTests
{
    [Fact]
    public async Task Execute_SendsCommandToLeastLoadedWorker()
    {
        var harness = new UseCaseHarness();
        await harness.AddOnlineWorkerAsync("busy", 80);
        var idle = await harness.AddOnlineWorkerAsync("idle", 5);

        var result = await harness.Submit.ExecuteAsync(new SubmitCommandRequest("hostname", null, "client-1"));

        Assert.True(result.Success);
        Assert.Equal(idle.Id, result.WorkerId);
        var sent = Assert.Single(harness.WorkerGateway.Executed);
        Assert.Equal(idle.Id, sent.WorkerId);
        Assert.Equal("hostname", sent.Text);
        Assert.Equal(result.CommandId, sent.CommandId);
    }

    [Fact]
    public async Task Execute_MarksCommandDispatchedAndNotifiesClient()
    {
        var harness = new UseCaseHarness();
        var worker = await harness.AddOnlineWorkerAsync("w", 10);

        var result = await harness.Submit.ExecuteAsync(new SubmitCommandRequest("ver", TimeSpan.FromSeconds(10), "client-1"));

        var stored = await harness.Commands.GetByIdAsync(result.CommandId!.Value);
        Assert.NotNull(stored);
        Assert.Equal(CommandStatus.Dispatched, stored!.Status);
        Assert.Equal(worker.Id, stored.WorkerId);
        Assert.Equal(TimeSpan.FromSeconds(10), stored.Timeout);
        var accepted = Assert.Single(harness.ClientGateway.Accepted);
        Assert.Equal("client-1", accepted.ClientId);
        Assert.Equal(result.CommandId, accepted.CommandId);
        Assert.Equal(worker.Id, accepted.WorkerId);
    }

    [Fact]
    public async Task Execute_WithoutClientId_DoesNotNotify()
    {
        var harness = new UseCaseHarness();
        await harness.AddOnlineWorkerAsync("w", 10);

        var result = await harness.Submit.ExecuteAsync(new SubmitCommandRequest("ver", null, null));

        Assert.True(result.Success);
        Assert.Empty(harness.ClientGateway.Accepted);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Execute_EmptyText_ReturnsError(string text)
    {
        var harness = new UseCaseHarness();
        await harness.AddOnlineWorkerAsync("w", 10);

        var result = await harness.Submit.ExecuteAsync(new SubmitCommandRequest(text, null, "c"));

        Assert.False(result.Success);
        Assert.Null(result.CommandId);
        Assert.Equal("Текст команды не может быть пустым.", result.ErrorMessage);
        Assert.Empty(harness.WorkerGateway.Executed);
    }

    [Fact]
    public async Task Execute_NoWorkers_FailsCommandAndWritesLog()
    {
        var harness = new UseCaseHarness();

        var result = await harness.Submit.ExecuteAsync(new SubmitCommandRequest("dir", null, "c"));

        Assert.False(result.Success);
        Assert.Equal("Нет доступных исполнителей.", result.ErrorMessage);
        var stored = await harness.Commands.GetByIdAsync(result.CommandId!.Value);
        Assert.Equal(CommandStatus.Failed, stored!.Status);
        var entry = Assert.Single(harness.Log.Entries);
        Assert.Equal(CommandStatus.Failed, entry.Status);
    }

    [Fact]
    public async Task Execute_OnlyStaleWorker_ReturnsNoWorkers()
    {
        var harness = new UseCaseHarness();
        await harness.AddOnlineWorkerAsync("old", 10);
        harness.Time.Advance(TimeSpan.FromSeconds(20));

        var result = await harness.Submit.ExecuteAsync(new SubmitCommandRequest("dir", null, "c"));

        Assert.False(result.Success);
        Assert.Equal("Нет доступных исполнителей.", result.ErrorMessage);
    }

    [Fact]
    public async Task Execute_GatewayError_FailsCommand()
    {
        var harness = new UseCaseHarness();
        var worker = await harness.AddOnlineWorkerAsync("w", 10);
        harness.WorkerGateway.FailWith = new InvalidOperationException("канал закрыт");

        var result = await harness.Submit.ExecuteAsync(new SubmitCommandRequest("dir", null, "c"));

        Assert.False(result.Success);
        Assert.Equal(worker.Id, result.WorkerId);
        Assert.Equal("Не удалось отправить команду исполнителю.", result.ErrorMessage);
        var stored = await harness.Commands.GetByIdAsync(result.CommandId!.Value);
        Assert.Equal(CommandStatus.Failed, stored!.Status);
        Assert.Contains("канал закрыт", stored.Error);
        Assert.Empty(harness.ClientGateway.Accepted);
    }

    [Fact]
    public async Task Execute_NullRequest_Throws()
    {
        var harness = new UseCaseHarness();

        await Assert.ThrowsAsync<ArgumentNullException>(() => harness.Submit.ExecuteAsync(null!));
    }
}
