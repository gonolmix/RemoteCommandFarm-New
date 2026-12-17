using System;
using System.Text.Json;

namespace Rcf.Infrastructure.Protocol;

/// <summary>
/// Общий конверт сообщения протокола.
/// </summary>
public sealed class ProtocolEnvelope
{
    public int Version { get; set; } = ProtocolConstants.ProtocolVersion;

    public MessageType Type { get; set; }

    public Guid MessageId { get; set; }

    public Guid? CorrelationId { get; set; }

    public JsonElement? Payload { get; set; }
}