using Rcf.Application.Abstractions;
using Rcf.Application.Dto;
using Rcf.Application.Dto.CommandDtos;
using Rcf.Application.UseCases.CancelCommand;
using Rcf.Application.UseCases.FailWorkerCommands;
using Rcf.Application.UseCases.HandleCommandResult;
using Rcf.Application.UseCases.RegisterWorker;
using Rcf.Application.UseCases.SubmitCommand;
using Rcf.Domain.Commands;
using Rcf.Infrastructure.Network;
using Rcf.Infrastructure.Protocol;
using Rcf.Infrastructure.Protocol.Messages;
using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Rcf.Infrastructure.Dispatching;

/// <summary>
/// TCP-сервер диспетчера.
/// </summary>
public sealed class DispatcherServer : IAsyncDisposable
{
    private readonly DispatcherServerOptions _options;
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _cts = new();

    private readonly ClientSessionRegistry _clientRegistry;
    private readonly WorkerSessionRegistry _workerRegistry;

    private readonly SubmitCommandUseCase _submitCommandUseCase;
    private readonly CancelCommandUseCase _cancelCommandUseCase;
    private readonly RegisterWorkerUseCase _registerWorkerUseCase;
    private readonly HandleCommandResultUseCase _handleCommandResultUseCase;

    private readonly FailWorkerCommandsUseCase _failWorkerCommandsUseCase;

    private readonly IWorkerDirectory _workerDirectory;
    private readonly ITimeProvider _timeProvider;

    private Task? _listenTask;
    private int _stopRequested;
    private int _disposed;

