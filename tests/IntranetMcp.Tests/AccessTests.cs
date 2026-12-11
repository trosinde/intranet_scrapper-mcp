using IntranetMcp.Core;
using IntranetMcp.Core.Access;
using IntranetMcp.Core.Permissions;
using IntranetMcp.Core.Sites;

namespace IntranetMcp.Tests;

/// <summary>approval-flow and tool-permissions specs: broker, controller, guard.</summary>
public sealed class AccessTests : IDisposable
{
    private readonly ManualTime _time = new();
    private readonly SessionAllowances _session = new();
    private readonly List<(SitePattern Pattern, AccessMode Mode)> _saved = [];
    private readonly ApprovalBroker _broker;
    private readonly ToolPermissions _permissions = new();
    private SiteRuleSet _rules = SiteRuleSet.Empty;

    public AccessTests()
    {
        _broker = new ApprovalBroker(_time, () => TimeSpan.FromSeconds(120), (p, m) =>
        {
            _saved.Add((p, m));
            _rules = new SiteRuleSet([.. _rules.Rules.Where(r => !r.Pattern.Equals(p)), new SiteRule(p, m, Source: RuleSource.Dialog)], _rules.DefaultMode);
        }, _session);
        Access = new AccessController(() => _rules, () => _permissions, _broker, _session);
    }

    private AccessController Access { get; }

    public void Dispose() => _broker.Dispose();

    private static ApprovalRequest Req(string url, Uri? from = null) => new("Claude Code", ToolInfos.ReadPage, new Uri(url), from, "reason");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<ApprovalPrompt> PromptAsync(int count = 1)
    {
        await Wait.UntilAsync(() => _broker.Pending.Count > 0 && _broker.Pending[0].Count == count, $"a prompt with {count} calls");
        return _broker.Pending[0];
    }

    [Fact]
    public async Task Allow_once_runs_the_call_and_saves_nothing()
    {
        var call = _broker.RequestAsync(Req("https://wiki.example.local/a"), Ct);
        var prompt = await PromptAsync();

        Assert.True(_broker.Answer(prompt.Id, ApprovalChoice.AllowOnce));

        Assert.Equal(ApprovalOutcome.Allowed, await call);
        Assert.Empty(_saved);
        Assert.Empty(_broker.Pending);
        Assert.False(_broker.Answer(prompt.Id, ApprovalChoice.Deny));
    }

    [Fact]
    public async Task Three_pages_of_one_site_share_one_prompt()
    {
        var calls = new[] { "a", "b", "c" }.Select(p => _broker.RequestAsync(Req($"https://wiki.example.local/{p}"), Ct)).ToList();
        var other = _broker.RequestAsync(Req("https://jira.example.local/x"), Ct);

        await Wait.UntilAsync(() => _broker.Pending.Count == 2, "two prompts");
        var prompt = _broker.Pending.Single(p => p.Site == "wiki.example.local");
        Assert.Equal("3 pages", prompt.CountText);
        Assert.Equal("1 page", _broker.Pending.Single(p => p.Site == "jira.example.local").CountText);
        Assert.Equal(_time.GetUtcNow().AddSeconds(120), prompt.Expires);
        Assert.Equal("wiki.example.local/a", prompt.Scopes[0].ToString());

        _broker.Answer(prompt.Id, ApprovalChoice.AllowOnce);

        Assert.All(await Task.WhenAll(calls), o => Assert.Equal(ApprovalOutcome.Allowed, o));
        Assert.False(other.IsCompleted);
        _broker.DenyAll();
        Assert.Equal(ApprovalOutcome.Denied, await other);
    }

    [Fact]
    public async Task Always_allow_the_site_saves_a_rule_and_settles_covered_calls()
    {
        var a = _broker.RequestAsync(Req("https://wiki.example.local/a"), Ct);
        var b = _broker.RequestAsync(Req("https://wiki.example.local/b"), Ct);
        var prompt = await PromptAsync(2);

        _broker.Answer(prompt.Id, ApprovalChoice.AlwaysAllow, SitePattern.Parse("wiki.example.local"));

        Assert.Equal(ApprovalOutcome.AllowedByRule, await a);
        Assert.Equal(ApprovalOutcome.AllowedByRule, await b);
        Assert.Equal((SitePattern.Parse("wiki.example.local"), AccessMode.Allowed), Assert.Single(_saved));
    }

