using Rcf.Application.Abstractions;
using Rcf.Application.Dto;
using Rcf.Application.Dto.CommandDtos;
using Rcf.Infrastructure.Protocol;
using Rcf.Infrastructure.Protocol.Messages;
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Rcf.Infrastructure.Dispatching;

/// <summary>
/// Реестр клиентских сессий и адаптер отправки уведомлений клиентам.
/// </summary>
public sealed class ClientSessionRegistry : IClientNotificationGateway
{
    private readonly ConcurrentDictionary<string, ClientSession> _sessions = new();

    public void Add(ClientSession session)
    {
        if (session is null)
            throw new ArgumentNullException(nameof(session));

        _sessions.TryAdd(session.ClientId, session);
    }

    public void Remove(string clientId)
    {
        if (string.IsNullOrWhiteSpace(clientId))
            return;

        _sessions.TryRemove(clientId, out _);
    }

    public ClientSession? Get(string clientId)
    {
        if (string.IsNullOrWhiteSpace(clientId))
            return null;

        _sessions.TryGetValue(clientId, out var session);

        return session;
    }

    public async Task SendCommandAcceptedAsync(
        string clientId,
        Guid commandId,
        Guid? workerId,
        CancellationToken ct = default)
    {
        var payload = new CommandAcceptedPayload(commandId, workerId);

        var envelope = ProtocolMessageFactory.Create(
            MessageType.CommandAccepted,
            payload,
            commandId);

        await SendToSessionAsync(clientId, envelope, ct).ConfigureAwait(false);
    }

    public async Task SendCommandResultAsync(
        string clientId,
        CommandResultDto result,
        CancellationToken ct = default)
    {
        if (result is null)
            throw new ArgumentNullException(nameof(result));

        var payload = new CommandResultPayload(
            result.CommandId,
            ProtocolStatusMapper.ToProtocolStatus(result.Status),
            result.ExitCode,
            result.StdOut,
            result.StdErr,
            result.Error,
            result.StartedAtUtc,
            result.FinishedAtUtc);

        var envelope = ProtocolMessageFactory.Create(
            MessageType.CommandResult,
            payload,
            result.CommandId);

        await SendToSessionAsync(clientId, envelope, ct).ConfigureAwait(false);
    }

    public async Task SendCancelResponseAsync(
        string clientId,
        Guid commandId,
        bool success,
        string? message,
        CancellationToken ct = default)
    {
        var payload = new CancelCommandResponsePayload(
            commandId,
            success,
            message);

        var envelope = ProtocolMessageFactory.Create(
            MessageType.CancelCommandResponse,
            payload,
            commandId);

        await SendToSessionAsync(clientId, envelope, ct).ConfigureAwait(false);
    }

    public async Task SendErrorAsync(
        string clientId,
        string message,
        CancellationToken ct = default)
    {
        var payload = new ErrorResponse(message);

        var envelope = ProtocolMessageFactory.Create(
            MessageType.ErrorResponse,
            payload);

        await SendToSessionAsync(clientId, envelope, ct).ConfigureAwait(false);
    }

    private async Task SendToSessionAsync(
        string clientId,
        ProtocolEnvelope envelope,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(clientId))
            return;

        if (!_sessions.TryGetValue(clientId, out var session))
            return;

        try
        {
            await session.SendAsync(envelope, ct).ConfigureAwait(false);
        }
        catch (IOException)
        {
            Remove(clientId);
        }
        catch (SocketException)
        {
            Remove(clientId);
        }
    }
}