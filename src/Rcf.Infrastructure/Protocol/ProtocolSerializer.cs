using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Rcf.Infrastructure.Protocol;

/// <summary>
/// Сериализатор сообщений протокола.
/// </summary>
public static class ProtocolSerializer
{
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    public static byte[] Serialize(ProtocolEnvelope envelope)
    {
        if (envelope is null)
            throw new ArgumentNullException(nameof(envelope));

        return JsonSerializer.SerializeToUtf8Bytes(envelope, Options);
    }

    public static ProtocolEnvelope? Deserialize(ReadOnlySpan<byte> body)
    {
        return JsonSerializer.Deserialize<ProtocolEnvelope>(body, Options);
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            WriteIndented = false
        };

        options.Converters.Add(
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));

        return options;
    }
}