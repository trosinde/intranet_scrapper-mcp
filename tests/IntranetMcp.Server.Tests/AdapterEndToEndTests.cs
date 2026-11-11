using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using IntranetMcp.Core.Tools;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace IntranetMcp.Server.Tests;

/// <summary>
/// Starts the real adapter executable (intranet-mcp --stdio) and talks MCP to it over stdio,
/// with the fake manager on the other side of the pipe. Runs on Linux.
/// </summary>
public class AdapterEndToEndTests
{
    internal static string AdapterPath()
    {
        string configuration = new DirectoryInfo(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)).Parent!.Name; // bin/<cfg>/net10.0
        string dir = Path.Combine(TestUtil.RepoRoot(), "src", "IntranetMcp.Server", "bin", configuration, "net10.0");
        string exe = Path.Combine(dir, OperatingSystem.IsWindows() ? "intranet-mcp.exe" : "intranet-mcp");
        Assert.True(File.Exists(exe), $"Adapter not built: {exe}");
        return exe;
    }

    private static Task<McpClient> StartAdapterAsync(string pipeName, string clientName = "e2e-test", string protocolVersion = "2025-11-25")
    {
        var transport = new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "intranet-mcp",
            Command = AdapterPath(),
            Arguments = ["--stdio"],
            EnvironmentVariables = new Dictionary<string, string?> { [AdapterOptions.PipeNameVariable] = pipeName },
        });
        return McpClient.CreateAsync(transport, new McpClientOptions { ClientInfo = new() { Name = clientName, Version = "1.0" }, ProtocolVersion = protocolVersion }, cancellationToken: TestUtil.Ct);
    }

    private static string Text(CallToolResult r) => ((TextContentBlock)r.Content[0]).Text;

    private static Dictionary<string, object?> Url(string url) => new() { ["url"] = url };

    [Fact]
    public async Task Handshake_ping_and_tools_list_work_without_manager()
    {
        await using McpClient client = await StartAdapterAsync(TestUtil.UniquePipeName());

        Assert.Equal("intranet-mcp", client.ServerInfo?.Name);
        await client.PingAsync(cancellationToken: TestUtil.Ct);
        IList<McpClientTool> tools = await client.ListToolsAsync(cancellationToken: TestUtil.Ct);
        Assert.Equal(ToolNames.All.Order(), tools.Select(t => t.Name).Order());
    }

    [Fact]
    public async Task Tools_call_is_forwarded_and_result_returned_unchanged()
    {
        string pipe = TestUtil.UniquePipeName();
        await using FakeManager manager = await FakeManager.StartAsync(pipe, "intranet.corp");
        await using McpClient client = await StartAdapterAsync(pipe, "claude-code-test");

        CallToolResult r = await client.CallToolAsync(ToolNames.ExtractText,
            new Dictionary<string, object?> { ["url"] = "https://intranet.corp/wiki", ["format"] = "markdown" },
            cancellationToken: TestUtil.Ct);

        Assert.NotEqual(true, r.IsError);
        Assert.Equal("fake:intranet_extract_text:https://intranet.corp/wiki", Text(r));
        Assert.Equal("image/png", Assert.IsType<ImageContentBlock>(r.Content[1]).MimeType);
        Assert.Equal("markdown", r.StructuredContent!.Value.GetProperty("format").GetString());

        // Arguments arrive as the client sent them; defaults are applied by the manager.
        (string tool, JsonObject args) = Assert.Single(manager.Executor.Calls);
        Assert.Equal(ToolNames.ExtractText, tool);
        Assert.Equal(["format", "url"], args.Select(p => p.Key).Order());
        Assert.Equal("claude-code-test", manager.LastHello.Client);
    }

    [Fact]
    public async Task Unlisted_host_is_blocked_end_to_end()
    {
        string pipe = TestUtil.UniquePipeName();
        await using FakeManager manager = await FakeManager.StartAsync(pipe, "intranet.corp");
        await using McpClient client = await StartAdapterAsync(pipe);

        CallToolResult r = await client.CallToolAsync(ToolNames.FetchPage, Url("https://example.org/page"), cancellationToken: TestUtil.Ct);

        Assert.True(r.IsError);
        Assert.Equal("Host not allowed: example.org", Text(r));
        Assert.Empty(manager.Executor.Calls);
    }

    [Fact]
    public async Task Missing_manager_gives_tool_error_not_a_crash()
    {
        await using McpClient client = await StartAdapterAsync(TestUtil.UniquePipeName());

        CallToolResult r = await client.CallToolAsync(ToolNames.FetchPage, Url("https://intranet.corp/"), cancellationToken: TestUtil.Ct);

        Assert.True(r.IsError);
        Assert.Equal("Manager not reachable", Text(r));
        Assert.Equal(7, (await client.ListToolsAsync(cancellationToken: TestUtil.Ct)).Count);
    }

    [Fact]
    public async Task Unknown_tool_is_rejected_by_the_adapter()
    {
        await using McpClient client = await StartAdapterAsync(TestUtil.UniquePipeName());
        CallToolResult r = await client.CallToolAsync("intranet_format_disk", Url("https://intranet.corp/"), cancellationToken: TestUtil.Ct);
        Assert.True(r.IsError);
        Assert.Equal("Unknown tool: intranet_format_disk", Text(r));
    }

    [Fact]
    public async Task Calls_in_one_session_run_in_parallel_over_one_pipe_connection()
    {
        string pipe = TestUtil.UniquePipeName();
        await using var manager = new FakeManager(pipe, ["intranet.corp"], delay: TimeSpan.FromSeconds(1.5));
        manager.Start();
        await using McpClient client = await StartAdapterAsync(pipe);

        var sw = Stopwatch.StartNew();
        CallToolResult[] results = await Task.WhenAll(Enumerable.Range(0, 3).Select(i =>
            client.CallToolAsync(ToolNames.FetchPage, Url($"https://intranet.corp/{i}"), cancellationToken: TestUtil.Ct).AsTask()));
        sw.Stop();

        Assert.All(results, r => Assert.NotEqual(true, r.IsError));
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(3.5), $"3 calls took {sw.Elapsed}; they blocked each other.");
        Assert.Equal(1, manager.Connections);
    }

    [Fact]
    public async Task Three_sessions_share_one_manager_without_blocking()
    {
        string pipe = TestUtil.UniquePipeName();
        await using var manager = new FakeManager(pipe, ["intranet.corp"], delay: TimeSpan.FromSeconds(1.5));
        manager.Start();

        McpClient[] clients = await Task.WhenAll(Enumerable.Range(0, 3).Select(i => StartAdapterAsync(pipe, "session-" + i)));
        try
        {
            var sw = Stopwatch.StartNew();
            CallToolResult[] results = await Task.WhenAll(clients.Select((c, i) =>
                c.CallToolAsync(ToolNames.FetchPage, Url($"https://intranet.corp/{i}"), cancellationToken: TestUtil.Ct).AsTask()));
            sw.Stop();

            Assert.All(results, r => Assert.NotEqual(true, r.IsError));
            Assert.Equal(3, manager.Executor.Calls.Count);
            Assert.Equal(3, manager.Connections);
            Assert.True(sw.Elapsed < TimeSpan.FromSeconds(3.5), $"3 sessions took {sw.Elapsed}; calls blocked each other.");
        }
        finally
        {
            foreach (McpClient c in clients)
            {
                await c.DisposeAsync();
            }
        }
    }

    [Fact]
    public async Task Stdout_carries_only_json_rpc_and_closing_stdin_ends_the_process()
    {
        var psi = new ProcessStartInfo(AdapterPath(), "--stdio")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        psi.Environment[AdapterOptions.PipeNameVariable] = TestUtil.UniquePipeName();
        psi.Environment["INTRANETMCP_LOG_LEVEL"] = "Trace"; // maximum diagnostics, all of it must go to stderr
        using Process p = Process.Start(psi)!;
        Task<string> stderr = p.StandardError.ReadToEndAsync(TestUtil.Ct);

        string[] requests =
        [
            """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05","capabilities":{},"clientInfo":{"name":"raw","version":"1"}}}""",
            """{"jsonrpc":"2.0","method":"notifications/initialized"}""",
            """{"jsonrpc":"2.0","id":2,"method":"ping"}""",
            """{"jsonrpc":"2.0","id":3,"method":"tools/list"}""",
            """{"jsonrpc":"2.0","id":4,"method":"tools/call","params":{"name":"intranet_fetch_page","arguments":{"url":"https://intranet.corp/"}}}""",
        ];
        foreach (string line in requests)
        {
            await p.StandardInput.WriteLineAsync(line.AsMemory(), TestUtil.Ct);
        }

        await p.StandardInput.FlushAsync(TestUtil.Ct);

        var responses = new Dictionary<int, JsonElement>();
        while (responses.Count < 4)
        {
            string? line = await p.StandardOutput.ReadLineAsync(TestUtil.Ct);
            Assert.NotNull(line);
            using JsonDocument doc = JsonDocument.Parse(line); // every stdout line is JSON
            JsonElement msg = doc.RootElement.Clone();
            Assert.Equal("2.0", msg.GetProperty("jsonrpc").GetString());
            if (msg.TryGetProperty("id", out JsonElement id))
            {
                responses[id.GetInt32()] = msg;
            }
        }

        Assert.Equal("2024-11-05", responses[1].GetProperty("result").GetProperty("protocolVersion").GetString());
        Assert.Equal(7, responses[3].GetProperty("result").GetProperty("tools").GetArrayLength());
        Assert.True(responses[4].GetProperty("result").GetProperty("isError").GetBoolean());

        p.StandardInput.Close();
        using var exitTimeout = CancellationTokenSource.CreateLinkedTokenSource(TestUtil.Ct);
        exitTimeout.CancelAfter(TimeSpan.FromSeconds(10));
        await p.WaitForExitAsync(exitTimeout.Token);
        Assert.Equal(0, p.ExitCode);
        Assert.Null(await p.StandardOutput.ReadLineAsync(TestUtil.Ct));
        Assert.Contains("Manager not reachable", await stderr, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("2024-11-05")]
    [InlineData("2025-03-26")]
    [InlineData("2025-06-18")]
    [InlineData("2025-11-25")]
    public async Task Initialize_versions_from_2024_11_05_to_2025_11_25_are_accepted(string version)
    {
        await using McpClient client = await StartAdapterAsync(TestUtil.UniquePipeName(), protocolVersion: version);
        Assert.Equal(version, client.NegotiatedProtocolVersion);
        await client.PingAsync(cancellationToken: TestUtil.Ct);
        Assert.Equal(7, (await client.ListToolsAsync(cancellationToken: TestUtil.Ct)).Count);
    }

    [Fact]
    public async Task Without_stdio_flag_the_adapter_prints_usage_and_exits()
    {
        using var p = Process.Start(new ProcessStartInfo(AdapterPath())
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        string stdout = await p.StandardOutput.ReadToEndAsync(TestUtil.Ct);
        string stderr = await p.StandardError.ReadToEndAsync(TestUtil.Ct);
        await p.WaitForExitAsync(TestUtil.Ct);

        Assert.Equal(2, p.ExitCode);
        Assert.Empty(stdout);
        Assert.Contains("--stdio", stderr, StringComparison.Ordinal);
    }
}
