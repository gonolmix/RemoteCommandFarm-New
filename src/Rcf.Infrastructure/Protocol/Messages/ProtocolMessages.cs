using System;

namespace Rcf.Infrastructure.Protocol.Messages;

/// <summary>
/// Общий ответ с ошибкой.
/// </summary>
public sealed record ErrorResponse(
    string Message);

/// <summary>
/// Запрос клиента на выполнение команды.
/// </summary>
public sealed record ExecuteCommandRequestPayload(
    string CommandText,
    int? TimeoutMs);

/// <summary>
/// Запрос клиента на отмену команды.
/// </summary>
public sealed record CancelCommandRequestPayload(
    Guid CommandId);

/// <summary>
/// Ответ клиенту: команда принята.
/// </summary>
public sealed record CommandAcceptedPayload(
    Guid CommandId,
    Guid? WorkerId);

/// <summary>
/// Ответ клиенту: результат команды.
/// </summary>
public sealed record CommandResultPayload(
    Guid CommandId,
    string Status,
    int? ExitCode,
    string? StdOut,
    string? StdErr,
    string? Error,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? FinishedAtUtc);

/// <summary>
/// Ответ клиенту на запрос отмены.
/// </summary>
public sealed record CancelCommandResponsePayload(
    Guid CommandId,
    bool Success,
    string? Message);

/// <summary>
/// Запрос регистрации исполнителя.
/// </summary>
public sealed record WorkerRegisterRequestPayload(
    Guid WorkerId,
    string Name,
    int MaxParallelCommands,
    string? Token);

/// <summary>
/// Ответ исполнителю на регистрацию.
/// </summary>
public sealed record WorkerRegisterResponsePayload(
    bool Success,
    string? Message);

/// <summary>
/// Диспетчер отправляет команду исполнителю.
/// </summary>
public sealed record WorkerExecuteCommandRequestPayload(
    Guid CommandId,
    string CommandText,
    int? TimeoutMs);

/// <summary>
/// Диспетчер отправляет исполнителю запрос отмены команды.
/// </summary>
public sealed record WorkerCancelCommandRequestPayload(
    Guid CommandId);

/// <summary>
/// Исполнитель отвечает на запрос отмены.
/// </summary>
public sealed record WorkerCancelCommandResponsePayload(
    Guid CommandId,
    bool Success,
    string? Message);

/// <summary>
/// Исполнитель возвращает результат команды диспетчеру.
/// </summary>
public sealed record WorkerCommandResultPayload(
    Guid WorkerId,
    Guid CommandId,
    string Status,
    int? ExitCode,
    string? StdOut,
    string? StdErr,
    string? Error,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? FinishedAtUtc);