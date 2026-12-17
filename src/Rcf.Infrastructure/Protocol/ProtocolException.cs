using System;

namespace Rcf.Infrastructure.Protocol;

/// <summary>
/// Исключение, связанное с ошибкой сетевого протокола.
/// </summary>
public sealed class ProtocolException : Exception
{
    public ProtocolException(string message)
        : base(message)
    {
    }

    public ProtocolException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}