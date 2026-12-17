using Rcf.Domain.Workers;

namespace Rcf.Application.Abstractions;

/// <summary>
/// Порт для доступа к зарегистрированным исполнителям.
/// </summary>
public interface IWorkerDirectory
{
    Task<WorkerNode?> GetByIdAsync(Guid workerId, CancellationToken ct = default);

    Task<IReadOnlyCollection<WorkerNode>> GetAllAsync(CancellationToken ct = default);

    Task UpsertAsync(WorkerNode worker, CancellationToken ct = default);

    Task SetConnectionStateAsync(
        Guid workerId,
        bool isConnected,
        string? sessionId,
        DateTimeOffset atUtc,
        CancellationToken ct = default);
}