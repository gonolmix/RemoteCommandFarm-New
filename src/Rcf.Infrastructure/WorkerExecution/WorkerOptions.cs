using System;

namespace Rcf.Infrastructure.WorkerExecution;

/// <summary>
/// Настройки исполнителя.
/// </summary>
public sealed class WorkerOptions
{
    public Guid WorkerId { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = Environment.MachineName;

    public string DispatcherHost { get; set; } = "127.0.0.1";

    public int DispatcherTcpPort { get; set; } = 9000;

    public int DispatcherUdpPort { get; set; } = 9001;

    public int MaxParallelCommands { get; set; } = 2;

    public TimeSpan HeartbeatInterval { get; set; } = TimeSpan.FromSeconds(5);

    public string? Token { get; set; }

    public int DefaultTimeoutMs { get; set; } = 60_000;
}