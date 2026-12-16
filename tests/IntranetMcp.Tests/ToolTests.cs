using System.Text.Json;
using IntranetMcp.Core;
using IntranetMcp.Core.Access;
using IntranetMcp.Core.Browsing;
using IntranetMcp.Core.Hosting;
using IntranetMcp.Core.Permissions;
using IntranetMcp.Core.Sites;
using IntranetMcp.Core.Tools;
using IntranetMcp.Fake;
using ModelContextProtocol.Protocol;

namespace IntranetMcp.Tests;

/// <summary>intranet-tools, site-access, tool-permissions and audit-log specs end to end over MCP, with the fake browser.</summary>
public sealed class ToolTests : IAsyncDisposable
{
    private const string Home = "https://wiki.example.local/display/LAB/Home";
    private readonly ToolHarness _h = new();

    public ToolTests() =>
        _h.Browser.AddPage(Home, "LAB Home", "<h1>Lab</h1><p>Welcome. <a href='/display/LAB/Plan'>Release plan</a> <a href='https://hr.example.local/'>Holidays</a></p>");

    public ValueTask DisposeAsync() => _h.DisposeAsync();

    private static Dictionary<string, object?> Args(params (string Key, object? Value)[] values) => values.ToDictionary(v => v.Key, v => v.Value);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Fresh_install_lists_all_seven_tools_with_untrusted_instructions()
    {
        var client = await _h.ConnectAsync();

        var tools = await client.ListToolsAsync(cancellationToken: Ct);

        Assert.Equal(ToolInfos.All.Where(t => t.Group != ToolGroup.SharePointWrite).Select(t => t.Name).Order(), tools.Select(t => t.Name).Order());
        Assert.All(tools, t => Assert.True(t.ProtocolTool.Annotations?.ReadOnlyHint));
        Assert.Contains("untrusted", client.ServerInstructions, StringComparison.Ordinal);
        Assert.Equal(ProductInfo.McpServerName, client.ServerInfo!.Name);
    }

    [Fact]
    public async Task Blocked_group_is_not_listed_and_a_call_fails_and_is_logged()
    {
        _h.Settings.ToolPermissions.Groups[ToolGroup.Screenshots] = AccessMode.Blocked;
        _h.Republish();
        var client = await _h.ConnectAsync();

        var tools = await client.ListToolsAsync(cancellationToken: Ct);
        var result = await _h.Gate.RunAsync(ToolInfos.Screenshot, null, "Claude Code", _ => throw new InvalidOperationException("must not run"), Ct);

        Assert.DoesNotContain(tools, t => t.Name == ToolInfos.Screenshot);
        Assert.Equal(6, tools.Count);
        Assert.Equal(ErrorCodes.Blocked, ToolResults.ErrorCode(result));
        Assert.Equal(CallResult.Blocked, _h.Audit.Last.Result);
    }

    [Fact]
    public async Task Changing_a_tool_mode_republishes_the_list_once()
    {
        var changes = 0;
        _h.Registry.Tools.Changed += (_, _) => changes++;

        _h.Republish();
        _h.Settings.ToolPermissions.Tools[ToolInfos.GetLinks] = AccessMode.Blocked;
        _h.Republish();

        Assert.Equal(1, changes);
        Assert.Equal(6, _h.Registry.Tools.Count);
    }

    [Fact]
    public async Task Read_page_on_an_allowed_site()
    {
        _h.Allow("wiki.example.local");

        var json = await _h.OkAsync(ToolInfos.ReadPage, Args(("url", Home + "?token=abc")));

        Assert.Equal(Home + "?token=abc", json.GetProperty("url").GetString());
        Assert.Equal("LAB Home", json.GetProperty("title").GetString());
        Assert.Contains("[Release plan](https://wiki.example.local/display/LAB/Plan)", json.GetProperty("content").GetString(), StringComparison.Ordinal);
        Assert.Equal("allowed", json.GetProperty("access").GetString());
        Assert.False(json.GetProperty("truncated").GetBoolean());
        Assert.Equal(ToolResults.UntrustedNote, json.GetProperty("note").GetString());
        var record = _h.Audit.Last;
        Assert.Equal("Claude Code", record.Client);
        Assert.Equal(ToolInfos.ReadPage, record.Tool);
        Assert.Equal("wiki.example.local", record.Site);
        Assert.Equal("/display/LAB/Home?…", record.Path);
        Assert.Equal(CallResult.Ok, record.Result);
        Assert.Equal("wiki.example.local", record.Rule);
        Assert.True(record.Size > 0);
    }

