using System;
using System.Text.Json;

namespace Rcf.Infrastructure.Protocol;

/// <summary>
/// Фабрика сообщений протокола.
/// </summary>
public static class ProtocolMessageFactory
{
    public static ProtocolEnvelope Create(
        MessageType type,
        object? payload = null,
        Guid? correlationId = null)
    {
        var envelope = new ProtocolEnvelope
        {
            Version = ProtocolConstants.ProtocolVersion,
            Type = type,
            MessageId = Guid.NewGuid(),
            CorrelationId = correlationId
        };

        if (payload is not null)
        {
            envelope.Payload = JsonSerializer.SerializeToElement(
                payload,
                ProtocolSerializer.Options);
        }

        return envelope;
    }

    public static T? GetPayload<T>(ProtocolEnvelope envelope)
    {
        if (envelope is null)
            throw new ArgumentNullException(nameof(envelope));

        if (envelope.Payload is null)
            return default;

        return envelope.Payload.Value.Deserialize<T>(ProtocolSerializer.Options);
    }
}