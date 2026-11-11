using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json.Nodes;
using IntranetMcp.Core.Ipc;
using IntranetMcp.Core.Tools;
using ModelContextProtocol.Protocol;

namespace IntranetMcp.Core.Tests;

public class IpcPipeTests
{
    private sealed class EchoHandler(TimeSpan delay) : IIpcToolHandler
    {
        public int Calls;
        public int Cancelled;
        public IpcClientInfo? LastClient;

        public async Task<CallToolResult> HandleAsync(IpcClientInfo client, string tool, JsonObject arguments, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            LastClient = client;
            try
            {
                await Task.Delay(delay, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                Interlocked.Increment(ref Cancelled);
                throw;
            }

            return ToolResults.Text($"{tool}:{arguments["url"]}");
        }
    }

    private sealed class RecordingFactory : IPipeServerStreamFactory
    {
        public List<PipeOptions> Options { get; } = [];

        public NamedPipeServerStream Create(string pipeName, PipeOptions options)
        {
            lock (Options)
            {
                Options.Add(options);
            }

            return DefaultPipeServerStreamFactory.Instance.Create(pipeName, options);
        }
    }

    private static JsonObject Url(string url) => new() { ["url"] = url };

    private static string Text(CallToolResult r) => ((TextContentBlock)r.Content[0]).Text;

    [Fact]
    public async Task Hello_then_tool_call_over_the_pipe()
    {
        string name = TestUtil.UniquePipeName();
        var handler = new EchoHandler(TimeSpan.Zero);
        await using var server = new IpcPipeServer(name, handler);
        server.Start();

        await using IpcPipeClient client = await IpcPipeClient.ConnectAsync(name, TimeSpan.FromSeconds(5), "claude-code", TestUtil.Ct);
        Assert.Equal("intranet_fetch_page:https://a.corp/", Text(await client.CallAsync(ToolNames.FetchPage, Url("https://a.corp/"), TestUtil.Ct)));
        Assert.Equal("claude-code", handler.LastClient?.ClientName);
        Assert.Equal(Environment.ProcessId, handler.LastClient?.Pid);
    }

    [Fact]
    public async Task Calls_on_one_connection_run_in_parallel()
    {
        string name = TestUtil.UniquePipeName();
        var handler = new EchoHandler(TimeSpan.FromMilliseconds(800));
        await using var server = new IpcPipeServer(name, handler);
        server.Start();
        await using IpcPipeClient client = await IpcPipeClient.ConnectAsync(name, TimeSpan.FromSeconds(5), "c", TestUtil.Ct);

        var sw = Stopwatch.StartNew();
        CallToolResult[] results = await Task.WhenAll(Enumerable.Range(0, 4).Select(i =>
            client.CallAsync(ToolNames.FetchPage, Url($"https://h{i}.corp/"), TestUtil.Ct)));

        Assert.True(sw.Elapsed < TimeSpan.FromMilliseconds(2400), $"4 calls took {sw.Elapsed}; they ran sequentially.");
        Assert.Equal(["https://h0.corp/", "https://h1.corp/", "https://h2.corp/", "https://h3.corp/"], results.Select(r => Text(r).Split(':', 2)[1]));
    }

    [Fact]
    public async Task Several_adapters_do_not_block_each_other()
    {
        string name = TestUtil.UniquePipeName();
        var handler = new EchoHandler(TimeSpan.FromMilliseconds(800));
        await using var server = new IpcPipeServer(name, handler);
        server.Start();

        var sw = Stopwatch.StartNew();
        await Task.WhenAll(Enumerable.Range(0, 3).Select(async i =>
        {
            await using IpcPipeClient c = await IpcPipeClient.ConnectAsync(name, TimeSpan.FromSeconds(5), "session-" + i, TestUtil.Ct);
            return await c.CallAsync(ToolNames.FetchPage, Url("https://a.corp/"), TestUtil.Ct);
        }));

        Assert.Equal(3, handler.Calls);
        Assert.True(sw.Elapsed < TimeSpan.FromMilliseconds(2000), $"3 adapters took {sw.Elapsed}.");
    }

    [Fact]
    public async Task Cancelling_a_call_cancels_it_in_the_manager()
    {
        string name = TestUtil.UniquePipeName();
        var handler = new EchoHandler(TimeSpan.FromSeconds(30));
        await using var server = new IpcPipeServer(name, handler);
        server.Start();
        await using IpcPipeClient client = await IpcPipeClient.ConnectAsync(name, TimeSpan.FromSeconds(5), "c", TestUtil.Ct);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestUtil.Ct);
        Task<CallToolResult> call = client.CallAsync(ToolNames.FetchPage, Url("https://a.corp/"), cts.Token);
        await Task.Delay(300, TestUtil.Ct);
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);

        for (int i = 0; i < 50 && handler.Cancelled == 0; i++)
        {
            await Task.Delay(50, TestUtil.Ct);
        }

