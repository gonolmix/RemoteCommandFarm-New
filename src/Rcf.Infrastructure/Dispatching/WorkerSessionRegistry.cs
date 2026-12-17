using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Rcf.Application.Abstractions;
using Rcf.Domain.Commands;
using Rcf.Infrastructure.Protocol;
using Rcf.Infrastructure.Protocol.Messages;

namespace Rcf.Infrastructure.Dispatching;

/// <summary>
/// Реестр сессий исполнителей и адаптер отправки команд исполнителям.
/// </summary>
public sealed class WorkerSessionRegistry : IWorkerCommandGateway
{
    private readonly ConcurrentDictionary<Guid, WorkerSession> _sessions = new();

    public void Add(Guid workerId, WorkerSession session)
    {
        if (session is null)
            throw new ArgumentNullException(nameof(session));

        session.Bind(workerId);

        _sessions.TryAdd(workerId, session);
    }

    public void Remove(Guid workerId)
    {
        _sessions.TryRemove(workerId, out _);
    }

    public WorkerSession? Get(Guid workerId)
    {
        _sessions.TryGetValue(workerId, out var session);

        return session;
    }

    public async Task SendExecuteAsync(
        Guid workerId,
        CommandExecution command,
        CancellationToken ct = default)
    {
        if (command is null)
            throw new ArgumentNullException(nameof(command));

        var session = Get(workerId);

        if (session is null)
        {
            throw new InvalidOperationException(
                $"Сессия исполнителя {workerId} не найдена.");
        }

        int? timeoutMs = command.Timeout is null
            ? null
            : (int)command.Timeout.Value.TotalMilliseconds;

        var payload = new WorkerExecuteCommandRequestPayload(
            command.Id,
            command.CommandText,
            timeoutMs);

        var envelope = ProtocolMessageFactory.Create(
            MessageType.WorkerExecuteCommandRequest,
            payload,
            command.Id);

        await session.SendAsync(envelope, ct).ConfigureAwait(false);
    }

    public async Task SendCancelAsync(
        Guid workerId,
        Guid commandId,
        CancellationToken ct = default)
    {
        var session = Get(workerId);

        if (session is null)
        {
            throw new InvalidOperationException(
                $"Сессия исполнителя {workerId} не найдена.");
        }

        var payload = new WorkerCancelCommandRequestPayload(commandId);

        var envelope = ProtocolMessageFactory.Create(
            MessageType.WorkerCancelCommandRequest,
            payload,
            commandId);

        await session.SendAsync(envelope, ct).ConfigureAwait(false);
    }
    public void Remove(Guid workerId, WorkerSession session)
    {
        if (_sessions.TryGetValue(workerId, out var existingSession))
        {
            if (ReferenceEquals(existingSession, session))
            {
                _sessions.TryRemove(workerId, out _);
            }
        }
    }
}