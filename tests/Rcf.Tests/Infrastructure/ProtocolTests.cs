using System.Buffers.Binary;
using System.Text;
using Rcf.Domain.Commands;
using Rcf.Infrastructure.Protocol;
using Rcf.Infrastructure.Protocol.Messages;

namespace Rcf.Tests.Infrastructure;

public class ProtocolTests
{
    [Fact]
    public void Factory_Create_FillsEnvelope()
    {
        var correlationId = Guid.NewGuid();

        var envelope = ProtocolMessageFactory.Create(MessageType.PingRequest, null, correlationId);

        Assert.Equal(ProtocolConstants.ProtocolVersion, envelope.Version);
        Assert.Equal(MessageType.PingRequest, envelope.Type);
        Assert.NotEqual(Guid.Empty, envelope.MessageId);
        Assert.Equal(correlationId, envelope.CorrelationId);
        Assert.Null(envelope.Payload);
    }

    [Fact]
    public void Factory_PayloadRoundTrip()
    {
        var payload = new ExecuteCommandRequestPayload("ipconfig /all", 5000);

        var envelope = ProtocolMessageFactory.Create(MessageType.ExecuteCommandRequest, payload);
        var restored = ProtocolMessageFactory.GetPayload<ExecuteCommandRequestPayload>(envelope);

        Assert.Equal(payload, restored);
    }

    [Fact]
    public void Factory_EmptyPayload_ReturnsNull()
    {
        var envelope = ProtocolMessageFactory.Create(MessageType.GetWorkersRequest);

        Assert.Null(ProtocolMessageFactory.GetPayload<ExecuteCommandRequestPayload>(envelope));
    }

    [Fact]
    public void Factory_MessageIdsAreUnique()
    {
        var first = ProtocolMessageFactory.Create(MessageType.PingRequest);
        var second = ProtocolMessageFactory.Create(MessageType.PingRequest);

        Assert.NotEqual(first.MessageId, second.MessageId);
    }

    [Fact]
    public void Serializer_UsesCamelCaseNamesAndEnumValues()
    {
        var envelope = ProtocolMessageFactory.Create(MessageType.ExecuteCommandRequest, new ExecuteCommandRequestPayload("dir", null));

        var json = Encoding.UTF8.GetString(ProtocolSerializer.Serialize(envelope));

        Assert.Contains("\"type\":\"executeCommandRequest\"", json);
        Assert.Contains("\"commandText\":\"dir\"", json);
        Assert.Contains("\"version\":1", json);
    }

    [Fact]
    public void Serializer_DeserializeRestoresEnvelope()
    {
        var envelope = ProtocolMessageFactory.Create(MessageType.CancelCommandRequest, new CancelCommandRequestPayload(Guid.NewGuid()));

        var restored = ProtocolSerializer.Deserialize(ProtocolSerializer.Serialize(envelope));

        Assert.NotNull(restored);
        Assert.Equal(envelope.Type, restored!.Type);
        Assert.Equal(envelope.MessageId, restored.MessageId);
        Assert.Equal(
            ProtocolMessageFactory.GetPayload<CancelCommandRequestPayload>(envelope),
            ProtocolMessageFactory.GetPayload<CancelCommandRequestPayload>(restored));
    }

    [Fact]
    public async Task Frames_WriteThenRead_ReturnsSameMessages()
    {
        using var stream = new MemoryStream();
        var first = ProtocolMessageFactory.Create(MessageType.ExecuteCommandRequest, new ExecuteCommandRequestPayload("echo 1", null));
        var second = ProtocolMessageFactory.Create(MessageType.PingRequest);

        await FrameWriter.WriteAsync(stream, first);
        await FrameWriter.WriteAsync(stream, second);
        stream.Position = 0;

        var readFirst = await FrameReader.ReadAsync(stream);
        var readSecond = await FrameReader.ReadAsync(stream);
        var readEnd = await FrameReader.ReadAsync(stream);

        Assert.Equal(first.MessageId, readFirst!.MessageId);
        Assert.Equal(MessageType.PingRequest, readSecond!.Type);
        Assert.Null(readEnd);
    }

    [Fact]
    public async Task Frames_HeaderContainsBigEndianLength()
    {
        using var stream = new MemoryStream();
        var envelope = ProtocolMessageFactory.Create(MessageType.PingRequest);

        await FrameWriter.WriteAsync(stream, envelope);

        var bytes = stream.ToArray();
        var length = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(0, 4));
        Assert.Equal(bytes.Length - ProtocolConstants.HeaderLength, length);
        Assert.Equal(ProtocolSerializer.Serialize(envelope).Length, length);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(ProtocolConstants.MaxFrameLength + 1)]
    public async Task Frames_InvalidLength_ThrowsProtocolException(int length)
    {
        var header = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(header, length);
        using var stream = new MemoryStream(header);

        await Assert.ThrowsAsync<ProtocolException>(() => FrameReader.ReadAsync(stream));
    }

    [Fact]
    public async Task Frames_JsonNull_ThrowsProtocolException()
    {
        var body = Encoding.UTF8.GetBytes("null");
        var header = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(header, body.Length);
        using var stream = new MemoryStream(header.Concat(body).ToArray());

        await Assert.ThrowsAsync<ProtocolException>(() => FrameReader.ReadAsync(stream));
    }

    [Fact]
    public async Task Frames_NullArguments_Throw()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => FrameReader.ReadAsync(null!));
        await Assert.ThrowsAsync<ArgumentNullException>(() => FrameWriter.WriteAsync(new MemoryStream(), null!));
    }

    [Theory]
    [InlineData(CommandStatus.Completed, "completed")]
    [InlineData(CommandStatus.Failed, "failed")]
    [InlineData(CommandStatus.Cancelled, "cancelled")]
    [InlineData(CommandStatus.Timeout, "timeout")]
    [InlineData(CommandStatus.WorkerLost, "workerlost")]
    [InlineData(CommandStatus.Running, "running")]
    [InlineData(CommandStatus.Dispatched, "dispatched")]
    [InlineData(CommandStatus.Received, "received")]
    [InlineData(CommandStatus.Queued, "queued")]
    public void StatusMapper_RoundTrip(CommandStatus status, string text)
    {
        Assert.Equal(text, ProtocolStatusMapper.ToProtocolStatus(status));
        Assert.Equal(status, ProtocolStatusMapper.ToDomainStatus(text));
    }

    [Theory]
    [InlineData("COMPLETED", CommandStatus.Completed)]
    [InlineData("Timeout", CommandStatus.Timeout)]
    [InlineData("что-то", CommandStatus.Failed)]
    [InlineData(null, CommandStatus.Failed)]
    public void StatusMapper_ToDomain_IgnoresCaseAndFallsBackToFailed(string? text, CommandStatus expected)
    {
        Assert.Equal(expected, ProtocolStatusMapper.ToDomainStatus(text));
    }

    [Fact]
    public void StatusMapper_UnknownDomainStatus_IsFailed()
    {
        Assert.Equal("failed", ProtocolStatusMapper.ToProtocolStatus(CommandStatus.Unknown));
    }
}
