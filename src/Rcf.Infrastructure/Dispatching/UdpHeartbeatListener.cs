using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Rcf.Application.Dto;
using Rcf.Application.UseCases.ProcessHeartbeat;
using Rcf.Infrastructure.Protocol;
using Rcf.Infrastructure.Protocol.Messages;

namespace Rcf.Infrastructure.Dispatching;

/// <summary>
/// Приёмник heartbeat-сообщений исполнителей по UDP.
/// </summary>
public sealed class UdpHeartbeatListener : IAsyncDisposable
{
    private readonly DispatcherServerOptions _options;
    private readonly ProcessHeartbeatUseCase _processHeartbeatUseCase;

    private readonly HashSet<Guid> _seenWorkers = new();
    private readonly object _seenLock = new();

    private UdpClient? _udp;
    private CancellationTokenSource? _cts;
    private Task? _receiveTask;

    private int _stopRequested;
    private int _disposed;

    public UdpHeartbeatListener(
        DispatcherServerOptions options,
        ProcessHeartbeatUseCase processHeartbeatUseCase)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _processHeartbeatUseCase = processHeartbeatUseCase
            ?? throw new ArgumentNullException(nameof(processHeartbeatUseCase));
    }

    public void Start()
    {
        if (_cts is not null)
            return;

        _udp = new UdpClient(_options.UdpPort);
        _cts = new CancellationTokenSource();
        _receiveTask = ReceiveLoopAsync(_cts.Token);
    }

    public async Task StopAsync()
    {
        if (Interlocked.Exchange(ref _stopRequested, 1) == 1)
            return;

        if (_cts is not null)
        {
            try
            {
                _cts.Cancel();
            }
            catch
            {
                // ignore
            }
        }

        if (_udp is not null)
        {
            try
            {
                _udp.Dispose();
            }
            catch
            {
                // ignore
            }
        }

        if (_receiveTask is not null)
        {
            try
            {
                await _receiveTask.ConfigureAwait(false);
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
            _cts?.Dispose();
        }
    }

    private async Task ReceiveLoopAsync(CancellationToken ct)
    {
        var udp = _udp;

        if (udp is null)
            return;

        while (!ct.IsCancellationRequested)
        {
            UdpReceiveResult result;

            try
            {
                result = await udp.ReceiveAsync(ct).ConfigureAwait(false);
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

            try
            {
                await ProcessMessageAsync(result.Buffer, ct).ConfigureAwait(false);
            }
            catch
            {
                // Ошибка обработки одного пакета не должна останавливать приём других.
            }
        }
    }

    private async Task ProcessMessageAsync(
        byte[] buffer,
        CancellationToken ct)
    {
        HeartbeatUdpMessage? message;

        try
        {
            message = JsonSerializer.Deserialize<HeartbeatUdpMessage>(
                buffer,
                ProtocolSerializer.Options);
        }
        catch
        {
            return;
        }

        if (message is null || message.WorkerId == Guid.Empty)
            return;

        var request = new ProcessHeartbeatRequest(
            message.WorkerId,
            message.CpuPercent,
            message.RamUsedMb,
            message.RamTotalMb,
            message.ActiveCommands,
            message.Sequence,
            message.SentAtUtc);

        var result = await _processHeartbeatUseCase.ExecuteAsync(request, ct).ConfigureAwait(false);

        if (!result.Success)
            return;

        bool isFirst;

        lock (_seenLock)
        {
            isFirst = _seenWorkers.Add(message.WorkerId);
        }

        if (isFirst)
        {
            Console.WriteLine(
                $"Получен первый корректный heartbeat от исполнителя: {message.WorkerId}");
        }
    }
}