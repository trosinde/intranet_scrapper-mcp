using System.Text.Json.Nodes;
using IntranetMcp.Core.Ipc;
using IntranetMcp.Core.Security;
using IntranetMcp.Core.Tools;
using ModelContextProtocol.Protocol;

namespace IntranetMcp.Core.Tests;

public class ToolCallDispatcherTests
{
    private sealed class RecordingExecutor : IToolExecutor
    {
        public List<string> Calls { get; } = [];

        public Task<CallToolResult> ExecuteAsync(string toolName, JsonObject arguments, CancellationToken cancellationToken)
        {
            Calls.Add(toolName);
            return Task.FromResult(ToolResults.Text("done"));
        }
    }

    private static (ToolCallDispatcher Dispatcher, RecordingExecutor Executor, ListLogger<ToolCallDispatcher> Log) Create(params string[] hosts)
    {
        var allowlist = new HostAllowlist(hosts.Select(HostPattern.Parse));
        var executor = new RecordingExecutor();
        var log = new ListLogger<ToolCallDispatcher>();
        return (new ToolCallDispatcher(() => allowlist, executor, log), executor, log);
    }

    private static readonly IpcClientInfo Client = new("test", 1);

    private static string Text(CallToolResult r) => ((TextContentBlock)r.Content[0]).Text;

    [Fact]
    public async Task Unlisted_host_is_blocked_before_the_browser_and_logged()
    {
        (ToolCallDispatcher d, RecordingExecutor exec, ListLogger<ToolCallDispatcher> log) = Create("intranet.corp");
        CallToolResult r = await d.HandleAsync(Client, ToolNames.FetchPage, new JsonObject { ["url"] = "https://example.org/page" }, TestUtil.Ct);

        Assert.True(r.IsError);
        Assert.Equal("Host not allowed: example.org", Text(r));
        Assert.Empty(exec.Calls);
        Assert.Contains(log.Messages, m => m.Contains("outcome=blocked", StringComparison.Ordinal) && m.Contains("example.org", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(ToolNames.FetchPage)]
    [InlineData(ToolNames.ExtractText)]
    [InlineData(ToolNames.ExtractImages)]
    [InlineData(ToolNames.Screenshot)]
    [InlineData(ToolNames.DownloadPdf)]
    [InlineData(ToolNames.ExecuteJs)]
    public async Task Every_url_tool_is_checked(string tool)
    {
        (ToolCallDispatcher d, RecordingExecutor exec, _) = Create();
        CallToolResult r = await d.HandleAsync(Client, tool, new JsonObject { ["url"] = "https://intranet.corp/" }, TestUtil.Ct);
        Assert.True(r.IsError);
        Assert.Empty(exec.Calls);
    }

    [Fact]
    public async Task Missing_or_non_string_url_is_rejected()
    {
        (ToolCallDispatcher d, RecordingExecutor exec, _) = Create("intranet.corp");
        Assert.True((await d.HandleAsync(Client, ToolNames.FetchPage, [], TestUtil.Ct)).IsError);
        Assert.True((await d.HandleAsync(Client, ToolNames.FetchPage, new JsonObject { ["url"] = 42 }, TestUtil.Ct)).IsError);
        Assert.Empty(exec.Calls);
    }

    [Fact]
    public async Task Allowed_host_reaches_the_executor()
    {
        (ToolCallDispatcher d, RecordingExecutor exec, ListLogger<ToolCallDispatcher> log) = Create("*.corp.example");
        CallToolResult r = await d.HandleAsync(Client, ToolNames.ExtractText, new JsonObject { ["url"] = "https://wiki.corp.example/a?b=c" }, TestUtil.Ct);
        Assert.NotEqual(true, r.IsError);
        Assert.Equal([ToolNames.ExtractText], exec.Calls);
        Assert.Contains(log.Messages, m => m.Contains("outcome=ok", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Pdf_text_tool_has_no_url_and_is_not_host_checked()
    {
        (ToolCallDispatcher d, RecordingExecutor exec, _) = Create();
        await d.HandleAsync(Client, ToolNames.ExtractPdfText, new JsonObject { ["fileName"] = "a.pdf" }, TestUtil.Ct);
        Assert.Equal([ToolNames.ExtractPdfText], exec.Calls);
    }

    [Fact]
    public async Task Unknown_tool_is_rejected()
    {
        (ToolCallDispatcher d, RecordingExecutor exec, _) = Create("intranet.corp");
        CallToolResult r = await d.HandleAsync(Client, "intranet_format_disk", new JsonObject { ["url"] = "https://intranet.corp/" }, TestUtil.Ct);
        Assert.True(r.IsError);
        Assert.Empty(exec.Calls);
    }
}
