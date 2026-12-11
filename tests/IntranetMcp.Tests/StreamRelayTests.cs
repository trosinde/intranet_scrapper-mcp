using IntranetMcp.Core.Bridge;

namespace IntranetMcp.Tests;

public class StreamRelayTests
{
    [Fact]
    public async Task Client_bytes_reach_the_manager_unchanged()
    {
        byte[] request = [.. "{\"jsonrpc\":\"2.0\",\"id\":1}\n"u8, 0xFF, 0x00, 0xC3];
        var toManager = new MemoryStream();
        var manager = new DuplexStream(new IdleStream(), toManager);

        await StreamRelay.RunAsync(new MemoryStream(request), new MemoryStream(), manager, TestContext.Current.CancellationToken);

        Assert.Equal(request, toManager.ToArray());
    }

    [Fact]
    public async Task Manager_bytes_reach_the_client_and_relay_ends_when_manager_closes()
    {
        var response = "{\"jsonrpc\":\"2.0\",\"id\":1,\"result\":{}}\n"u8.ToArray();
        var toClient = new MemoryStream();
        var manager = new DuplexStream(new MemoryStream(response), Stream.Null);

        await StreamRelay.RunAsync(new IdleStream(), toClient, manager, TestContext.Current.CancellationToken);

        Assert.Equal(response, toClient.ToArray());
    }

    [Fact]
    public async Task Large_messages_are_relayed_completely()
    {
        var big = new byte[200_000];
        Random.Shared.NextBytes(big);
        var toManager = new MemoryStream();

        await StreamRelay.RunAsync(
            new MemoryStream(big), new MemoryStream(), new DuplexStream(new IdleStream(), toManager), TestContext.Current.CancellationToken);

        Assert.Equal(big, toManager.ToArray());
    }

    [Fact]
    public async Task Null_streams_are_rejected()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => StreamRelay.RunAsync(null!, Stream.Null, Stream.Null, TestContext.Current.CancellationToken));
    }
}
