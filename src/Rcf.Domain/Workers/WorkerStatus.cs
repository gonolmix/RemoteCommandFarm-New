namespace Rcf.Domain.Workers;

/// <summary>
/// Статус исполнителя.
/// </summary>
public enum WorkerStatus
{
    Unknown = 0,
    Online = 1,
    Unhealthy = 2,
    Offline = 3,
    Draining = 4
}