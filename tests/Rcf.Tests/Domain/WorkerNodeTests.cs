using Rcf.Domain.Workers;

namespace Rcf.Tests.Domain;

public class WorkerNodeTests
{
    private static readonly DateTimeOffset Now = TestData.Start;
    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(15);

    [Fact]
    public void Register_SetsInitialState()
    {
        var id = Guid.NewGuid();

        var worker = WorkerNode.Register(id, "  worker-1 ", 3, Now);

        Assert.Equal(id, worker.Id);
        Assert.Equal("worker-1", worker.Name);
        Assert.Equal(3, worker.MaxParallelCommands);
        Assert.Equal(WorkerStatus.Unknown, worker.Status);
        Assert.False(worker.IsConnected);
        Assert.Equal(Now, worker.RegisteredAtUtc);
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("  ", 1)]
    [InlineData("w", 0)]
    [InlineData("w", -2)]
    public void Register_InvalidArguments_Throw(string name, int maxParallel)
    {
        Assert.Throws<ArgumentException>(() => WorkerNode.Register(Guid.NewGuid(), name, maxParallel, Now));
    }

    [Fact]
    public void SetConnected_True_MakesWorkerOnline()
    {
        var worker = WorkerNode.Register(Guid.NewGuid(), "w", 2, Now);

        worker.SetConnected(true, "s1", Now);

        Assert.True(worker.IsConnected);
        Assert.Equal("s1", worker.SessionId);
        Assert.Equal(WorkerStatus.Online, worker.Status);
    }

    [Fact]
    public void SetConnected_False_MakesWorkerOffline()
    {
        var worker = WorkerNode.Register(Guid.NewGuid(), "w", 2, Now);
        worker.SetConnected(true, "s1", Now);

        worker.SetConnected(false, null, Now.AddSeconds(1));

        Assert.False(worker.IsConnected);
        Assert.Equal(WorkerStatus.Offline, worker.Status);
        Assert.Equal(Now.AddSeconds(1), worker.LastStateChangeAtUtc);
    }

    [Fact]
    public void MarkUnreachable_MakesWorkerOffline()
    {
        var worker = TestData.OnlineWorker("w", 10, 100, 1000, 0, 2, Now);

        worker.MarkUnreachable(Now.AddSeconds(1));

        Assert.False(worker.IsConnected);
        Assert.Equal(WorkerStatus.Offline, worker.Status);
    }

    [Fact]
    public void UpdateHeartbeat_StoresMetrics()
    {
        var id = Guid.NewGuid();
        var worker = WorkerNode.Register(id, "w", 4, Now);
        worker.SetConnected(true, "s", Now);

        worker.UpdateHeartbeat(new HeartbeatSnapshot(id, 25.5, 512, 2048, 1, 7, Now), Now.AddSeconds(1));

        Assert.Equal(25.5, worker.CpuPercent);
        Assert.Equal(512, worker.RamUsedMb);
        Assert.Equal(2048, worker.RamTotalMb);
        Assert.Equal(1, worker.ActiveCommands);
        Assert.Equal(7, worker.LastHeartbeatSequence);
        Assert.Equal(Now.AddSeconds(1), worker.LastHeartbeatAtUtc);
    }

    [Fact]
    public void UpdateHeartbeat_ForeignWorkerId_IsIgnored()
    {
        var worker = WorkerNode.Register(Guid.NewGuid(), "w", 4, Now);

        worker.UpdateHeartbeat(new HeartbeatSnapshot(Guid.NewGuid(), 99, 1, 2, 3, 1, Now), Now);

        Assert.Equal(0, worker.CpuPercent);
        Assert.Null(worker.LastHeartbeatAtUtc);
    }

    [Fact]
    public void UpdateHeartbeat_OldSequence_IsIgnored()
    {
        var id = Guid.NewGuid();
        var worker = WorkerNode.Register(id, "w", 4, Now);
        worker.UpdateHeartbeat(new HeartbeatSnapshot(id, 10, 1, 2, 0, 5, Now), Now);

        worker.UpdateHeartbeat(new HeartbeatSnapshot(id, 90, 1, 2, 0, 4, Now), Now.AddSeconds(1));

        Assert.Equal(10, worker.CpuPercent);
        Assert.Equal(5, worker.LastHeartbeatSequence);
    }

    [Fact]
    public void CanAcceptCommands_FreshOnlineWorker_ReturnsTrue()
    {
        var worker = TestData.OnlineWorker("w", 10, 100, 1000, 0, 2, Now);

        Assert.True(worker.CanAcceptCommands(Now.AddSeconds(5), Ttl));
    }

    [Fact]
    public void CanAcceptCommands_WithoutHeartbeat_ReturnsFalse()
    {
        var worker = WorkerNode.Register(Guid.NewGuid(), "w", 2, Now);
        worker.SetConnected(true, "s", Now);

        Assert.False(worker.CanAcceptCommands(Now, Ttl));
    }

    [Fact]
    public void CanAcceptCommands_ExpiredHeartbeat_ReturnsFalse()
    {
        var worker = TestData.OnlineWorker("w", 10, 100, 1000, 0, 2, Now);

        Assert.False(worker.CanAcceptCommands(Now.AddSeconds(16), Ttl));
    }

    [Fact]
    public void CanAcceptCommands_FullWorker_ReturnsFalse()
    {
        var worker = TestData.OnlineWorker("w", 10, 100, 1000, 2, 2, Now);

        Assert.False(worker.CanAcceptCommands(Now, Ttl));
    }

    [Fact]
    public void CanAcceptCommands_DisconnectedWorker_ReturnsFalse()
    {
        var worker = TestData.OnlineWorker("w", 10, 100, 1000, 0, 2, Now);
        worker.SetConnected(false, null, Now);

        Assert.False(worker.CanAcceptCommands(Now, Ttl));
    }

    [Fact]
    public void GetRamPercent_ZeroTotal_ReturnsZero()
    {
        var worker = WorkerNode.Register(Guid.NewGuid(), "w", 2, Now);

        Assert.Equal(0, worker.GetRamPercent());
    }

    [Fact]
    public void GetLoadScore_UsesWeightedFormula()
    {
        var worker = TestData.OnlineWorker("w", 50, 256, 1024, 2, 4, Now);

        Assert.Equal(25, worker.GetRamPercent(), 6);
        Assert.Equal(50 * 0.6 + 25 * 0.4 + 2 * 10, worker.GetLoadScore(), 6);
    }

    [Fact]
    public void GetLoadScore_ClampsCpuAbove100()
    {
        var worker = TestData.OnlineWorker("w", 250, 0, 1000, 0, 4, Now);

        Assert.Equal(60, worker.GetLoadScore(), 6);
    }
}
