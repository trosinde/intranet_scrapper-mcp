using IntranetMcp.Core;
using IntranetMcp.Core.Access;
using IntranetMcp.Core.Permissions;
using IntranetMcp.Core.SharePoint;
using IntranetMcp.Core.Sites;

namespace IntranetMcp.Tests;

/// <summary>sharepoint-write, tool-permissions, approval-flow and audit-log specs for the SharePoint write tools, with the fake browser.</summary>
public sealed class SharePointTests : IAsyncDisposable
{
    private const string Site = "https://mt1.sharepoint.com/sites/AIMT-CH";
    private const string Tools = "/sites/AIMT-CH/Shared Documents/General/tools";
    private readonly ToolHarness _h = new();

    public SharePointTests()
    {
        _h.Settings.SharePoint.WriteRoots.Add(Root());
        _h.Settings.ToolPermissions.Groups[ToolGroup.SharePointWrite] = AccessMode.Ask;
        _h.Republish();
        _h.Allow("mt1.sharepoint.com");
        _h.Browser.AddSharePointFolder(Tools, "azdo-mcp").AddSharePointFolder(Tools, "opencode").AddSharePointFolder($"{Tools}/azdo-mcp", "sub")
            .AddSharePointFile($"{Tools}/azdo-mcp", "a.docx").AddSharePointFile($"{Tools}/azdo-mcp", "b.pdf").AddSharePointFile($"{Tools}/opencode", "keep.txt");
    }

    public ValueTask DisposeAsync() => _h.DisposeAsync();

    private static WriteRoot Root() => new()
    {
        SiteUrl = Site,
        Path = Tools,
        Exclude = ["opencode"],
        LinkUrlPrefixes = ["https://github.com/trosinde/"],
    };

    private static Dictionary<string, object?> Args(params (string Key, object? Value)[] values) => values.ToDictionary(v => v.Key, v => v.Value);

    [Theory]
    [InlineData("..")]
    [InlineData("azdo-mcp/..")]
    [InlineData("../opencode")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("%2e%2e")]
    [InlineData("opencode")]
    [InlineData("OpenCode")]
    public void Folder_names_that_leave_or_hit_the_exclude_list_are_refused(string folder)
    {
        var ex = Assert.Throws<IntranetMcpException>(() => WriteRootPolicy.Resolve(Root(), folder, allowRoot: false));
        Assert.Equal(ErrorCodes.InvalidArgument, ex.Code);
    }

    [Fact]
    public void One_folder_name_resolves_below_the_root_and_empty_means_the_root_only_when_allowed()
    {
        Assert.Equal($"{Tools}/azdo-mcp", WriteRootPolicy.Resolve(Root(), "azdo-mcp", allowRoot: false).Path);
        Assert.Equal(Tools, WriteRootPolicy.Resolve(Root(), null, allowRoot: true).Path);
        Assert.Throws<IntranetMcpException>(() => WriteRootPolicy.Resolve(Root(), null, allowRoot: false));
    }

    [Theory]
    [InlineData("https://github.com/trosinde/azdo-mcp", true)]
    [InlineData("https://github.com/other/x", false)]
    [InlineData("http://github.com/trosinde/x", false)]
    [InlineData("https://github.com/trosinde@evil.example/x", false)]
    [InlineData("https://user:pw@github.com/trosinde/x", false)]
    public void Link_targets_must_match_a_prefix(string url, bool allowed)
    {
        if (allowed)
        {
            Assert.Equal(url, WriteRootPolicy.LinkTarget(Root(), url).AbsoluteUri);
        }
        else
        {
            Assert.Throws<IntranetMcpException>(() => WriteRootPolicy.LinkTarget(Root(), url));
        }
    }

    [Fact]
    public void Plans_are_single_use_expire_and_bound_to_client_and_folder()
    {
        var time = new ManualTime();
        var store = new DeletePlanStore(time);
        var file = new SharePointItem("a", "/x/a", "1", 1, null, false);

        var id = store.Add("c", "/x", [file]);
        Assert.Null(store.Take(id, "other", "/x"));
        id = store.Add("c", "/x", [file]);
        Assert.Null(store.Take(id, "c", "/y"));
        id = store.Add("c", "/x", [file]);
        Assert.NotNull(store.Take(id, "c", "/x"));
        Assert.Null(store.Take(id, "c", "/x"));
        id = store.Add("c", "/x", [file]);
        time.Advance(DeletePlanStore.Lifetime + TimeSpan.FromSeconds(1));
        Assert.Null(store.Take(id, "c", "/x"));
    }

    [Fact]
    public void Write_tools_default_to_blocked_and_never_to_allowed()
    {
        var permissions = new ToolPermissions();
        Assert.Equal(AccessMode.Blocked, permissions.ModeFor(ToolInfos.SharePointDelete));
        Assert.False(permissions.IsOffered(ToolInfos.SharePointUploadLink));

        permissions.Groups[ToolGroup.SharePointWrite] = AccessMode.Allowed;
        Assert.Equal(AccessMode.Ask, permissions.ModeFor(ToolInfos.SharePointDelete));
    }

    [Fact]
    public async Task Blocked_group_is_not_listed_and_a_call_fails()
    {
        _h.Settings.ToolPermissions.Groups.Remove(ToolGroup.SharePointWrite);
        _h.Republish();
        var client = await _h.ConnectAsync();

        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.DoesNotContain(tools, t => t.Name.StartsWith("sharepoint_", StringComparison.Ordinal));
        var result = await _h.Gate.RunAsync(ToolInfos.SharePointList, null, "Claude Code", _ => throw new InvalidOperationException("must not run"), TestContext.Current.CancellationToken);
        Assert.True(result.IsError);
    }

