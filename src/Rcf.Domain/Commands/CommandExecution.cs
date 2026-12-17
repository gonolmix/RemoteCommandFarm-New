using System;

namespace Rcf.Domain.Commands;

/// <summary>
/// Доменная сущность удалённой команды.
/// </summary>
public sealed class CommandExecution
{
    public Guid Id { get; private set; }

    public string CommandText { get; private set; } = string.Empty;

    public TimeSpan? Timeout { get; private set; }

    public string? ClientId { get; private set; }

    public Guid? WorkerId { get; private set; }

    public CommandStatus Status { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset? DispatchedAtUtc { get; private set; }

    public DateTimeOffset? StartedAtUtc { get; private set; }

    public DateTimeOffset? FinishedAtUtc { get; private set; }

    public int? ExitCode { get; private set; }

    public string? StdOut { get; private set; }

    public string? StdErr { get; private set; }

    public string? Error { get; private set; }

    public bool IsCancellationRequested { get; private set; }

    private CommandExecution(
        Guid id,
        string commandText,
        TimeSpan? timeout,
        string? clientId,
        DateTimeOffset createdAtUtc)
    {
        if (string.IsNullOrWhiteSpace(commandText))
            throw new ArgumentException("Текст команды не может быть пустым.", nameof(commandText));

        Id = id;
        CommandText = commandText.Trim();
        Timeout = timeout;
        ClientId = clientId;
        CreatedAtUtc = createdAtUtc;
        Status = CommandStatus.Received;
    }

    public static CommandExecution Create(
        string commandText,
        TimeSpan? timeout,
        string? clientId,
        DateTimeOffset createdAtUtc)
    {
        return new CommandExecution(
            Guid.NewGuid(),
            commandText,
            timeout,
            clientId,
            createdAtUtc);
    }

    public void MarkDispatched(Guid workerId, DateTimeOffset atUtc)
    {
        if (IsTerminal)
            return;

        WorkerId = workerId;
        DispatchedAtUtc = atUtc;
        Status = CommandStatus.Dispatched;
    }

    public void MarkRunning(DateTimeOffset atUtc)
    {
        if (IsTerminal)
            return;

        StartedAtUtc = atUtc;
        Status = CommandStatus.Running;
    }

    public void Complete(
        int exitCode,
        string stdOut,
        string stdErr,
        DateTimeOffset finishedAtUtc)
    {
        if (IsTerminal)
            return;

        ExitCode = exitCode;
        StdOut = stdOut;
        StdErr = stdErr;
        FinishedAtUtc = finishedAtUtc;
        Status = CommandStatus.Completed;
    }

    public void Fail(
        string error,
        DateTimeOffset atUtc,
        CommandStatus status = CommandStatus.Failed)
    {
        if (IsTerminal)
            return;

        Error = error;
        FinishedAtUtc = atUtc;
        Status = status;
    }

    public void RequestCancellation()
    {
        IsCancellationRequested = true;
    }

    public void MarkCancelled(DateTimeOffset atUtc)
    {
        if (IsTerminal)
            return;

        Status = CommandStatus.Cancelled;
        FinishedAtUtc = atUtc;
    }

    public void MarkTimeout(DateTimeOffset atUtc)
    {
        if (IsTerminal)
            return;

        Status = CommandStatus.Timeout;
        FinishedAtUtc = atUtc;
        Error = "Команда завершилась по таймауту.";
    }

    public void MarkWorkerLost(DateTimeOffset atUtc)
    {
        if (IsTerminal)
            return;

        Status = CommandStatus.WorkerLost;
        FinishedAtUtc = atUtc;
        Error = "Соединение с исполнителем было потеряно.";
    }

    private bool IsTerminal =>
        Status is CommandStatus.Completed
        or CommandStatus.Failed
        or CommandStatus.Cancelled
        or CommandStatus.Timeout
        or CommandStatus.WorkerLost;
}