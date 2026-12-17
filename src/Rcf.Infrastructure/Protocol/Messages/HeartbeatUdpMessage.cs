using System;

namespace Rcf.Infrastructure.Protocol.Messages;

/// <summary>
/// Сообщение heartbeat, отправляемое исполнителем по UDP.
/// </summary>
public sealed record HeartbeatUdpMessage(
    Guid WorkerId,
    double CpuPercent,
    double RamUsedMb,
    double RamTotalMb,
    int ActiveCommands,
    long Sequence,
    DateTimeOffset SentAtUtc);