    public DispatcherServer(
        DispatcherServerOptions options,
        ClientSessionRegistry clientRegistry,
        WorkerSessionRegistry workerRegistry,
        SubmitCommandUseCase submitCommandUseCase,
        CancelCommandUseCase cancelCommandUseCase,
        RegisterWorkerUseCase registerWorkerUseCase,
        HandleCommandResultUseCase handleCommandResultUseCase,
        FailWorkerCommandsUseCase failWorkerCommandsUseCase,
        IWorkerDirectory workerDirectory,
        ITimeProvider timeProvider)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));

        _failWorkerCommandsUseCase = failWorkerCommandsUseCase ?? throw new ArgumentNullException(nameof(failWorkerCommandsUseCase));
        _clientRegistry = clientRegistry ?? throw new ArgumentNullException(nameof(clientRegistry));
        _workerRegistry = workerRegistry ?? throw new ArgumentNullException(nameof(workerRegistry));

        _submitCommandUseCase = submitCommandUseCase ?? throw new ArgumentNullException(nameof(submitCommandUseCase));
        _cancelCommandUseCase = cancelCommandUseCase ?? throw new ArgumentNullException(nameof(cancelCommandUseCase));
        _registerWorkerUseCase = registerWorkerUseCase ?? throw new ArgumentNullException(nameof(registerWorkerUseCase));
        _handleCommandResultUseCase = handleCommandResultUseCase ?? throw new ArgumentNullException(nameof(handleCommandResultUseCase));

        _workerDirectory = workerDirectory ?? throw new ArgumentNullException(nameof(workerDirectory));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

        var ipAddress = options.ListenHost.Equals("any", StringComparison.OrdinalIgnoreCase)
            ? IPAddress.Any
            : IPAddress.Parse(options.ListenHost);

        _listener = new TcpListener(ipAddress, options.Port);
    }

    public void Start()
    {
        _listener.Start();
        _listenTask = AcceptLoopAsync(_cts.Token);
    }

    public async Task StopAsync()
    {
        // Защита от повторной остановки.
        if (Interlocked.Exchange(ref _stopRequested, 1) == 1)
            return;

        try
        {
            _cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // already disposed
        }

        try
        {
            _listener.Stop();
        }
        catch (ObjectDisposedException)
        {
            // already disposed
        }
        catch (SocketException)
        {
            // ignore
        }

        if (_listenTask is not null)
        {
            try
            {
                await _listenTask.ConfigureAwait(false);
            }
            catch
            {
                // ignore
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);

        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _cts.Dispose();
        }
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient tcpClient;

            try
            {
                tcpClient = await _listener.AcceptTcpClientAsync().ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException)
            {
                break;
            }

            _ = Task.Run(
                () => HandleConnectionAsync(tcpClient, ct),
                CancellationToken.None);
        }
    }

    private async Task HandleConnectionAsync(
        TcpClient tcpClient,
        CancellationToken ct)
    {
        using var connection = new TcpProtocolConnection(tcpClient);

        ProtocolEnvelope? firstEnvelope;

        try
        {
            firstEnvelope = await connection.ReadAsync(ct).ConfigureAwait(false);
        }
        catch
        {
            return;
        }

        if (firstEnvelope is null)
            return;

        try
        {
            if (firstEnvelope.Type == MessageType.WorkerRegisterRequest)
            {
                await HandleWorkerSessionAsync(connection, firstEnvelope, ct).ConfigureAwait(false);
            }
            else
            {
                await HandleClientSessionAsync(connection, firstEnvelope, ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // ignore
        }
        catch (IOException)
        {
            // ignore
        }
        catch (SocketException)
        {
            // ignore
        }
        catch (ProtocolException)
        {
            // ignore
        }
        catch
        {
            // ignore
        }
    }

    private async Task HandleWorkerSessionAsync(
        TcpProtocolConnection connection,
        ProtocolEnvelope firstEnvelope,
        CancellationToken ct)
    {
        var payload = TryGetPayload<WorkerRegisterRequestPayload>(firstEnvelope);

        if (payload is null)
        {
            var badPayload = new WorkerRegisterResponsePayload(
                false,
                "Некорректный запрос регистрации.");

            var badEnvelope = ProtocolMessageFactory.Create(
                MessageType.WorkerRegisterResponse,
                badPayload);

            await connection.SendAsync(badEnvelope, ct).ConfigureAwait(false);
            return;
        }

        var session = new WorkerSession(connection);

        var registerRequest = new RegisterWorkerRequest(
            payload.WorkerId,
            payload.Name,
            payload.MaxParallelCommands,
            session.SessionId);

        var registerResult = await _registerWorkerUseCase.ExecuteAsync(
            registerRequest,
            ct).ConfigureAwait(false);

        var registerResponse = new WorkerRegisterResponsePayload(
            registerResult.Success,
            registerResult.Message);

        var registerEnvelope = ProtocolMessageFactory.Create(
            MessageType.WorkerRegisterResponse,
            registerResponse);

        await connection.SendAsync(registerEnvelope, ct).ConfigureAwait(false);

        if (!registerResult.Success)
            return;

        // Если исполнитель с таким идентификатором уже был, заменяем старую сессию.
        _workerRegistry.Remove(payload.WorkerId);
        _workerRegistry.Add(payload.WorkerId, session);

        try
        {
            await WorkerReadLoopAsync(connection, session, ct).ConfigureAwait(false);
        }
        finally
        {
            _workerRegistry.Remove(payload.WorkerId, session);

            Console.WriteLine($"Исполнитель {payload.WorkerId} отключился.");

            try
            {
                await _workerDirectory.SetConnectionStateAsync(
                    payload.WorkerId,
                    isConnected: false,
                    sessionId: null,
                    atUtc: _timeProvider.UtcNow,
                    ct: CancellationToken.None).ConfigureAwait(false);

                await _failWorkerCommandsUseCase.ExecuteAsync(
                    payload.WorkerId,
                    "Исполнитель отключился.",
                    CommandStatus.WorkerLost,
                    CancellationToken.None).ConfigureAwait(false);
            }
            catch
            {
                // ignore
            }
        }
    }

    private async Task WorkerReadLoopAsync(
        TcpProtocolConnection connection,
        WorkerSession session,
        CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && session.Connected)
        {
            ProtocolEnvelope? envelope;

            try
            {
                envelope = await connection.ReadAsync(ct).ConfigureAwait(false);
            }
            catch
            {
                break;
            }

            if (envelope is null)
                break;

            await HandleWorkerMessageAsync(session, envelope, ct).ConfigureAwait(false);
        }
    }

    private async Task HandleWorkerMessageAsync(
        WorkerSession session,
        ProtocolEnvelope envelope,
        CancellationToken ct)
    {
        switch (envelope.Type)
        {
            case MessageType.WorkerCommandResult:
                var resultPayload = TryGetPayload<WorkerCommandResultPayload>(envelope);

                if (resultPayload is null)
                    return;

                var commandResult = new CommandResultDto(
                    resultPayload.CommandId,
                    ProtocolStatusMapper.ToDomainStatus(resultPayload.Status),
                    resultPayload.ExitCode,
                    resultPayload.StdOut ?? string.Empty,
                    resultPayload.StdErr ?? string.Empty,
                    resultPayload.Error,
                    resultPayload.StartedAtUtc,
                    resultPayload.FinishedAtUtc);

                var handleRequest = new HandleCommandResultRequest(
                    resultPayload.WorkerId,
                    commandResult);

                await _handleCommandResultUseCase.ExecuteAsync(handleRequest, ct).ConfigureAwait(false);
                break;

            case MessageType.WorkerCancelCommandResponse:
                // Здесь можно позже добавить диагностику или обновление состояния отмены.
                break;

            case MessageType.PingRequest:
                var pingResponse = ProtocolMessageFactory.Create(MessageType.PingResponse);
                await session.SendAsync(pingResponse, ct).ConfigureAwait(false);
                break;

            default:
                // Неизвестные сообщения от исполнителя пока игнорируем.
                break;
        }
    }

    private async Task HandleClientSessionAsync(
        TcpProtocolConnection connection,
        ProtocolEnvelope firstEnvelope,
        CancellationToken ct)
    {
        var session = new ClientSession(connection);

        _clientRegistry.Add(session);

        try
        {
            await ProcessClientMessageAsync(session, firstEnvelope, ct).ConfigureAwait(false);

            while (!ct.IsCancellationRequested && session.Connected)
            {
                ProtocolEnvelope? envelope;

                try
                {
                    envelope = await connection.ReadAsync(ct).ConfigureAwait(false);
                }
                catch
                {
                    break;
                }

                if (envelope is null)
                    break;

                await ProcessClientMessageAsync(session, envelope, ct).ConfigureAwait(false);
            }
        }
        finally
        {
            _clientRegistry.Remove(session.ClientId);
        }
    }

    private async Task ProcessClientMessageAsync(
        ClientSession session,
        ProtocolEnvelope envelope,
        CancellationToken ct)
    {
        switch (envelope.Type)
        {
            case MessageType.ExecuteCommandRequest:
                var executePayload = TryGetPayload<ExecuteCommandRequestPayload>(envelope);

                if (executePayload is null || string.IsNullOrWhiteSpace(executePayload.CommandText))
                {
                    await _clientRegistry.SendErrorAsync(
                        session.ClientId,
                        "Некорректный запрос выполнения команды.",
                        ct).ConfigureAwait(false);

                    return;
                }

                TimeSpan? timeout = executePayload.TimeoutMs.HasValue
                    ? TimeSpan.FromMilliseconds(executePayload.TimeoutMs.Value)
                    : null;

                var submitRequest = new SubmitCommandRequest(
                    executePayload.CommandText,
                    timeout,
                    session.ClientId);

                var submitResult = await _submitCommandUseCase.ExecuteAsync(
                    submitRequest,
                    ct).ConfigureAwait(false);

                if (!submitResult.Success)
                {
                    await _clientRegistry.SendErrorAsync(
                        session.ClientId,
                        submitResult.ErrorMessage ?? "Ошибка при отправке команды.",
                        ct).ConfigureAwait(false);
                }

                break;

            case MessageType.CancelCommandRequest:
                var cancelPayload = TryGetPayload<CancelCommandRequestPayload>(envelope);

                if (cancelPayload is null || cancelPayload.CommandId == Guid.Empty)
                {
                    await _clientRegistry.SendErrorAsync(
                        session.ClientId,
                        "Некорректный запрос отмены команды.",
                        ct).ConfigureAwait(false);

                    return;
                }

                var cancelRequest = new CancelCommandRequest(
                    cancelPayload.CommandId,
                    session.ClientId);

                await _cancelCommandUseCase.ExecuteAsync(cancelRequest, ct).ConfigureAwait(false);
                break;

            case MessageType.PingRequest:
                var pingResponse = ProtocolMessageFactory.Create(MessageType.PingResponse);
                await session.SendAsync(pingResponse, ct).ConfigureAwait(false);
                break;

            case MessageType.GetWorkersRequest:
                await HandleGetWorkersAsync(session, ct).ConfigureAwait(false);
                break;

            default:
                await _clientRegistry.SendErrorAsync(
                    session.ClientId,
                    $"Неизвестный или неподдерживаемый тип сообщения: {envelope.Type}.",
                    ct).ConfigureAwait(false);
                break;
        }
    }

    private static T? TryGetPayload<T>(ProtocolEnvelope envelope)
        where T : class
    {
        try
        {
            return ProtocolMessageFactory.GetPayload<T>(envelope);
        }
        catch
        {
            return null;
        }
    }

    private async Task HandleGetWorkersAsync(
    ClientSession session,
    CancellationToken ct)
    {
        var workers = await _workerDirectory.GetAllAsync(ct).ConfigureAwait(false);

        var workerPayloads = workers
            .Select(worker => new WorkerInfoPayload(
                worker.Id,
                worker.Name,
                worker.Status.ToString(),
                worker.IsConnected,
                worker.CpuPercent,
                worker.RamUsedMb,
                worker.RamTotalMb,
                worker.ActiveCommands,
                worker.MaxParallelCommands,
                worker.GetLoadScore(),
                worker.LastHeartbeatAtUtc))
            .ToArray();

        var payload = new WorkersListResponsePayload(workerPayloads);

        var envelope = ProtocolMessageFactory.Create(
            MessageType.WorkersListResponse,
            payload);

        await session.SendAsync(envelope, ct).ConfigureAwait(false);
    }
}