using Rcf.Domain.Commands;
using Rcf.Domain.Workers;
using Rcf.Infrastructure.Commands;
using Rcf.Infrastructure.Workers;

namespace Rcf.Tests.Infrastructure;

public class InMemoryStoresTests
{
    private static readonly DateTimeOffset Now = TestData.Start;

    [Fact]
    public async Task CommandStore_AddAndGet_ReturnsSameObject()
    {
        var store = new InMemoryActiveCommandStore();
        var command = CommandExecution.Create("dir", null, null, Now);

        await store.AddAsync(command);

        Assert.Same(command, await store.GetByIdAsync(command.Id));
        Assert.Null(await store.GetByIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task CommandStore_GetActiveByWorker_ReturnsOnlyActiveOfThatWorker()
    {
        var store = new InMemoryActiveCommandStore();
        var workerId = Guid.NewGuid();
        var dispatched = CommandExecution.Create("a", null, null, Now);
        dispatched.MarkDispatched(workerId, Now);
        var running = CommandExecution.Create("b", null, null, Now);
        running.MarkDispatched(workerId, Now);
        running.MarkRunning(Now);
        var finished = CommandExecution.Create("c", null, null, Now);
        finished.MarkDispatched(workerId, Now);
        finished.Complete(0, "", "", Now);
        var foreign = CommandExecution.Create("d", null, null, Now);
        foreign.MarkDispatched(Guid.NewGuid(), Now);
        foreach (var command in new[] { dispatched, running, finished, foreign })
        {
            await store.AddAsync(command);
        }

        var active = await store.GetActiveByWorkerAsync(workerId);

        Assert.Equal(2, active.Count);
        Assert.Contains(dispatched, active);
        Assert.Contains(running, active);
    }

    [Fact]
    public async Task CommandStore_NullCommand_Throws()
    {
        var store = new InMemoryActiveCommandStore();

        await Assert.ThrowsAsync<ArgumentNullException>(() => store.AddAsync(null!));
        await Assert.ThrowsAsync<ArgumentNullException>(() => store.UpdateAsync(null!));
    }

    [Fact]
    public async Task WorkerDirectory_UpsertAndGetAll()
    {
        var directory = new InMemoryWorkerDirectory();
        var first = WorkerNode.Register(Guid.NewGuid(), "a", 1, Now);
        var second = WorkerNode.Register(Guid.NewGuid(), "b", 1, Now);

        await directory.UpsertAsync(first);
        await directory.UpsertAsync(second);
        await directory.UpsertAsync(first);

        Assert.Equal(2, (await directory.GetAllAsync()).Count);
        Assert.Same(second, await directory.GetByIdAsync(second.Id));
    }

    [Fact]
    public async Task WorkerDirectory_SetConnectionState_ChangesWorker()
    {
        var directory = new InMemoryWorkerDirectory();
        var worker = WorkerNode.Register(Guid.NewGuid(), "a", 1, Now);
        await directory.UpsertAsync(worker);

        await directory.SetConnectionStateAsync(worker.Id, true, "s", Now);
        Assert.Equal(WorkerStatus.Online, worker.Status);

        await directory.SetConnectionStateAsync(worker.Id, false, null, Now);
        Assert.Equal(WorkerStatus.Offline, worker.Status);
    }

    [Fact]
    public async Task WorkerDirectory_SetConnectionStateForUnknown_DoesNothing()
    {
        var directory = new InMemoryWorkerDirectory();

        await directory.SetConnectionStateAsync(Guid.NewGuid(), true, "s", Now);

        Assert.Empty(await directory.GetAllAsync());
    }
}