    [Fact]
    public async Task Always_block_a_path_settles_only_calls_inside_it()
    {
        var hr = _broker.RequestAsync(Req("https://wiki.example.local/display/HR/Salaries"), Ct);
        var lab = _broker.RequestAsync(Req("https://wiki.example.local/display/LAB"), Ct);
        var prompt = await PromptAsync(2);

        _broker.Answer(prompt.Id, ApprovalChoice.AlwaysBlock, SitePattern.Parse("wiki.example.local/display/HR"));

        Assert.Equal(ApprovalOutcome.BlockedByRule, await hr);
        Assert.False(lab.IsCompleted);
        Assert.Equal("1 page", Assert.Single(_broker.Pending).CountText);
        Assert.Equal((SitePattern.Parse("wiki.example.local/display/HR"), AccessMode.Blocked), Assert.Single(_saved));
        _broker.Answer(_broker.Pending[0].Id, ApprovalChoice.Deny);
        Assert.Equal(ApprovalOutcome.Denied, await lab);
    }

    [Fact]
    public async Task Domain_scope_settles_calls_of_other_sites()
    {
        var wiki = _broker.RequestAsync(Req("https://wiki.example.local/a"), Ct);
        var jira = _broker.RequestAsync(Req("https://jira.example.local/b"), Ct);
        await Wait.UntilAsync(() => _broker.Pending.Count == 2, "two prompts");

        _broker.Answer(_broker.Pending[0].Id, ApprovalChoice.AllowForSession, SitePattern.Parse("*.example.local"));

        Assert.Equal(ApprovalOutcome.AllowedForSession, await wiki);
        Assert.Equal(ApprovalOutcome.AllowedForSession, await jira);
        Assert.True(_session.Covers(new Uri("https://other.example.local/")));
        Assert.Empty(_saved);
    }

    [Fact]
    public async Task Scope_must_cover_the_prompt()
    {
        _ = _broker.RequestAsync(Req("https://wiki.example.local/a"), Ct);
        var prompt = await PromptAsync();

        Assert.Throws<ArgumentException>(() => _broker.Answer(prompt.Id, ApprovalChoice.AlwaysAllow, SitePattern.Parse("jira.example.local")));
        Assert.Single(_broker.Pending);
        _broker.DenyAll();
    }

    [Fact]
    public async Task No_answer_denies_after_the_timeout()
    {
        var call = _broker.RequestAsync(Req("https://wiki.example.local/a"), Ct);
        await PromptAsync();

        _time.Advance(TimeSpan.FromSeconds(119));
        Assert.False(call.IsCompleted);
        _time.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(ApprovalOutcome.TimedOut, await call);
        Assert.Empty(_broker.Pending);
    }

    [Fact]
    public async Task Cancelled_call_leaves_the_prompt()
    {
        using var cts = new CancellationTokenSource();
        var call = _broker.RequestAsync(Req("https://wiki.example.local/a"), cts.Token);
        await PromptAsync();

        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
        Assert.Empty(_broker.Pending);
    }

    [Fact]
    public async Task Controller_allows_without_asking_when_the_site_is_allowed()
    {
        _rules = new SiteRuleSet([new SiteRule(SitePattern.Parse("wiki.example.local"), AccessMode.Allowed)]);

        var verdict = await Access.AuthorizeAsync(new AccessRequest("c", ToolInfos.ReadPage, new Uri("https://wiki.example.local/")), Ct);

        Assert.True(verdict.Allowed);
        Assert.Equal(CallResult.Ok, verdict.Result);
        Assert.Equal("wiki.example.local", verdict.Decision!.RuleText);
    }

    [Fact]
    public async Task Screenshots_need_approval_on_an_allowed_site_and_reading_does_not()
    {
        _rules = new SiteRuleSet([new SiteRule(SitePattern.Parse("wiki.example.local"), AccessMode.Allowed)]);
        _permissions.Groups[ToolGroup.Screenshots] = AccessMode.Ask;

        var read = await Access.AuthorizeAsync(new AccessRequest("c", ToolInfos.ReadPage, new Uri("https://wiki.example.local/")), Ct);
        var shot = Access.AuthorizeAsync(new AccessRequest("c", ToolInfos.Screenshot, new Uri("https://wiki.example.local/")), Ct);
        var prompt = await PromptAsync();

        Assert.True(read.Allowed);
        Assert.StartsWith("Tool intranet_screenshot needs approval", prompt.First.Reason, StringComparison.Ordinal);
        _broker.Answer(prompt.Id, ApprovalChoice.AllowOnce);
        Assert.Equal(CallResult.Approved, (await shot).Result);
    }

