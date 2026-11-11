using System.Text;
using System.Text.Json.Nodes;
using IntranetMcp.Core.Ipc;

namespace IntranetMcp.Core.Tests;

public class IpcConnectionTests
{
    private static async Task<(IpcConnection Reader, MemoryStream Stream)> ReaderFor(string text)
    {
        await Task.CompletedTask;
        var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        return (new IpcConnection(ms), ms);
    }

    [Fact]
    public async Task Messages_are_single_json_lines()
    {
        using var ms = new MemoryStream();
        await using var conn = new IpcConnection(ms);
        await conn.SendAsync(new IpcMessage
        {
            Type = IpcMessageTypes.ToolCall,
            Id = "1",
            Tool = "intranet_fetch_page",
            Arguments = new JsonObject { ["url"] = "https://intranet.corp/ä", ["script"] = "a\nb" },
        }, TestUtil.Ct);

        string text = Encoding.UTF8.GetString(ms.ToArray());
        Assert.EndsWith("\n", text, StringComparison.Ordinal);
        Assert.Single(text.Split('\n', StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains("\"type\":\"tool_call\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\"result\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Roundtrip_of_several_lines()
    {
        using var ms = new MemoryStream();
        await using (var writer = new IpcConnection(new NonClosingStream(ms)))
        {
            await writer.SendAsync(new IpcMessage { Type = IpcMessageTypes.Hello, ProtocolVersion = 1, ClientName = "claude-code", Pid = 42 }, TestUtil.Ct);
            await writer.SendAsync(new IpcMessage { Type = IpcMessageTypes.ToolCancel, Id = "x" }, TestUtil.Ct);
        }

        ms.Position = 0;
        await using var reader = new IpcConnection(ms);
        IpcMessage? hello = await reader.ReceiveAsync(TestUtil.Ct);
        Assert.Equal(IpcMessageTypes.Hello, hello?.Type);
        Assert.Equal("claude-code", hello?.ClientName);
        Assert.Equal(42, hello?.Pid);
        Assert.Equal("x", (await reader.ReceiveAsync(TestUtil.Ct))?.Id);
        Assert.Null(await reader.ReceiveAsync(TestUtil.Ct));
    }

    [Fact]
    public async Task Crlf_and_blank_lines_are_tolerated()
    {
        (IpcConnection r, MemoryStream ms) = await ReaderFor("\r\n{\"type\":\"hello\"}\r\n\n{\"type\":\"error\"}\n");
        await using (r)
        using (ms)
        {
            Assert.Equal("hello", (await r.ReceiveAsync(TestUtil.Ct))?.Type);
            Assert.Equal("error", (await r.ReceiveAsync(TestUtil.Ct))?.Type);
        }
    }

    [Fact]
    public async Task Large_line_spanning_many_reads()
    {
        string big = new('x', 3 * 1024 * 1024);
        using var ms = new MemoryStream();
        await using (var w = new IpcConnection(new NonClosingStream(ms)))
        {
            await w.SendAsync(new IpcMessage { Type = IpcMessageTypes.ToolResult, Id = "1", ClientName = big }, TestUtil.Ct);
        }

        ms.Position = 0;
        await using var r = new IpcConnection(ms);
        Assert.Equal(big.Length, (await r.ReceiveAsync(TestUtil.Ct))?.ClientName?.Length);
    }

    [Theory]
    [InlineData("{not json}\n")]
    [InlineData("{\"id\":\"1\"}\n")]
    [InlineData("null\n")]
    public async Task Invalid_lines_are_rejected(string text)
    {
        (IpcConnection r, MemoryStream ms) = await ReaderFor(text);
        await using (r)
        using (ms)
        {
            await Assert.ThrowsAsync<InvalidDataException>(() => r.ReceiveAsync(TestUtil.Ct));
        }
    }

    [Fact]
    public async Task Stream_ending_inside_a_line_is_rejected()
    {
        (IpcConnection r, MemoryStream ms) = await ReaderFor("{\"type\":\"hel");
        await using (r)
        using (ms)
        {
            await Assert.ThrowsAsync<EndOfStreamException>(() => r.ReceiveAsync(TestUtil.Ct));
        }
    }

    private sealed class NonClosingStream(Stream inner) : Stream
    {
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => inner.CanWrite;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => inner.Position = value; }
        public override void Flush() => inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
        public override void SetLength(long value) => inner.SetLength(value);
        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
    }
}
