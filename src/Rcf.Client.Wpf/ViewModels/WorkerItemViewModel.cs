using System;

namespace Rcf.Client.Wpf.ViewModels;

/// <summary>
/// Модель строки исполнителя в списке.
/// </summary>
public sealed class WorkerItemViewModel
{
    public Guid WorkerId { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;

    public bool IsConnected { get; init; }

    public double CpuPercent { get; init; }

    public double RamUsedMb { get; init; }

    public double RamTotalMb { get; init; }

    public int ActiveCommands { get; init; }

    public int MaxParallelCommands { get; init; }

    public double LoadScore { get; init; }

    public DateTimeOffset? LastHeartbeatAtUtc { get; init; }

    public string ShortId => WorkerId.ToString()[..8];

    public string CpuText => $"{CpuPercent:F1}";

    public string MemoryText => $"{RamUsedMb:F0}/{RamTotalMb:F0}";

    public string CommandsText => $"{ActiveCommands}/{MaxParallelCommands}";

    public string LoadScoreText => $"{LoadScore:F1}";

    public string LastHeartbeatText =>
        LastHeartbeatAtUtc?.ToLocalTime().ToString("HH:mm:ss") ?? "-";
}