    [Fact]
    public async Task Read_page_as_text_and_with_the_rule_selector()
    {
        _h.Allow("wiki.example.local", selector: "#main-content");
        _h.Browser.Add(Home + "/x", new FakePage("X", "<nav>menu</nav>", Parts: new Dictionary<string, string> { ["#main-content"] = "<p>Only <b>this</b></p>" }));

        var json = await _h.OkAsync(ToolInfos.ReadPage, Args(("url", Home + "/x"), ("format", "text")));

        Assert.Equal("Only this", json.GetProperty("content").GetString());
    }

    [Fact]
    public async Task Fresh_install_asks_and_allow_once_is_logged_as_approved()
    {
        var call = _h.CallAsync(ToolInfos.ReadPage, Args(("url", Home)));
        await _h.AnswerAsync(ApprovalChoice.AllowOnce);

        var (json, isError) = await call;

        Assert.False(isError, json.ToString());
        Assert.Equal("ask", json.GetProperty("access").GetString());
        Assert.Equal(CallResult.Approved, _h.Audit.Last.Result);
        Assert.Equal("default", _h.Audit.Last.Rule);
        Assert.Empty(_h.Rules.Current.Rules);
    }

    [Fact]
    public async Task Always_allow_from_the_dialog_saves_the_rule_with_source_dialog()
    {
        var call = _h.CallAsync(ToolInfos.ReadPage, Args(("url", Home)));
        await _h.AnswerAsync(ApprovalChoice.AlwaysAllow, "wiki.example.local");
        await call;

        var rule = Assert.Single(_h.Rules.Current.Rules);
        Assert.Equal("wiki.example.local", rule.Pattern.ToString());
        Assert.Equal(RuleSource.Dialog, rule.Source);
        Assert.Equal("wiki.example.local", _h.Audit.Last.Rule);
    }

    [Fact]
    public async Task Denied_and_timed_out_calls_open_nothing()
    {
        var denied = _h.ErrorAsync(ToolInfos.ReadPage, Args(("url", Home)));
        await _h.AnswerAsync(ApprovalChoice.Deny);
        Assert.Equal(ErrorCodes.DeniedByUser, (await denied).Code);
        Assert.Equal(CallResult.Denied, _h.Audit.Last.Result);

        var timeout = _h.ErrorAsync(ToolInfos.ReadPage, Args(("url", Home)));
        await Wait.UntilAsync(() => _h.Broker.Pending.Count == 1, "the prompt");
        _h.Time.Advance(TimeSpan.FromSeconds(121));
        var (code, message) = await timeout;

        Assert.Equal(ErrorCodes.TimeoutApproval, code);
        Assert.StartsWith("No answer – denied", message, StringComparison.Ordinal);
        Assert.Equal(CallResult.Timeout, _h.Audit.Last.Result);
        Assert.Empty(_h.Browser.Requests);
    }

    [Fact]
    public async Task Default_blocked_rejects_without_asking()
    {
        _h.Rules.SetDefaultMode(AccessMode.Blocked);

        var (code, message) = await _h.ErrorAsync(ToolInfos.ReadPage, Args(("url", "https://new.example.local/")));

        Assert.Equal(ErrorCodes.Blocked, code);
        Assert.Equal("Blocked: no rule for new.example.local", message);
        Assert.Equal(CallResult.Blocked, _h.Audit.Last.Result);
        Assert.Equal("default", _h.Audit.Last.Rule);
    }

    [Theory]
    [InlineData("http://169.254.169.254/latest/meta-data", "Blocked: link-local address")]
    [InlineData("file:///C:/Users/max/secret.txt", "Blocked: only http and https")]
    public async Task Built_in_blocks_start_no_navigation(string url, string message)
    {
        _h.Allow("169.254.169.254");

        var error = await _h.ErrorAsync(ToolInfos.ReadPage, Args(("url", url)));

        Assert.Equal((ErrorCodes.Blocked, message), error);
        Assert.Empty(_h.Browser.Requests);
        Assert.Equal("built-in", _h.Audit.Last.Rule);
    }

