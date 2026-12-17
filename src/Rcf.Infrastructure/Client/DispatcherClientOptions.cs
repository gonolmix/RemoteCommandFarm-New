namespace Rcf.Infrastructure.Client;

/// <summary>
/// Настройки клиентского подключения к диспетчеру.
/// </summary>
public sealed class DispatcherClientOptions
{
    public string Host { get; set; } = "127.0.0.1";

    public int Port { get; set; } = 9000;
}