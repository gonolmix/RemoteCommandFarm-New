using Rcf.Application.Abstractions;
using Rcf.Application.Dto.CommandDtos;
using Rcf.Domain.Commands;
using Rcf.Domain.Workers;

namespace Rcf.Tests;

public sealed class FakeTimeProvider : ITimeProvider
{
    public FakeTimeProvider(DateTimeOffset start)
    {
        UtcNow = start;
    }

    public DateTimeOffset UtcNow { get; set; }

    public void Advance(TimeSpan delta)
    {
        UtcNow = UtcNow.Add(delta);
    }
}

public sealed class RecordingWorkerGateway : IWorkerCommandGateway
{
    public List<(Guid WorkerId, Guid CommandId, string Text)> Executed { get; } = new();

    public List<(Guid WorkerId, Guid CommandId)> Cancelled { get; } = new();

    public Exception? FailWith { get; set; }

    public Task SendExecuteAsync(Guid workerId, CommandExecution command, CancellationToken ct = default)
    {
        if (FailWith is not null)
            throw FailWith;
        Executed.Add((workerId, command.Id, command.CommandText));
        return Task.CompletedTask;
    }

    public Task SendCancelAsync(Guid workerId, Guid commandId, CancellationToken ct = default)
    {
        if (FailWith is not null)
            throw FailWith;
        Cancelled.Add((workerId, commandId));
        return Task.CompletedTask;
    }
}

public sealed class RecordingClientGateway : IClientNotificationGateway
{
    public List<(string ClientId, Guid CommandId, Guid? WorkerId)> Accepted { get; } = new();

    public List<(string ClientId, CommandResultDto Result)> Results { get; } = new();

    public List<(string ClientId, Guid CommandId, bool Success, string? Message)> CancelResponses { get; } = new();

    public List<(string ClientId, string Message)> Errors { get; } = new();

    public Task SendCommandAcceptedAsync(string clientId, Guid commandId, Guid? workerId, CancellationToken ct = default)
    {
        Accepted.Add((clientId, commandId, workerId));
        return Task.CompletedTask;
    }

    public Task SendCommandResultAsync(string clientId, CommandResultDto result, CancellationToken ct = default)
    {
        Results.Add((clientId, result));
        return Task.CompletedTask;
    }

    public Task SendCancelResponseAsync(string clientId, Guid commandId, bool success, string? message, CancellationToken ct = default)
    {
        CancelResponses.Add((clientId, commandId, success, message));
        return Task.CompletedTask;
    }

    public Task SendErrorAsync(string clientId, string message, CancellationToken ct = default)
    {
        Errors.Add((clientId, message));
        return Task.CompletedTask;
    }
}

public sealed class RecordingCommandLog : ICommandLog
{
    public List<(Guid CommandId, CommandStatus Status)> Entries { get; } = new();

    public Task WriteAsync(CommandExecution command, CancellationToken ct = default)
    {
        Entries.Add((command.Id, command.Status));
        return Task.CompletedTask;
    }
}

public static class TestData
{
    public static readonly DateTimeOffset Start = new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);

    public static WorkerNode OnlineWorker(
        string name,
        double cpu,
        double ramUsed,
        double ramTotal,
        int active,
        int maxParallel,
        DateTimeOffset at,
        Guid? id = null)
    {
        var workerId = id ?? Guid.NewGuid();
        var worker = WorkerNode.Register(workerId, name, maxParallel, at);
        worker.SetConnected(true, "session-" + name, at);
        worker.UpdateHeartbeat(new HeartbeatSnapshot(workerId, cpu, ramUsed, ramTotal, active, 1, at), at);
        return worker;
    }
}
