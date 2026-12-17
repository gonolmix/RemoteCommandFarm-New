using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Rcf.Application.Abstractions;
using Rcf.Domain.Workers;

namespace Rcf.Infrastructure.Workers;

/// <summary>
/// Каталог исполнителей в оперативной памяти.
/// </summary>
public sealed class InMemoryWorkerDirectory : IWorkerDirectory
{
    private readonly ConcurrentDictionary<Guid, WorkerNode> _workers = new();

    public Task<WorkerNode?> GetByIdAsync(
        Guid workerId,
        CancellationToken ct = default)
    {
        _workers.TryGetValue(workerId, out var worker);

        return Task.FromResult(worker);
    }

    public Task<IReadOnlyCollection<WorkerNode>> GetAllAsync(
        CancellationToken ct = default)
    {
        IReadOnlyCollection<WorkerNode> workers = _workers.Values.ToList();

        return Task.FromResult(workers);
    }

    public Task UpsertAsync(
        WorkerNode worker,
        CancellationToken ct = default)
    {
        if (worker is null)
            throw new ArgumentNullException(nameof(worker));

        _workers.AddOrUpdate(
            worker.Id,
            worker,
            (_, existingWorker) => worker);

        return Task.CompletedTask;
    }

    public Task SetConnectionStateAsync(
        Guid workerId,
        bool isConnected,
        string? sessionId,
        DateTimeOffset atUtc,
        CancellationToken ct = default)
    {
        if (_workers.TryGetValue(workerId, out var worker))
        {
            worker.SetConnected(
                isConnected,
                sessionId,
                atUtc);
        }

        return Task.CompletedTask;
    }
}