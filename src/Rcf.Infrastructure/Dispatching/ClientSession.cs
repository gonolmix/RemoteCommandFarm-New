using System;
using System.Threading;
using System.Threading.Tasks;
using Rcf.Infrastructure.Network;
using Rcf.Infrastructure.Protocol;

namespace Rcf.Infrastructure.Dispatching;

/// <summary>
/// Сессия подключённого клиента.
/// </summary>
public sealed class ClientSession
{
    private readonly TcpProtocolConnection _connection;

    public ClientSession(TcpProtocolConnection connection)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));

        ClientId = Guid.NewGuid().ToString("N");
    }

    public string ClientId { get; }

    public string? RemoteEndPoint => _connection.RemoteEndPoint;

    public bool Connected => _connection.Connected;

    public Task SendAsync(
        ProtocolEnvelope envelope,
        CancellationToken ct = default)
    {
        return _connection.SendAsync(envelope, ct);
    }
}