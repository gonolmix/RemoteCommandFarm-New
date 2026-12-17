using Rcf.Domain.Workers;

namespace Rcf.Application.Abstractions;

/// <summary>
/// Порт выбора наименее загруженного исполнителя.
/// </summary>
public interface ILoadBalancer
{
    WorkerNode? SelectWorker(
        IReadOnlyCollection<WorkerNode> workers,
        DateTimeOffset now,
        TimeSpan heartbeatTtl);
}