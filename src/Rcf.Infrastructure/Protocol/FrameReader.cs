using System;
using System.Buffers.Binary;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Rcf.Infrastructure.Protocol;

/// <summary>
/// Читатель кадров протокола из потока.
/// </summary>
public static class FrameReader
{
    public static async Task<ProtocolEnvelope?> ReadAsync(
        Stream stream,
        CancellationToken ct = default)
    {
        if (stream is null)
            throw new ArgumentNullException(nameof(stream));

        var header = new byte[ProtocolConstants.HeaderLength];

        if (!await ReadExactAsync(stream, header, ct).ConfigureAwait(false))
        {
            return null;
        }

        var length = BinaryPrimitives.ReadInt32BigEndian(header);

        if (length <= 0 || length > ProtocolConstants.MaxFrameLength)
        {
            throw new ProtocolException(
                $"Некорректная длина кадра: {length}.");
        }

        var body = new byte[length];

        if (!await ReadExactAsync(stream, body, ct).ConfigureAwait(false))
        {
            return null;
        }

        var envelope = ProtocolSerializer.Deserialize(body);

        if (envelope is null)
        {
            throw new ProtocolException(
                "Не удалось десериализовать сообщение протокола.");
        }

        return envelope;
    }

    private static async Task<bool> ReadExactAsync(
        Stream stream,
        Memory<byte> buffer,
        CancellationToken ct)
    {
        var totalRead = 0;

        while (totalRead < buffer.Length)
        {
            var read = await stream.ReadAsync(
                buffer.Slice(totalRead),
                ct).ConfigureAwait(false);

            if (read == 0)
            {
                return false;
            }

            totalRead += read;
        }

        return true;
    }
}