    [Fact]
    public async Task List_returns_files_and_folders_without_a_dialog()
    {
        var json = await _h.OkAsync(ToolInfos.SharePointList, Args(("folder", "azdo-mcp")));

        Assert.Equal(["a.docx", "b.pdf", "sub"], json.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()!).Order());
        Assert.Empty(_h.Broker.Pending);
    }

    [Fact]
    public async Task Excluded_folder_is_refused_before_anything_is_asked()
    {
        var (code, _) = await _h.ErrorAsync(ToolInfos.SharePointDelete, Args(("folder", "opencode")));

        Assert.Equal(ErrorCodes.InvalidArgument, code);
        Assert.Empty(_h.Broker.Pending);
        Assert.Empty(_h.Browser.SharePointWrites);
    }

    [Fact]
    public async Task Dry_run_writes_nothing_and_a_real_delete_needs_its_plan()
    {
        var plan = await _h.OkAsync(ToolInfos.SharePointDelete, Args(("folder", "azdo-mcp")));
        Assert.True(plan.GetProperty("dry_run").GetBoolean());
        Assert.Equal(2, plan.GetProperty("files").GetArrayLength());
        Assert.Empty(_h.Browser.SharePointWrites);

        var (code, _) = await _h.ErrorAsync(ToolInfos.SharePointDelete, Args(("folder", "azdo-mcp"), ("dry_run", false)));
        Assert.Equal(ErrorCodes.InvalidArgument, code);
        Assert.Empty(_h.Browser.SharePointWrites);
    }

    [Fact]
    public async Task Approved_delete_recycles_files_keeps_folders_and_skips_changes()
    {
        var plan = await _h.OkAsync(ToolInfos.SharePointDelete, Args(("folder", "azdo-mcp")));
        var id = plan.GetProperty("plan_id").GetString();
        _h.Browser.AddSharePointFile($"{Tools}/azdo-mcp", "new.txt");

        var call = _h.OkAsync(ToolInfos.SharePointDelete, Args(("folder", "azdo-mcp"), ("dry_run", false), ("plan_id", id)));
        await _h.AnswerAsync(ApprovalChoice.AllowOnce);
        var json = await call;

        Assert.Equal(2, json.GetProperty("recycled").GetArrayLength());
        Assert.Equal([$"{Tools}/azdo-mcp/a.docx", $"{Tools}/azdo-mcp/b.pdf"], _h.Browser.RecycleBin.Order());
        Assert.Contains(json.GetProperty("skipped").EnumerateArray(), s => s.GetProperty("name").GetString() == "sub");
        Assert.Contains(json.GetProperty("skipped").EnumerateArray(), s => s.GetProperty("name").GetString() == "new.txt");
        Assert.Equal(CallResult.Approved, _h.Audit.Last.Result);
    }

    [Fact]
    public async Task Denied_delete_changes_nothing_and_the_plan_is_used_up()
    {
        var plan = await _h.OkAsync(ToolInfos.SharePointDelete, Args(("folder", "azdo-mcp")));
        var args = Args(("folder", "azdo-mcp"), ("dry_run", false), ("plan_id", plan.GetProperty("plan_id").GetString()));

        var call = _h.ErrorAsync(ToolInfos.SharePointDelete, args);
        await _h.AnswerAsync(ApprovalChoice.Deny);

        Assert.Equal(ErrorCodes.DeniedByUser, (await call).Code);
        Assert.Empty(_h.Browser.SharePointWrites);
        Assert.Equal(ErrorCodes.InvalidArgument, (await _h.ErrorAsync(ToolInfos.SharePointDelete, args)).Code);
    }

    [Fact]
    public async Task Write_dialogs_offer_no_remembered_choice()
    {
        var call = _h.ErrorAsync(ToolInfos.SharePointUploadLink, Args(("folder", "azdo-mcp"), ("url", "https://github.com/trosinde/azdo-mcp")));
        await Wait.UntilAsync(() => _h.Broker.Pending.Count == 1, "the prompt");
        var id = _h.Broker.Pending[0].Id;

        Assert.Throws<ArgumentException>(() => _h.Broker.Answer(id, ApprovalChoice.AlwaysAllow, null));
        _h.Broker.Answer(id, ApprovalChoice.Deny, null);
        await call;
    }

    [Fact]
    public async Task Link_upload_needs_approval_a_matching_prefix_and_respects_overwrite()
    {
        var other = await _h.ErrorAsync(ToolInfos.SharePointUploadLink, Args(("folder", "azdo-mcp"), ("url", "https://example.com/x")));
        Assert.Equal(ErrorCodes.InvalidArgument, other.Code);
        Assert.Empty(_h.Broker.Pending);

        var args = Args(("folder", "azdo-mcp"), ("url", "https://github.com/trosinde/azdo-mcp"));
        var call = _h.OkAsync(ToolInfos.SharePointUploadLink, args);
        await _h.AnswerAsync(ApprovalChoice.AllowOnce);
        await call;
        Assert.Contains("URL=https://github.com/trosinde/azdo-mcp", _h.Browser.SharePointContent($"{Tools}/azdo-mcp/GitHub.url"));

        var again = _h.ErrorAsync(ToolInfos.SharePointUploadLink, args);
        await _h.AnswerAsync(ApprovalChoice.AllowOnce);
        Assert.Contains("already exists", (await again).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Blocked_site_stays_blocked_for_write_tools()
    {
        _h.Block("mt1.sharepoint.com");

        var (code, _) = await _h.ErrorAsync(ToolInfos.SharePointUploadLink, Args(("folder", "azdo-mcp"), ("url", "https://github.com/trosinde/azdo-mcp")));

        Assert.Equal(ErrorCodes.Blocked, code);
        Assert.Empty(_h.Broker.Pending);
        Assert.Empty(_h.Browser.SharePointWrites);
    }
}
