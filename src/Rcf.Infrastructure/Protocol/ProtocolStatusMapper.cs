using Rcf.Domain.Commands;

namespace Rcf.Infrastructure.Protocol;

/// <summary>
/// Преобразователь статусов команды между доменом и протоколом.
/// </summary>
public static class ProtocolStatusMapper
{
    public static CommandStatus ToDomainStatus(string? status)
    {
        return status?.ToLowerInvariant() switch
        {
            "completed" => CommandStatus.Completed,
            "failed" => CommandStatus.Failed,
            "cancelled" => CommandStatus.Cancelled,
            "timeout" => CommandStatus.Timeout,
            "workerlost" => CommandStatus.WorkerLost,
            "running" => CommandStatus.Running,
            "dispatched" => CommandStatus.Dispatched,
            "received" => CommandStatus.Received,
            "queued" => CommandStatus.Queued,
            _ => CommandStatus.Failed
        };
    }

    public static string ToProtocolStatus(CommandStatus status)
    {
        return status switch
        {
            CommandStatus.Completed => "completed",
            CommandStatus.Failed => "failed",
            CommandStatus.Cancelled => "cancelled",
            CommandStatus.Timeout => "timeout",
            CommandStatus.WorkerLost => "workerlost",
            CommandStatus.Running => "running",
            CommandStatus.Dispatched => "dispatched",
            CommandStatus.Received => "received",
            CommandStatus.Queued => "queued",
            _ => "failed"
        };
    }
}