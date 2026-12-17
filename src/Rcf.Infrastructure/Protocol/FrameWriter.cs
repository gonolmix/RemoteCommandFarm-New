using System;
using System.Buffers.Binary;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Rcf.Infrastructure.Protocol;

/// <summary>
/// Записывает кадры протокола в поток.
/// </summary>
public static class FrameWriter
{
    public static async Task WriteAsync(
        Stream stream,
        ProtocolEnvelope envelope,
        CancellationToken ct = default)
    {
        if (stream is null)
            throw new ArgumentNullException(nameof(stream));

        if (envelope is null)
            throw new ArgumentNullException(nameof(envelope));

        var body = ProtocolSerializer.Serialize(envelope);

        if (body.Length > ProtocolConstants.MaxFrameLength)
        {
            throw new ProtocolException(
                $"Размер сообщения превышает максимальный лимит: {body.Length}.");
        }

        var header = new byte[ProtocolConstants.HeaderLength];

        BinaryPrimitives.WriteInt32BigEndian(header, body.Length);

        await stream.WriteAsync(header, ct).ConfigureAwait(false);
        await stream.WriteAsync(body, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }
}