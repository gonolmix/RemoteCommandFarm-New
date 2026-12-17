using System;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Rcf.Infrastructure.Network;
using Rcf.Infrastructure.Protocol;
using Rcf.Infrastructure.Protocol.Messages;

namespace Rcf.Infrastructure.Client;

/// <summary>
/// Клиент диспетчера.
/// </summary>
public sealed class DispatcherClient : IAsyncDisposable
{
    private readonly DispatcherClientOptions _options;

    private TcpProtocolConnection? _connection;
    private CancellationTokenSource? _readCts;
    private Task? _readTask;

    private int _disposed;

    public DispatcherClient(DispatcherClientOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public event EventHandler<CommandAcceptedEventArgs>? CommandAccepted;
    public event EventHandler<CommandResultEventArgs>? CommandResultReceived;
    public event EventHandler<CancelCommandResponseEventArgs>? CancelResponseReceived;
    public event EventHandler<DispatcherErrorEventArgs>? ErrorReceived;
    public event EventHandler? Disconnected;
    public event EventHandler<WorkersListEventArgs>? WorkersListReceived;

    public bool IsConnected => _connection?.Connected ?? false;

    public async Task ConnectAsync(CancellationToken ct = default)
    {
        if (_connection is not null)
            return;

        var tcpClient = new TcpClient();

        try
        {
            await tcpClient.ConnectAsync(
                _options.Host,
                _options.Port,
                ct).ConfigureAwait(false);
        }
        catch
        {
            tcpClient.Dispose();
            throw;
        }

        var connection = new TcpProtocolConnection(tcpClient);

        _connection = connection;
        _readCts = new CancellationTokenSource();
        _readTask = ReadLoopAsync(connection, _readCts.Token);
    }

    public async Task ExecuteCommandAsync(
        string commandText,
        int? timeoutMs,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(commandText))
            throw new ArgumentException("Текст команды не может быть пустым.", nameof(commandText));

        var payload = new ExecuteCommandRequestPayload(commandText, timeoutMs);

        var envelope = ProtocolMessageFactory.Create(
            MessageType.ExecuteCommandRequest,
            payload);

        await SendAsync(envelope, ct).ConfigureAwait(false);
    }

    public async Task CancelCommandAsync(
        Guid commandId,
        CancellationToken ct = default)
    {
        var payload = new CancelCommandRequestPayload(commandId);

        var envelope = ProtocolMessageFactory.Create(
            MessageType.CancelCommandRequest,
            payload,
            commandId);

        await SendAsync(envelope, ct).ConfigureAwait(false);
    }

    public async Task DisconnectAsync()
    {
        var connection = Interlocked.Exchange(ref _connection, null);

        if (connection is null)
            return;

        try
        {
            _readCts?.Cancel();
        }
        catch
        {
            // ignore
        }

        try
        {
            connection.Dispose();
        }
        catch
        {
            // ignore
        }

        if (_readTask is not null)
        {
            try
            {
                await _readTask.ConfigureAwait(false);
            }
            catch
            {
                // ignore
            }
        }

        _readCts?.Dispose();
        _readCts = null;
        _readTask = null;
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
            return;

        await DisconnectAsync().ConfigureAwait(false);
    }

    private async Task SendAsync(
        ProtocolEnvelope envelope,
        CancellationToken ct)
    {
        var connection = _connection;

        if (connection is null)
        {
            throw new InvalidOperationException(
                "Нет соединения с диспетчером.");
        }

        await connection.SendAsync(envelope, ct).ConfigureAwait(false);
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
            catch
            {
                break;
            }

            if (envelope is null)
                break;

            try
            {
                HandleEnvelope(envelope);
            }
            catch
            {
                // Ошибка обработки одного сообщения не должна останавливать чтение.
            }
        }

        Disconnected?.Invoke(this, EventArgs.Empty);
    }

    private void HandleEnvelope(ProtocolEnvelope envelope)
    {
        switch (envelope.Type)
        {
            case MessageType.CommandAccepted:
                var accepted = TryGetPayload<CommandAcceptedPayload>(envelope);

                if (accepted is not null)
                {
                    CommandAccepted?.Invoke(
                        this,
                        new CommandAcceptedEventArgs(
                            accepted.CommandId,
                            accepted.WorkerId));
                }

                break;

            case MessageType.CommandResult:
                var result = TryGetPayload<CommandResultPayload>(envelope);

                if (result is not null)
                {
                    CommandResultReceived?.Invoke(
                        this,
                        new CommandResultEventArgs(
                            result.CommandId,
                            result.Status,
                            result.ExitCode,
                            result.StdOut,
                            result.StdErr,
                            result.Error,
                            result.StartedAtUtc,
                            result.FinishedAtUtc));
                }

                break;

            case MessageType.CancelCommandResponse:
                var cancelResponse = TryGetPayload<CancelCommandResponsePayload>(envelope);

                if (cancelResponse is not null)
                {
                    CancelResponseReceived?.Invoke(
                        this,
                        new CancelCommandResponseEventArgs(
                            cancelResponse.CommandId,
                            cancelResponse.Success,
                            cancelResponse.Message));
                }

                break;

            case MessageType.ErrorResponse:
                var error = TryGetPayload<ErrorResponse>(envelope);

                if (error is not null)
                {
                    ErrorReceived?.Invoke(
                        this,
                        new DispatcherErrorEventArgs(error.Message));
                }

                break;

            case MessageType.WorkersListResponse:
                var workersPayload = TryGetPayload<WorkersListResponsePayload>(envelope);

                if (workersPayload is not null)
                {
                    var workers = workersPayload.Workers?
                        .Select(worker => new WorkerInfoEventArgs(
                            worker.WorkerId,
                            worker.Name,
                            worker.Status,
                            worker.IsConnected,
                            worker.CpuPercent,
                            worker.RamUsedMb,
                            worker.RamTotalMb,
                            worker.ActiveCommands,
                            worker.MaxParallelCommands,
                            worker.LoadScore,
                            worker.LastHeartbeatAtUtc))
                        .ToList()
                        ?? new List<WorkerInfoEventArgs>();

                    WorkersListReceived?.Invoke(
                        this,
                        new WorkersListEventArgs(workers));
                }

                break;

            default:
                // Неизвестные сообщения игнорируем.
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

    public async Task RequestWorkersAsync(CancellationToken ct = default)
    {
        var envelope = ProtocolMessageFactory.Create(
            MessageType.GetWorkersRequest);

        await SendAsync(envelope, ct).ConfigureAwait(false);
    }
}