using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Rcf.Domain.Commands;
using Rcf.Infrastructure.Network;
using Rcf.Infrastructure.Protocol;
using Rcf.Infrastructure.Protocol.Messages;

namespace Rcf.Infrastructure.WorkerExecution;

/// <summary>
/// Сетевой агент исполнителя.
/// </summary>
public sealed class WorkerAgent
{
    private readonly WorkerOptions _options;
    private readonly WorkerCommandExecutor _executor;
    private readonly WorkerMetricsProvider _metrics;

    private readonly string _dispatcherHost;

    public WorkerAgent(
        WorkerOptions options,
        WorkerCommandExecutor executor,
        WorkerMetricsProvider metrics)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
        _metrics = metrics ?? throw new ArgumentNullException(nameof(metrics));

        _dispatcherHost = options.DispatcherHost.Equals("any", StringComparison.OrdinalIgnoreCase)
            ? "127.0.0.1"
            : options.DispatcherHost;
    }

    public async Task RunAsync(CancellationToken ct)
    {
        await using var heartbeat = new HeartbeatSender(_options, _executor, _metrics);

        while (!ct.IsCancellationRequested)
        {
            try
            {
                await RunSessionAsync(heartbeat, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка соединения с диспетчером: {ex.Message}");
            }

            if (!ct.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(3), ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private async Task RunSessionAsync(
        HeartbeatSender heartbeat,
        CancellationToken ct)
    {
        Console.WriteLine(
            $"Подключение к диспетчеру: {_dispatcherHost}:{_options.DispatcherTcpPort}");

        using var tcpClient = new TcpClient();

        await tcpClient.ConnectAsync(
            _dispatcherHost,
            _options.DispatcherTcpPort,
            ct).ConfigureAwait(false);

        using var connection = new TcpProtocolConnection(tcpClient);

        await RegisterAsync(connection, ct).ConfigureAwait(false);

        heartbeat.Start();

        Console.WriteLine("Исполнитель зарегистрирован.");

        await ReadLoopAsync(connection, ct).ConfigureAwait(false);

        Console.WriteLine("Соединение с диспетчером закрыто.");
    }

    private async Task RegisterAsync(
        TcpProtocolConnection connection,
        CancellationToken ct)
    {
        var payload = new WorkerRegisterRequestPayload(
            _options.WorkerId,
            _options.Name,
            _options.MaxParallelCommands,
            _options.Token);

        var envelope = ProtocolMessageFactory.Create(
            MessageType.WorkerRegisterRequest,
            payload);

        await connection.SendAsync(envelope, ct).ConfigureAwait(false);

        var responseEnvelope = await connection.ReadAsync(ct).ConfigureAwait(false);

        if (responseEnvelope is null)
        {
            throw new InvalidOperationException(
                "Диспетчер закрыл соединение до ответа на регистрацию.");
        }

        if (responseEnvelope.Type != MessageType.WorkerRegisterResponse)
        {
            throw new InvalidOperationException(
                $"Ожидался ответ на регистрацию, но получен тип {responseEnvelope.Type}.");
        }

        var responsePayload = TryGetPayload<WorkerRegisterResponsePayload>(responseEnvelope);

        if (responsePayload is null)
        {
            throw new InvalidOperationException(
                "Не удалось прочитать ответ на регистрацию.");
        }

        if (!responsePayload.Success)
        {
            throw new InvalidOperationException(
                $"Диспетчер отклонил регистрацию: {responsePayload.Message}");
        }
    }

    private async Task ReadLoopAsync(
        TcpProtocolConnection connection,
        CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && connection.Connected)
        {
            ProtocolEnvelope? envelope;

            try
            {
                envelope = await connection.ReadAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (IOException)
            {
                break;
            }
            catch (SocketException)
            {
                break;
            }

            if (envelope is null)
                break;

            await HandleMessageAsync(connection, envelope, ct).ConfigureAwait(false);
        }
    }

    private async Task HandleMessageAsync(
        TcpProtocolConnection connection,
        ProtocolEnvelope envelope,
        CancellationToken ct)
    {
        switch (envelope.Type)
        {
            case MessageType.WorkerExecuteCommandRequest:
                var executePayload = TryGetPayload<WorkerExecuteCommandRequestPayload>(envelope);

                if (executePayload is null)
                    return;

                _ = Task.Run(
                    () => ExecuteAndSendAsync(executePayload, connection, ct),
                    CancellationToken.None);

                break;

            case MessageType.WorkerCancelCommandRequest:
                var cancelPayload = TryGetPayload<WorkerCancelCommandRequestPayload>(envelope);

                if (cancelPayload is null)
                    return;

                var success = _executor.Cancel(cancelPayload.CommandId);

                var responsePayload = new WorkerCancelCommandResponsePayload(
                    cancelPayload.CommandId,
                    success,
                    success
                        ? "Запрос отмены принят."
                        : "Команда не найдена.");

                var responseEnvelope = ProtocolMessageFactory.Create(
                    MessageType.WorkerCancelCommandResponse,
                    responsePayload,
                    cancelPayload.CommandId);

                try
                {
                    await connection.SendAsync(responseEnvelope, ct).ConfigureAwait(false);
                }
                catch
                {
                    // ignore
                }

                break;

            case MessageType.PingRequest:
                var pingResponse = ProtocolMessageFactory.Create(MessageType.PingResponse);

                try
                {
                    await connection.SendAsync(pingResponse, ct).ConfigureAwait(false);
                }
                catch
                {
                    // ignore
                }

                break;

            default:
                // Неизвестные сообщения пока игнорируем.
                break;
        }
    }

    private async Task ExecuteAndSendAsync(
        WorkerExecuteCommandRequestPayload payload,
        TcpProtocolConnection connection,
        CancellationToken shutdownCt)
    {
        var startedAtUtc = DateTimeOffset.UtcNow;

        WorkerCommandResult result;

        if (_executor.ActiveCount >= _options.MaxParallelCommands)
        {
            result = new WorkerCommandResult(
                payload.CommandId,
                CommandStatus.Failed,
                null,
                string.Empty,
                string.Empty,
                "Исполнитель перегружен.",
                startedAtUtc,
                DateTimeOffset.UtcNow);
        }
        else
        {
            var timeoutMs = payload.TimeoutMs ?? _options.DefaultTimeoutMs;

            try
            {
                result = await _executor.ExecuteAsync(
                    payload.CommandId,
                    payload.CommandText,
                    timeoutMs,
                    shutdownCt).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                result = new WorkerCommandResult(
                    payload.CommandId,
                    CommandStatus.Failed,
                    null,
                    string.Empty,
                    string.Empty,
                    $"Внутренняя ошибка исполнителя: {ex.Message}",
                    startedAtUtc,
                    DateTimeOffset.UtcNow);
            }
        }

        var resultPayload = new WorkerCommandResultPayload(
            _options.WorkerId,
            result.CommandId,
            ProtocolStatusMapper.ToProtocolStatus(result.Status),
            result.ExitCode,
            result.StdOut,
            result.StdErr,
            result.Error,
            result.StartedAtUtc,
            result.FinishedAtUtc);

        var resultEnvelope = ProtocolMessageFactory.Create(
            MessageType.WorkerCommandResult,
            resultPayload,
            result.CommandId);

        try
        {
            await connection.SendAsync(resultEnvelope, CancellationToken.None).ConfigureAwait(false);
        }
        catch
        {
            // ignore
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
}