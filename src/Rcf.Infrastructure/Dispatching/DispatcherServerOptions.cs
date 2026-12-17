namespace Rcf.Infrastructure.Dispatching;

/// <summary>
/// Настройки диспетчерного сервера.
/// </summary>
public sealed class DispatcherServerOptions
{
    public string ListenHost { get; set; } = "127.0.0.1";

    public int Port { get; set; } = 9000;
    public int UdpPort { get; set; } = 9001;
    public string? SharedToken { get; set; }
}