    [Fact]
    public async Task Blocked_site_wins_over_an_allowed_tool()
    {
        _rules = new SiteRuleSet([new SiteRule(SitePattern.Parse("hr.example.local"), AccessMode.Blocked)]);

        var verdict = await Access.AuthorizeAsync(new AccessRequest("c", ToolInfos.ReadPage, new Uri("https://hr.example.local/")), Ct);

        Assert.False(verdict.Allowed);
        Assert.Equal(ErrorCodes.Blocked, verdict.Code);
        Assert.Equal("Blocked: rule hr.example.local", verdict.Message);
    }

    [Fact]
    public async Task Blocked_tool_wins_over_an_allowed_site_and_redirect_hops_ignore_the_tool_mode()
    {
        _rules = new SiteRuleSet([new SiteRule(SitePattern.Parse("wiki.example.local"), AccessMode.Allowed)]);
        _permissions.Tools[ToolInfos.ReadPage] = AccessMode.Blocked;

        var first = await Access.AuthorizeAsync(new AccessRequest("c", ToolInfos.ReadPage, new Uri("https://wiki.example.local/")), Ct);
        var hop = await Access.AuthorizeAsync(new AccessRequest("c", ToolInfos.ReadPage, new Uri("https://wiki.example.local/"), new Uri("https://wiki.example.local/old")), Ct);

        Assert.StartsWith("Tool blocked", first.Message, StringComparison.Ordinal);
        Assert.True(hop.Allowed);
        Assert.False(Access.CheckCall(ToolInfos.ReadPage).Allowed);
        Assert.True(Access.CheckCall(ToolInfos.Ping).Allowed);
    }

