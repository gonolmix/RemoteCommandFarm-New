using System;
using Rcf.Domain.Commands;

namespace Rcf.Infrastructure.WorkerExecution;

/// <summary>
/// Результат выполнения команды исполнителем.
/// </summary>
public sealed record WorkerCommandResult(
    Guid CommandId,
    CommandStatus Status,
    int? ExitCode,
    string StdOut,
    string StdErr,
    string? Error,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset FinishedAtUtc);