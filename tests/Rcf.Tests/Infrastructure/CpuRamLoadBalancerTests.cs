using Rcf.Domain.Workers;
using Rcf.Infrastructure.Balancing;

namespace Rcf.Tests.Infrastructure;

public class CpuRamLoadBalancerTests
{
    private static readonly DateTimeOffset Now = TestData.Start;
    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(15);
    private readonly CpuRamLoadBalancer _balancer = new();

    [Fact]
    public void SelectWorker_EmptyList_ReturnsNull()
    {
        Assert.Null(_balancer.SelectWorker(Array.Empty<WorkerNode>(), Now, Ttl));
    }

    [Fact]
    public void SelectWorker_NullList_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => _balancer.SelectWorker(null!, Now, Ttl));
    }

    [Fact]
    public void SelectWorker_ChoosesLowestScore()
    {
        var heavy = TestData.OnlineWorker("heavy", 90, 900, 1000, 1, 4, Now);
        var light = TestData.OnlineWorker("light", 10, 100, 1000, 0, 4, Now);
        var middle = TestData.OnlineWorker("middle", 40, 500, 1000, 0, 4, Now);

        var selected = _balancer.SelectWorker(new[] { heavy, light, middle }, Now, Ttl);

        Assert.Same(light, selected);
    }

    [Fact]
    public void SelectWorker_ActiveCommandsIncreaseScore()
    {
        var loaded = TestData.OnlineWorker("loaded", 10, 100, 1000, 3, 4, Now);
        var free = TestData.OnlineWorker("free", 30, 100, 1000, 0, 4, Now);

        var selected = _balancer.SelectWorker(new[] { loaded, free }, Now, Ttl);

        Assert.Same(free, selected);
    }

    [Fact]
    public void SelectWorker_SkipsUnavailableWorkers()
    {
        var offline = TestData.OnlineWorker("offline", 0, 0, 1000, 0, 4, Now);
        offline.SetConnected(false, null, Now);
        var full = TestData.OnlineWorker("full", 0, 0, 1000, 2, 2, Now);
        var stale = TestData.OnlineWorker("stale", 0, 0, 1000, 0, 2, Now.AddSeconds(-30));
        var available = TestData.OnlineWorker("available", 95, 950, 1000, 1, 2, Now);

        var selected = _balancer.SelectWorker(new[] { offline, full, stale, available }, Now, Ttl);

        Assert.Same(available, selected);
    }

    [Fact]
    public void SelectWorker_AllUnavailable_ReturnsNull()
    {
        var full = TestData.OnlineWorker("full", 0, 0, 1000, 2, 2, Now);

        Assert.Null(_balancer.SelectWorker(new[] { full }, Now, Ttl));
    }
}
