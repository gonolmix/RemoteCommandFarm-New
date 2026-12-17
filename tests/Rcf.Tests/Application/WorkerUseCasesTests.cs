using Rcf.Application.Dto;
using Rcf.Domain.Workers;

namespace Rcf.Tests.Application;

public class WorkerUseCasesTests
{
    [Fact]
    public async Task Register_ValidRequest_AddsConnectedWorker()
    {
        var harness = new UseCaseHarness();
        var id = Guid.NewGuid();

        var result = await harness.Register.ExecuteAsync(new RegisterWorkerRequest(id, "worker-1", 3, "s1"));

        Assert.True(result.Success);
        Assert.Equal("Исполнитель зарегистрирован.", result.Message);
        var worker = await harness.Workers.GetByIdAsync(id);
        Assert.NotNull(worker);
        Assert.Equal("worker-1", worker!.Name);
        Assert.True(worker.IsConnected);
        Assert.Equal(WorkerStatus.Online, worker.Status);
        Assert.Equal("s1", worker.SessionId);
    }

    [Fact]
    public async Task Register_EmptyId_ReturnsError()
    {
        var harness = new UseCaseHarness();

        var result = await harness.Register.ExecuteAsync(new RegisterWorkerRequest(Guid.Empty, "w", 1, null));

        Assert.False(result.Success);
        Assert.Equal("Идентификатор исполнителя не может быть пустым.", result.Message);
    }

    [Fact]
    public async Task Register_EmptyName_ReturnsError()
    {
        var harness = new UseCaseHarness();

        var result = await harness.Register.ExecuteAsync(new RegisterWorkerRequest(Guid.NewGuid(), " ", 1, null));

        Assert.False(result.Success);
        Assert.Equal("Имя исполнителя не может быть пустым.", result.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Register_InvalidParallelLimit_ReturnsError(int maxParallel)
    {
        var harness = new UseCaseHarness();

        var result = await harness.Register.ExecuteAsync(new RegisterWorkerRequest(Guid.NewGuid(), "w", maxParallel, null));

        Assert.False(result.Success);
        Assert.Empty(await harness.Workers.GetAllAsync());
    }

    [Fact]
    public async Task Heartbeat_RegisteredWorker_UpdatesMetrics()
    {
        var harness = new UseCaseHarness();
        var id = Guid.NewGuid();
        await harness.Register.ExecuteAsync(new RegisterWorkerRequest(id, "w", 2, "s"));
        harness.Time.Advance(TimeSpan.FromSeconds(3));

        var result = await harness.Heartbeat.ExecuteAsync(new ProcessHeartbeatRequest(id, 33, 400, 1600, 1, 1, harness.Time.UtcNow));

        Assert.True(result.Success);
        var worker = await harness.Workers.GetByIdAsync(id);
        Assert.Equal(33, worker!.CpuPercent);
        Assert.Equal(1, worker.ActiveCommands);
        Assert.Equal(harness.Time.UtcNow, worker.LastHeartbeatAtUtc);
        Assert.True(worker.CanAcceptCommands(harness.Time.UtcNow, TimeSpan.FromSeconds(15)));
    }

    [Fact]
    public async Task Heartbeat_UnknownWorker_ReturnsError()
    {
        var harness = new UseCaseHarness();

        var result = await harness.Heartbeat.ExecuteAsync(new ProcessHeartbeatRequest(Guid.NewGuid(), 1, 1, 1, 0, 1, harness.Time.UtcNow));

        Assert.False(result.Success);
        Assert.Equal("Исполнитель не зарегистрирован.", result.Message);
    }

    [Fact]
    public async Task Heartbeat_EmptyId_ReturnsError()
    {
        var harness = new UseCaseHarness();

        var result = await harness.Heartbeat.ExecuteAsync(new ProcessHeartbeatRequest(Guid.Empty, 1, 1, 1, 0, 1, harness.Time.UtcNow));

        Assert.False(result.Success);
    }
}
