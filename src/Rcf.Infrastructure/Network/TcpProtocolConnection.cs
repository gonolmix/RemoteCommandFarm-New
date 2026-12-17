using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Rcf.Infrastructure.Protocol;

namespace Rcf.Infrastructure.Network;

/// <summary>
/// Обёртка вокруг TCP-соединения, работающая с кадрами протокола.
/// </summary>
public sealed class TcpProtocolConnection : IDisposable
{
    private readonly TcpClient _client;
    private readonly NetworkStream _stream;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public TcpProtocolConnection(TcpClient client)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _stream = client.GetStream();

        RemoteEndPoint = client.Client.RemoteEndPoint?.ToString();
    }

    public string? RemoteEndPoint { get; }

    public bool Connected => _client.Connected;

    public Task<ProtocolEnvelope?> ReadAsync(CancellationToken ct = default)
    {
        return FrameReader.ReadAsync(_stream, ct);
    }

    public async Task SendAsync(
        ProtocolEnvelope envelope,
        CancellationToken ct = default)
    {
        if (envelope is null)
            throw new ArgumentNullException(nameof(envelope));

        await _writeLock.WaitAsync(ct).ConfigureAwait(false);

        try
        {
            await FrameWriter.WriteAsync(_stream, envelope, ct).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public void Dispose()
    {
        try
        {
            _stream.Dispose();
        }
        catch
        {
            // ignore
        }

        try
        {
            _client.Dispose();
        }
        catch
        {
            // ignore
        }

        _writeLock.Dispose();
    }
}