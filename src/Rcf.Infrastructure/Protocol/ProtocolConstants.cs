namespace Rcf.Infrastructure.Protocol;

/// <summary>
/// Общие константы сетевого протокола.
/// </summary>
public static class ProtocolConstants
{
    public const int ProtocolVersion = 1;

    public const int MaxFrameLength = 8 * 1024 * 1024;

    public const int HeaderLength = 4;
}