        Assert.Equal(1, handler.Cancelled);
        Assert.True(client.IsConnected);
    }

    [Fact]
    public async Task Server_stop_fails_pending_calls()
    {
        string name = TestUtil.UniquePipeName();
        var server = new IpcPipeServer(name, new EchoHandler(TimeSpan.FromSeconds(30)));
        server.Start();
        await using IpcPipeClient client = await IpcPipeClient.ConnectAsync(name, TimeSpan.FromSeconds(5), "c", TestUtil.Ct);

        Task<CallToolResult> call = client.CallAsync(ToolNames.FetchPage, Url("https://a.corp/"), TestUtil.Ct);
        await Task.Delay(200, TestUtil.Ct);
        await server.DisposeAsync();

        // Manager cancels the call on shutdown and answers "Cancelled", or the pipe breaks.
        try
        {
            CallToolResult r = await call;
            Assert.True(r.IsError);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public async Task Pipe_is_created_for_current_user_only_and_as_first_instance()
    {
        string name = TestUtil.UniquePipeName();
        var factory = new RecordingFactory();
        await using var server = new IpcPipeServer(name, new EchoHandler(TimeSpan.Zero), factory: factory);
        server.Start();
        await using (await IpcPipeClient.ConnectAsync(name, TimeSpan.FromSeconds(5), "c", TestUtil.Ct))
        {
        }

        await Task.Delay(100, TestUtil.Ct);
        lock (factory.Options)
        {
            Assert.True(factory.Options.Count >= 2);
            Assert.All(factory.Options, o => Assert.True(o.HasFlag(PipeOptions.CurrentUserOnly)));
            Assert.True(factory.Options[0].HasFlag(PipeOptions.FirstPipeInstance));
            Assert.All(factory.Options.Skip(1), o => Assert.False(o.HasFlag(PipeOptions.FirstPipeInstance)));
        }
    }

    [Fact]
    public async Task Second_server_on_the_same_name_fails()
    {
        string name = TestUtil.UniquePipeName();
        await using var first = new IpcPipeServer(name, new EchoHandler(TimeSpan.Zero));
        first.Start();
        await using var second = new IpcPipeServer(name, new EchoHandler(TimeSpan.Zero));

        // Windows: IOException (FirstPipeInstance); Unix: UnauthorizedAccessException on the socket path.
        Exception ex = Assert.ThrowsAny<Exception>(second.Start);
        Assert.True(ex is IOException or UnauthorizedAccessException, ex.GetType().Name);
    }

    [Fact]
    public async Task Connect_times_out_when_no_server() =>
        await Assert.ThrowsAsync<TimeoutException>(() =>
            IpcPipeClient.ConnectAsync(TestUtil.UniquePipeName(), TimeSpan.FromMilliseconds(200), "c", TestUtil.Ct));

    [Fact]
    public async Task Connection_without_hello_is_closed_with_error()
    {
        string name = TestUtil.UniquePipeName();
        var handler = new EchoHandler(TimeSpan.Zero);
        await using var server = new IpcPipeServer(name, handler);
        server.Start();

        await using var raw = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await raw.ConnectAsync(5000, TestUtil.Ct);
        await raw.WriteAsync(Encoding.UTF8.GetBytes("{\"type\":\"tool_call\",\"id\":\"1\",\"tool\":\"intranet_fetch_page\",\"arguments\":{}}\n"), TestUtil.Ct);
        await raw.FlushAsync(TestUtil.Ct);

        using var reader = new StreamReader(raw);
        string? line = await reader.ReadLineAsync(TestUtil.Ct);
        Assert.Contains("First message must be hello", line, StringComparison.Ordinal);
        Assert.Null(await reader.ReadLineAsync(TestUtil.Ct));
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Unsupported_protocol_version_is_refused()
    {
        string name = TestUtil.UniquePipeName();
        var handler = new EchoHandler(TimeSpan.Zero);
        await using var server = new IpcPipeServer(name, handler);
        server.Start();

        await using var raw = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await raw.ConnectAsync(5000, TestUtil.Ct);
        await raw.WriteAsync("{\"type\":\"hello\",\"protocolVersion\":99}\n"u8.ToArray(), TestUtil.Ct);
        await raw.FlushAsync(TestUtil.Ct);

        using var reader = new StreamReader(raw);
        Assert.Contains("unsupported_version", await reader.ReadLineAsync(TestUtil.Ct), StringComparison.Ordinal);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Handler_exception_becomes_error_result_and_connection_stays_usable()
    {
        string name = TestUtil.UniquePipeName();
        await using var server = new IpcPipeServer(name, new ThrowingHandler());
        server.Start();
        await using IpcPipeClient client = await IpcPipeClient.ConnectAsync(name, TimeSpan.FromSeconds(5), "c", TestUtil.Ct);

        CallToolResult r = await client.CallAsync(ToolNames.FetchPage, Url("https://a.corp/"), TestUtil.Ct);
        Assert.True(r.IsError);
        Assert.DoesNotContain("secret", Text(r), StringComparison.Ordinal);
        Assert.True((await client.CallAsync(ToolNames.FetchPage, Url("https://a.corp/"), TestUtil.Ct)).IsError);
    }

    [Fact]
    public void Invalid_pipe_name_is_refused() =>
        Assert.Throws<ArgumentException>(() => new IpcPipeServer("evil", new EchoHandler(TimeSpan.Zero)));

    private sealed class ThrowingHandler : IIpcToolHandler
    {
        public Task<CallToolResult> HandleAsync(IpcClientInfo client, string tool, JsonObject arguments, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("secret detail");
    }
}