    [Fact]
    public async Task Redirect_to_a_blocked_site_is_not_sent()
    {
        _h.Allow("go.example.local");
        _h.Block("hr.example.local");
        _h.Browser.AddRedirect("https://go.example.local/x", "https://hr.example.local/");

        var error = await _h.ErrorAsync(ToolInfos.ReadPage, Args(("url", "https://go.example.local/x")));

        Assert.Equal((ErrorCodes.Blocked, "Blocked: redirect to hr.example.local"), error);
        Assert.DoesNotContain(_h.Browser.Requests, r => r.Host == "hr.example.local");
        Assert.Equal("go.example.local", _h.Audit.Last.Site);
        Assert.Equal("hr.example.local", _h.Audit.Last.Rule);
    }

    [Fact]
    public async Task Single_sign_on_hop_passes_without_approval()
    {
        _h.Allow("contoso.sharepoint.com");
        _h.Browser.AddRedirect("https://contoso.sharepoint.com/sites/Lab", "https://login.microsoftonline.com/common/oauth2?x=1");
        _h.Browser.AddRedirect("https://login.microsoftonline.com/common/oauth2?x=1", "https://contoso.sharepoint.com/sites/Lab/Home.aspx");
        _h.Browser.AddPage("https://contoso.sharepoint.com/sites/Lab/Home.aspx", "Lab", "<p>Lab site</p>");

        var json = await _h.OkAsync(ToolInfos.ReadPage, Args(("url", "https://contoso.sharepoint.com/sites/Lab")));

        Assert.Equal("https://contoso.sharepoint.com/sites/Lab/Home.aspx", json.GetProperty("final_url").GetString());
        Assert.Empty(_h.Broker.Pending);
    }

    [Fact]
    public async Task Session_expired_returns_sign_in_needed_and_raises_the_event()
    {
        _h.Allow("contoso.sharepoint.com");
        _h.Browser.AddRedirect("https://contoso.sharepoint.com/sites/Lab", "https://login.microsoftonline.com/common/login");
        _h.Browser.AddPage("https://login.microsoftonline.com/common/login", "Sign in", "<form>password</form>");
        Uri? signIn = null;
        _h.Environment.SignInNeeded += (_, url) => signIn = url;

        var (code, message) = await _h.ErrorAsync(ToolInfos.ReadPage, Args(("url", "https://contoso.sharepoint.com/sites/Lab")));

        Assert.Equal(ErrorCodes.SignInNeeded, code);
        Assert.Equal("Sign-in needed for contoso.sharepoint.com – open Intranet MCP Manager and sign in", message);
        Assert.Equal(new Uri("https://contoso.sharepoint.com/sites/Lab"), signIn);
        Assert.Equal(CallResult.Error, _h.Audit.Last.Result);
    }

    [Fact]
    public async Task Long_page_is_paged()
    {
        _h.Allow("wiki.example.local");
        _h.Browser.AddPage("https://wiki.example.local/long", "Long", "<p>" + new string('x', 45_000) + "</p>");

        var first = await _h.OkAsync(ToolInfos.ReadPage, Args(("url", "https://wiki.example.local/long")));
        var next = await _h.OkAsync(ToolInfos.ReadPage, Args(("url", "https://wiki.example.local/long"), ("offset", 40_000)));

        Assert.Equal(20_000, first.GetProperty("content").GetString()!.Length);
        Assert.True(first.GetProperty("truncated").GetBoolean());
        Assert.Equal(20_000, first.GetProperty("next_offset").GetInt32());
        Assert.Equal(45_000, first.GetProperty("total_chars").GetInt32());
        Assert.False(next.GetProperty("truncated").GetBoolean());
        Assert.False(next.TryGetProperty("next_offset", out _));
    }

