using System;

namespace Rcf.Infrastructure.Client;

/// <summary>
/// Событие принятия команды диспетчером.
/// </summary>
public sealed record CommandAcceptedEventArgs(
    Guid CommandId,
    Guid? WorkerId);

/// <summary>
/// Событие получения результата команды.
/// </summary>
public sealed record CommandResultEventArgs(
    Guid CommandId,
    string Status,
    int? ExitCode,
    string? StdOut,
    string? StdErr,
    string? Error,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? FinishedAtUtc);

/// <summary>
/// Событие ответа на отмену команды.
/// </summary>
public sealed record CancelCommandResponseEventArgs(
    Guid CommandId,
    bool Success,
    string? Message);

/// <summary>
/// Событие ошибки от диспетчера.
/// </summary>
public sealed record DispatcherErrorEventArgs(
    string Message);

/// <summary>
/// Данные об одном исполнителе для клиентского интерфейса.
/// </summary>
public sealed record WorkerInfoEventArgs(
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
/// Событие получения списка исполнителей.
/// </summary>
public sealed record WorkersListEventArgs(
    IReadOnlyList<WorkerInfoEventArgs> Workers);