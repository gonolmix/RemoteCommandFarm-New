using Rcf.Infrastructure.Client;

namespace Rcf.Tests.Infrastructure;

public class DispatcherClientTests
{
    [Fact]
    public async Task ExecuteCommand_WithoutConnection_Throws()
    {
        await using var client = new DispatcherClient(new DispatcherClientOptions());

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => client.ExecuteCommandAsync("dir", null));

        Assert.Equal("Нет соединения с диспетчером.", error.Message);
        Assert.False(client.IsConnected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task ExecuteCommand_EmptyText_Throws(string text)
    {
        await using var client = new DispatcherClient(new DispatcherClientOptions());

        await Assert.ThrowsAsync<ArgumentException>(() => client.ExecuteCommandAsync(text, null));
    }

    [Fact]
    public void Constructor_NullOptions_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new DispatcherClient(null!));
    }

    [Fact]
    public void Options_HaveDefaultAddress()
    {
        var options = new DispatcherClientOptions();

        Assert.Equal("127.0.0.1", options.Host);
        Assert.Equal(9000, options.Port);
    }
}