    [Fact]
    public async Task Ask_on_both_shows_one_dialog_and_deny_fails_the_call()
    {
        _permissions.Groups[ToolGroup.Read] = AccessMode.Ask;
        var call = Access.AuthorizeAsync(new AccessRequest("c", ToolInfos.ReadPage, new Uri("https://wiki.example.local/")), Ct);
        var prompt = await PromptAsync();

        Assert.Equal("No rule for wiki.example.local – default: Ask", prompt.First.Reason);
        _broker.Answer(prompt.Id, ApprovalChoice.Deny);
        var verdict = await call;

        Assert.Equal(CallResult.Denied, verdict.Result);
        Assert.Equal(ErrorCodes.DeniedByUser, verdict.Code);
        Assert.StartsWith("Denied by the user", verdict.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Timeout_and_session_allowance()
    {
        var call = Access.AuthorizeAsync(new AccessRequest("c", ToolInfos.ReadPage, new Uri("https://wiki.example.local/")), Ct);
        await PromptAsync();
        _time.Advance(TimeSpan.FromMinutes(3));
        var verdict = await call;
        Assert.Equal(ErrorCodes.TimeoutApproval, verdict.Code);
        Assert.StartsWith("No answer – denied", verdict.Message, StringComparison.Ordinal);

        _session.Add(SitePattern.Parse("wiki.example.local"));
        var again = await Access.AuthorizeAsync(new AccessRequest("c", ToolInfos.ReadPage, new Uri("https://wiki.example.local/x")), Ct);
        Assert.Equal(CallResult.Approved, again.Result);
    }

    [Fact]
    public async Task Always_block_from_the_dialog_logs_the_new_rule()
    {
        var call = Access.AuthorizeAsync(new AccessRequest("c", ToolInfos.ReadPage, new Uri("https://wiki.example.local/display/HR/x")), Ct);
        var prompt = await PromptAsync();

        _broker.Answer(prompt.Id, ApprovalChoice.AlwaysBlock, prompt.Scopes.Single(s => s.ToString() == "wiki.example.local/display/HR").Pattern);
        var verdict = await call;

        Assert.Equal(CallResult.Denied, verdict.Result);
        Assert.Equal("wiki.example.local/display/HR", verdict.Decision!.RuleText);
        Assert.Equal(AccessMode.Blocked, _rules.Decide(new Uri("https://wiki.example.local/display/HR/y")).Mode);
    }

    [Fact]
    public async Task Paused_access_fails_every_call()
    {
        var events = 0;
        Access.PausedChanged += (_, _) => events++;
        Access.Pause();
        Access.Pause();

        var verdict = await Access.AuthorizeAsync(new AccessRequest("c", ToolInfos.ReadPage, new Uri("https://wiki.example.local/")), Ct);

        Assert.True(Access.Paused);
        Assert.Equal(CallResult.Paused, verdict.Result);
        Assert.StartsWith("Paused by the user", verdict.Message, StringComparison.Ordinal);
        Assert.Equal(CallResult.Paused, Access.CheckCall(ToolInfos.Ping).Result);
        Access.Resume();
        Assert.Equal(2, events);
        Assert.True(Access.CheckCall(ToolInfos.Ping).Allowed);
    }

    [Fact]
    public async Task Guard_blocks_a_redirect_to_a_blocked_site()
    {
        _rules = new SiteRuleSet([
            new SiteRule(SitePattern.Parse("go.example.local"), AccessMode.Allowed),
            new SiteRule(SitePattern.Parse("hr.example.local"), AccessMode.Blocked),
        ]);
        var guard = new NavigationGuard(Access, "c", ToolInfos.ReadPage, ["login.microsoftonline.com"]);

        var first = await guard.CheckHopAsync(new Uri("https://go.example.local/x"), null, Ct);
        var second = await guard.CheckHopAsync(new Uri("https://hr.example.local/"), new Uri("https://go.example.local/x"), Ct);

        Assert.True(first.Proceed);
        Assert.False(second.Proceed);
        Assert.Equal("Blocked: redirect to hr.example.local", second.Message);
        Assert.Equal("go.example.local", guard.First!.Decision!.RuleText);
        Assert.Equal(CallResult.Blocked, guard.Refused!.Result);
        Assert.Equal(2, guard.Hops.Count);
    }

    [Fact]
    public async Task Guard_lets_sign_in_hosts_pass_as_redirect_hops_but_not_built_in_blocks()
    {
        _rules = new SiteRuleSet([new SiteRule(SitePattern.Parse("contoso.sharepoint.com"), AccessMode.Allowed)], AccessMode.Blocked);
        var guard = new NavigationGuard(Access, "c", ToolInfos.ReadPage, ["login.microsoftonline.com"]);
        var from = new Uri("https://contoso.sharepoint.com/sites/Lab");

        Assert.True((await guard.CheckHopAsync(from, null, Ct)).Proceed);
        Assert.True((await guard.CheckHopAsync(new Uri("https://login.microsoftonline.com/common/oauth2"), from, Ct)).Proceed);
        Assert.True((await guard.CheckHopAsync(from, new Uri("https://login.microsoftonline.com/x"), Ct)).Proceed);
        var loop = await guard.CheckHopAsync(new Uri("http://127.0.0.1/"), from, Ct);
        Assert.Equal("Blocked: redirect to 127.0.0.1 (loopback address)", loop.Message);
        Assert.False((await guard.CheckHopAsync(new Uri("https://login.microsoftonline.com/"), null, Ct)).Proceed);
        Assert.True(guard.IsSignInHost(new Uri("https://LOGIN.microsoftonline.com/")));
    }

    [Fact]
    public async Task Guard_records_approval()
    {
        var guard = new NavigationGuard(Access, "c", ToolInfos.ReadPage, []);
        var hop = guard.CheckHopAsync(new Uri("https://wiki.example.local/"), null, Ct);
        var prompt = await PromptAsync();
        _broker.Answer(prompt.Id, ApprovalChoice.AllowOnce);

        Assert.True((await hop).Proceed);
        Assert.True(guard.Approved);
        Assert.Null(guard.Refused);
    }

    [Fact]
    public void Verdict_and_hop_errors_convert_to_exceptions()
    {
        Assert.Equal(ErrorCodes.Blocked, new AccessVerdict(false, CallResult.Blocked, null).ToException().Code);
        Assert.Equal(ErrorCodes.Paused, new IntranetMcp.Core.Browsing.HopVerdict(false, ErrorCodes.Paused, "p").ToException().Code);
        Assert.Equal(ErrorCodes.Blocked, new IntranetMcp.Core.Browsing.HopVerdict(false).ToException().Code);
    }
}

public sealed class SessionAllowanceTests
{
    [Fact]
    public void Revoke_removes_the_pattern_and_raises_changed()
    {
        var session = new SessionAllowances();
        var changes = 0;
        session.Changed += (_, _) => changes++;
        var jira = IntranetMcp.Core.Sites.SitePattern.Parse("jira.example.local");

        session.Add(jira);
        session.Add(jira);
        Assert.True(session.Covers(new Uri("https://jira.example.local/browse/LAB-1")));

        Assert.True(session.Remove(jira));
        Assert.False(session.Remove(jira));
        Assert.False(session.Covers(new Uri("https://jira.example.local/browse/LAB-1")));
        session.Clear();
        Assert.Equal(3, changes);
    }
}
