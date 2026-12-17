using System;
using System.Threading;
using System.Threading.Tasks;
using Rcf.Infrastructure.Network;
using Rcf.Infrastructure.Protocol;

namespace Rcf.Infrastructure.Dispatching;

/// <summary>
/// Сессия подключённого исполнителя.
/// </summary>
public sealed class WorkerSession
{
    private readonly TcpProtocolConnection _connection;

    private Guid? _workerId;

    public WorkerSession(TcpProtocolConnection connection)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));

        SessionId = Guid.NewGuid().ToString("N");
    }

    public string SessionId { get; }

    public Guid? WorkerId => _workerId;

    public string? RemoteEndPoint => _connection.RemoteEndPoint;

    public bool Connected => _connection.Connected;

    public void Bind(Guid workerId)
    {
        _workerId = workerId;
    }

    public Task SendAsync(
        ProtocolEnvelope envelope,
        CancellationToken ct = default)
    {
        return _connection.SendAsync(envelope, ct);
    }
}