    [Fact]
    public async Task Errors_of_the_page()
    {
        _h.Allow("wiki.example.local");
        _h.Browser.Add("https://wiki.example.local/slow", new FakePage(Hangs: true));

        Assert.Equal(
            (ErrorCodes.NavigationFailed, "HTTP 404 Not Found for wiki.example.local/display/LAB/Gone"),
            await _h.ErrorAsync(ToolInfos.ReadPage, Args(("url", "https://wiki.example.local/display/LAB/Gone"))));
        Assert.Equal(
            (ErrorCodes.InvalidArgument, "Selector '#nothing' not found on the page"),
            await _h.ErrorAsync(ToolInfos.ReadPage, Args(("url", Home), ("selector", "#nothing"))));
        Assert.Equal(ErrorCodes.PageTimeout, (await _h.ErrorAsync(ToolInfos.ReadPage, Args(("url", "https://wiki.example.local/slow")))).Code);
        Assert.Equal(ErrorCodes.PageTimeout, (await _h.ErrorAsync(ToolInfos.ReadPage, Args(("url", Home), ("wait_for_selector", "#late")))).Code);
        Assert.Equal(ErrorCodes.InvalidArgument, (await _h.ErrorAsync(ToolInfos.ReadPage, Args(("url", "not a url")))).Code);
        Assert.Equal(ErrorCodes.InvalidArgument, (await _h.ErrorAsync(ToolInfos.ReadPage, Args(("url", Home), ("format", "pdf")))).Code);
        Assert.Equal(ErrorCodes.InvalidArgument, (await _h.ErrorAsync(ToolInfos.ReadPage, Args(("url", Home), ("max_chars", 0)))).Code);
        Assert.Equal(CallResult.Error, _h.Audit.Last.Result);
    }

