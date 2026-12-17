using System;

namespace Rcf.Infrastructure.Protocol.Messages;

/// <summary>
/// Данные об одном исполнителе для ответа клиенту.
/// </summary>
public sealed record WorkerInfoPayload(
    Guid WorkerId,
    string Name,
    string Status,
    bool IsConnected,
    double CpuPercent,
    double RamUsedMb,
    double RamTotalMb,
    int ActiveCommands,
    int MaxParallelCommands,
    double LoadScore,
    DateTimeOffset? LastHeartbeatAtUtc);

/// <summary>
/// Ответ со списком исполнителей.
/// </summary>
public sealed record WorkersListResponsePayload(
    WorkerInfoPayload[] Workers);