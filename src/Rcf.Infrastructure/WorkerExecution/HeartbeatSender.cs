using System;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Rcf.Infrastructure.Protocol;
using Rcf.Infrastructure.Protocol.Messages;

namespace Rcf.Infrastructure.WorkerExecution;

/// <summary>
/// Отправитель heartbeat-сообщений исполнителя.
/// </summary>
public sealed class HeartbeatSender : IAsyncDisposable
{
    private readonly WorkerOptions _options;
    private readonly WorkerCommandExecutor _executor;
    private readonly WorkerMetricsProvider _metrics;

    private readonly UdpClient _udp = new();

    private readonly string _dispatcherHost;

    private CancellationTokenSource? _cts;
    private Task? _loopTask;

    private long _sequence;
    private int _disposed;

    public HeartbeatSender(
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

    public void Start()
    {
        if (_cts is not null)
            return;

        _cts = new CancellationTokenSource();
        _loopTask = LoopAsync(_cts.Token);
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var endpoint = await GetEndpointAsync(ct).ConfigureAwait(false);

                if (endpoint is not null)
                {
                    var message = new HeartbeatUdpMessage(
                        _options.WorkerId,
                        _metrics.GetCpuPercent(),
                        _metrics.GetRamUsedMb(),
                        _metrics.GetRamTotalMb(),
                        _executor.ActiveCount,
                        Interlocked.Increment(ref _sequence),
                        DateTimeOffset.UtcNow);

                    var bytes = JsonSerializer.SerializeToUtf8Bytes(
                        message,
                        ProtocolSerializer.Options);

                    await _udp.SendAsync(
                        bytes.AsMemory(),
                        endpoint,
                        ct).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                // Сетевые ошибки не должны ронять исполнителя.
            }

            try
            {
                await Task.Delay(_options.HeartbeatInterval, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task<IPEndPoint?> GetEndpointAsync(CancellationToken ct)
    {
        if (IPAddress.TryParse(_dispatcherHost, out var ipAddress))
        {
            return new IPEndPoint(ipAddress, _options.DispatcherUdpPort);
        }

        try
        {
            var addresses = await Dns.GetHostAddressesAsync(
                _dispatcherHost,
                ct).ConfigureAwait(false);

            foreach (var address in addresses)
            {
                if (address.AddressFamily == AddressFamily.InterNetwork)
                {
                    return new IPEndPoint(address, _options.DispatcherUdpPort);
                }
            }

            if (addresses.Length > 0)
            {
                return new IPEndPoint(addresses[0], _options.DispatcherUdpPort);
            }

            return null;
        }
        catch
        {
            return null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
            return;

        if (_cts is not null)
        {
            try
            {
                _cts.Cancel();

                if (_loopTask is not null)
                {
                    await _loopTask.ConfigureAwait(false);
                }
            }
            catch
            {
                // ignore
            }
            finally
            {
                _cts.Dispose();
            }
        }

        _udp.Dispose();
    }
}