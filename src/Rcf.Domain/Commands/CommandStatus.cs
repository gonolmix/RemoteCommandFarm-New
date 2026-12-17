namespace Rcf.Domain.Commands;

/// <summary>
/// Статус удалённой команды.
/// </summary>
public enum CommandStatus
{
    Unknown = 0,
    Received = 1,
    Queued = 2,
    Dispatched = 3,
    Running = 4,
    Completed = 5,
    Failed = 6,
    Cancelled = 7,
    Timeout = 8,
    WorkerLost = 9
}