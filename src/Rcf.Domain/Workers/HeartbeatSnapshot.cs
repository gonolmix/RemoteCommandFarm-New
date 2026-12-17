using System;

namespace Rcf.Domain.Workers;

/// <summary>
/// Снимок нагрузки исполнителя, полученный через heartbeat.
/// </summary>
public sealed record HeartbeatSnapshot(
    Guid WorkerId,
    double CpuPercent,
    double RamUsedMb,
    double RamTotalMb,
    int ActiveCommands,
    long Sequence,
    DateTimeOffset SentAtUtc);