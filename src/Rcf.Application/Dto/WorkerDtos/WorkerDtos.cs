using System;

namespace Rcf.Application.Dto;

/// <summary>
/// Запрос регистрации исполнителя.
/// </summary>
public sealed record RegisterWorkerRequest(
    Guid WorkerId,
    string Name,
    int MaxParallelCommands,
    string? SessionId);

/// <summary>
/// Ответ на регистрацию исполнителя.
/// </summary>
public sealed record RegisterWorkerResult(
    bool Success,
    string? Message);

/// <summary>
/// Данные входящего heartbeat.
/// </summary>
public sealed record ProcessHeartbeatRequest(
    Guid WorkerId,
    double CpuPercent,
    double RamUsedMb,
    double RamTotalMb,
    int ActiveCommands,
    long Sequence,
    DateTimeOffset SentAtUtc);

/// <summary>
/// Ответ обработки heartbeat.
/// </summary>
public sealed record ProcessHeartbeatResult(
    bool Success,
    string? Message);