    [Fact]
    public async Task Missing_browser_fails_and_ping_says_so()
    {
        _h.Allow("wiki.example.local");
        _h.Browser.Status = new BrowserStatus(BrowserState.Unavailable, "Microsoft Edge not found");

        var (code, message) = await _h.ErrorAsync(ToolInfos.ReadPage, Args(("url", Home)));
        var ping = await _h.OkAsync(ToolInfos.Ping);

        Assert.Equal(ErrorCodes.BrowserUnavailable, code);
        Assert.StartsWith("Microsoft Edge not found", message, StringComparison.Ordinal);
        Assert.Equal("unavailable", ping.GetProperty("browser").GetString());
        Assert.Equal("Microsoft Edge not found", ping.GetProperty("browser_detail").GetString());
        Assert.Equal("ok", ping.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Links_carry_their_mode_and_filter()
    {
        _h.Allow("wiki.example.local");
        _h.Block("hr.example.local");

        var all = await _h.OkAsync(ToolInfos.GetLinks, Args(("url", Home)));
        var filtered = await _h.OkAsync(ToolInfos.GetLinks, Args(("url", Home), ("filter", "release")));
        var same = await _h.OkAsync(ToolInfos.GetLinks, Args(("url", Home), ("same_site_only", true)));
        var one = await _h.OkAsync(ToolInfos.GetLinks, Args(("url", Home), ("max_results", 1)));

        var links = all.GetProperty("links").EnumerateArray().ToList();
        Assert.Equal(2, links.Count);
        Assert.Equal("blocked", links.Single(l => l.GetProperty("url").GetString() == "https://hr.example.local/").GetProperty("access").GetString());
        Assert.Equal("allowed", links[0].GetProperty("access").GetString());
        Assert.Equal("Release plan", Assert.Single(filtered.GetProperty("links").EnumerateArray()).GetProperty("text").GetString());
        Assert.Single(same.GetProperty("links").EnumerateArray());
        Assert.True(one.GetProperty("truncated").GetBoolean());
        Assert.Equal(ErrorCodes.InvalidArgument, (await _h.ErrorAsync(ToolInfos.GetLinks, Args(("url", Home), ("max_results", 0)))).Code);
    }

    [Fact]
    public async Task Read_documents()
    {
        _h.Allow("contoso.sharepoint.com");
        _h.Browser.Add("https://contoso.sharepoint.com/sites/Lab/Shared%20Documents/a.docx",
            new FakePage(Document: FakeDocuments.Docx("Release plan 2027"), ContentType: "application/octet-stream", FileName: "a.docx"));
        _h.Browser.Add("https://contoso.sharepoint.com/files/a.zip", new FakePage(Document: FakeDocuments.Zip("a.txt", "x"), ContentType: "application/zip"));
        _h.Browser.Add("https://contoso.sharepoint.com/files/big.pdf", new FakePage(Document: new byte[(50 * 1024 * 1024) + 1], ContentType: "application/pdf"));

        var doc = await _h.OkAsync(ToolInfos.ReadDocument, Args(("url", "https://contoso.sharepoint.com/sites/Lab/Shared%20Documents/a.docx")));
        var zip = await _h.ErrorAsync(ToolInfos.ReadDocument, Args(("url", "https://contoso.sharepoint.com/files/a.zip")));
        var big = await _h.ErrorAsync(ToolInfos.ReadDocument, Args(("url", "https://contoso.sharepoint.com/files/big.pdf")));

        Assert.Equal("docx", doc.GetProperty("content_type").GetString());
        Assert.Equal("Release plan 2027", doc.GetProperty("content").GetString());
        Assert.Equal("a.docx", doc.GetProperty("file_name").GetString());
        Assert.Equal(ToolResults.UntrustedNote, doc.GetProperty("note").GetString());
        Assert.Equal((ErrorCodes.UnsupportedContent, "Unsupported file type: application/zip"), zip);
        Assert.Equal(ErrorCodes.UnsupportedContent, big.Code);
    }

    [Fact]
    public async Task Search_fills_the_template_and_does_not_log_the_words()
    {
        _h.Allow("wiki.example.local", searchUrl: "https://wiki.example.local/dosearchsite.action?queryString={query}");
        _h.Browser.AddPage("https://wiki.example.local/dosearchsite.action?queryString=release%20plan", "Search",
            "<a href='?queryString=release%20plan'>again</a><a href='/display/LAB/Plan'>Release plan</a><a href='https://hr.example.local/x'>HR</a>");
        _h.Block("hr.example.local");

        var json = await _h.OkAsync(ToolInfos.Search, Args(("site", "wiki.example.local"), ("query", "release plan")));

        var results = json.GetProperty("results").EnumerateArray().ToList();
        Assert.Equal(2, results.Count);
        Assert.Equal("Release plan", results[0].GetProperty("text").GetString());
        Assert.Equal("blocked", results[1].GetProperty("access").GetString());
        Assert.Equal("https://wiki.example.local/dosearchsite.action?queryString=release%20plan", _h.Browser.Requests[^1].AbsoluteUri);
        Assert.Equal("/dosearchsite.action?…", _h.Audit.Last.Path);
    }

    [Fact]
    public async Task Search_never_logs_words_in_the_path_even_with_query_strings_kept()
    {
        _h.Settings.KeepQueryStrings = true;
        _h.Allow("jira.example.local", searchUrl: "https://jira.example.local/search/{query}");
        _h.Browser.AddPage("https://jira.example.local/search/secret%20project", "Search", "<a href='/browse/LAB-1'>LAB-1</a>");

        await _h.OkAsync(ToolInfos.Search, Args(("site", "jira.example.local"), ("query", "secret project")));

        Assert.DoesNotContain("secret", _h.Audit.Last.Path, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Search_without_template_and_matching_by_wider_rule()
    {
        _h.Allow("wiki.example.local");
        _h.Allow("*.example.local", searchUrl: "https://search.example.local/?q={query}");
        _h.Browser.AddPage("https://search.example.local/?q=x", "S", "<a href='https://wiki.example.local/a'>A</a>");

        Assert.Equal(
            (ErrorCodes.InvalidArgument, "No search URL for wiki.example.local – add one on the Sites page"),
            await _h.ErrorAsync(ToolInfos.Search, Args(("site", "wiki.example.local"), ("query", "x"))));
        var json = await _h.OkAsync(ToolInfos.Search, Args(("site", "jira.example.local"), ("query", "x")));
        Assert.Single(json.GetProperty("results").EnumerateArray());
        Assert.Equal(ErrorCodes.InvalidArgument, (await _h.ErrorAsync(ToolInfos.Search, Args(("site", "*.example.local"), ("query", " ")))).Code);
        Assert.Equal(ErrorCodes.InvalidArgument, (await _h.ErrorAsync(ToolInfos.Search, Args(("site", " "), ("query", "x")))).Code);
    }

    [Fact]
    public async Task Screenshot_of_a_full_page_is_cut_at_4000_px()
    {
        _h.Allow("wiki.example.local");
        _h.Browser.Add("https://wiki.example.local/tall", new FakePage("Tall", "<p>t</p>", Height: 9000));

        var result = await _h.RawAsync(ToolInfos.Screenshot, Args(("url", "https://wiki.example.local/tall"), ("full_page", true)));

        Assert.NotEqual(true, result.IsError);
        var info = JsonDocument.Parse(result.Content.OfType<TextContentBlock>().First().Text).RootElement;
        Assert.Equal("The page is 9000 px high; the image is cut at 4000 px.", info.GetProperty("cut").GetString());
        var image = Assert.Single(result.Content.OfType<ImageContentBlock>());
        Assert.Equal("image/png", image.MimeType);
        Assert.Equal(FakeBrowser.Png, image.DecodedData.ToArray());
        Assert.Equal(FakeBrowser.Png.Length + result.Content.OfType<TextContentBlock>().First().Text.Length, _h.Audit.Last.Size);
    }

    [Fact]
    public async Task Screenshot_needs_approval_when_its_group_asks()
    {
        _h.Allow("wiki.example.local");
        _h.Settings.ToolPermissions.Groups[ToolGroup.Screenshots] = AccessMode.Ask;

        await _h.OkAsync(ToolInfos.ReadPage, Args(("url", Home)));
        var shot = _h.RawAsync(ToolInfos.Screenshot, Args(("url", Home)));
        await _h.AnswerAsync(ApprovalChoice.AllowOnce);

        Assert.NotEqual(true, (await shot).IsError);
        Assert.Equal(CallResult.Approved, _h.Audit.Last.Result);
    }

    [Fact]
    public async Task List_sites_and_ping()
    {
        _h.Allow("wiki.example.local", searchUrl: "https://wiki.example.local/s?q={query}");
        _h.Block("hr.example.local");

        var sites = await _h.OkAsync(ToolInfos.ListSites);
        var ping = await _h.OkAsync(ToolInfos.Ping);

        Assert.Equal("ask", sites.GetProperty("default_access").GetString());
        var list = sites.GetProperty("sites").EnumerateArray().ToList();
        Assert.Equal(["hr.example.local", "wiki.example.local"], list.Select(s => s.GetProperty("pattern").GetString()));
        Assert.True(list[1].GetProperty("search").GetBoolean());
        Assert.Equal("blocked", list[0].GetProperty("access").GetString());
        Assert.Equal(McpSession.ServerVersion, ping.GetProperty("version").GetString());
        Assert.False(ping.GetProperty("paused").GetBoolean());
        Assert.Equal(string.Empty, _h.Audit.Last.Site);
        Assert.Null(_h.Audit.Last.Rule);
    }

    [Fact]
    public async Task Paused_access_fails_every_call_and_is_logged()
    {
        _h.Allow("wiki.example.local");
        _h.Access.Pause();

        var error = await _h.ErrorAsync(ToolInfos.ReadPage, Args(("url", Home)));

        Assert.Equal(ErrorCodes.Paused, error.Code);
        Assert.Empty(_h.Browser.Requests);
        Assert.Equal(CallResult.Paused, _h.Audit.Last.Result);
        Assert.Equal("wiki.example.local", _h.Audit.Last.Site);
    }

    [Fact]
    public async Task Clients_are_listed_by_their_friendly_name()
    {
        await _h.ConnectAsync();

        await Wait.UntilAsync(() => _h.Session2.ActiveClients.Contains("Claude Code"), "the client");
        Assert.Equal("OpenCode", GatedTool.ClientName("opencode"));
        Assert.Equal("Claude Desktop", GatedTool.ClientName("claude-ai"));
        Assert.Equal("VS Code", GatedTool.ClientName("Visual Studio Code"));
        Assert.Equal("unknown", GatedTool.ClientName(null));
        Assert.Equal("Other", GatedTool.ClientName("Other"));
    }

    [Fact]
    public async Task Broken_log_does_not_fail_the_call()
    {
        _h.Allow("wiki.example.local");
        var gate = new ToolGate(_h.Environment, new BrokenAudit());

        var result = await gate.RunAsync(ToolInfos.Ping, null, "c", _ => ValueTask.FromResult(ToolResults.Ok(new { a = 1 })), Ct);

        Assert.Null(ToolResults.ErrorCode(result));
    }

    [Fact]
    public void Error_code_of_odd_results()
    {
        Assert.Equal("ERROR", ToolResults.ErrorCode(new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = "plain" }] }));
        Assert.Equal("ERROR", ToolResults.ErrorCode(new CallToolResult { IsError = true, Content = [] }));
        Assert.Equal(0, ToolResults.Size(new CallToolResult { Content = [] }));
    }

    private sealed class BrokenAudit : Core.Audit.IAuditLog
    {
        public Task<long> WriteAsync(Core.Audit.AuditRecord record, CancellationToken cancellationToken) =>
            throw new IOException("disk full");
    }
}
