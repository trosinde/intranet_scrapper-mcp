using IntranetMcp.Core.Access;
using IntranetMcp.Core.Audit;
using IntranetMcp.Core.Sites;

namespace IntranetMcp.Tests;

/// <summary>audit-log spec: records, redaction, retention, mode now, filters, CSV, new sites.</summary>
public sealed class AuditLogTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 12, 8, 0, 0, TimeSpan.Zero);
    private readonly TempDir _dir = new();
    private readonly SqliteAuditLog _log;

    public AuditLogTests() => _log = new SqliteAuditLog(_dir.File("audit.db"));

    public void Dispose()
    {
        _log.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        _dir.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static AuditRecord Rec(
        string site, string path, CallResult result = CallResult.Ok, string? rule = "default", int minutes = 0, string client = "Claude Code", string tool = "intranet_read_page") =>
        new(T0.AddMinutes(minutes), client, tool, "https", site, path, result, rule, 12, 345);

    [Fact]
    public void Query_strings_and_fragments_are_redacted()
    {
        var url = new Uri("https://wiki.example.local/display/LAB/Home?token=abc#top");

        Assert.Equal("/display/LAB/Home?…", UrlRedaction.Path(url, keepQuery: false));
        Assert.Equal("/display/LAB/Home?token=abc#top", UrlRedaction.Path(url, keepQuery: true));
        Assert.Equal("/a", UrlRedaction.Path(new Uri("https://wiki.example.local/a"), keepQuery: false));
    }

    [Fact]
    public async Task Records_round_trip_newest_first()
    {
        var changed = 0;
        _log.Changed += (_, _) => changed++;
        await _log.WriteAsync(Rec("wiki.example.local", "/a"), Ct);
        var id = await _log.WriteAsync(Rec("jira.example.local", "/b?…", CallResult.Approved, "jira.example.local", 5), Ct);

        var rows = await _log.QueryAsync(new AuditFilter(), Ct);

        Assert.Equal(2, changed);
        Assert.Equal(id, rows[0].Id);
        Assert.Equal(T0.AddMinutes(5), rows[0].Time);
        Assert.Equal("Claude Code", rows[0].Client);
        Assert.Equal("intranet_read_page", rows[0].Tool);
        Assert.Equal("jira.example.local", rows[0].Site);
        Assert.Equal("/b?…", rows[0].Path);
        Assert.Equal(CallResult.Approved, rows[0].Result);
        Assert.Equal("jira.example.local", rows[0].Rule);
        Assert.Equal(12, rows[0].DurationMs);
        Assert.Equal(345, rows[0].Size);
        Assert.Equal("wiki.example.local", rows[1].Site);
    }

    [Fact]
    public async Task Filters()
    {
        await _log.WriteAsync(Rec("wiki.example.local", "/display/HR", CallResult.Blocked, "wiki.example.local/display/HR", 0), Ct);
        await _log.WriteAsync(Rec("wiki.example.local", "/display/LAB", CallResult.Ok, "default", 10, client: "OpenCode"), Ct);
        await _log.WriteAsync(Rec("jira.example.local", "/browse/LAB-1", CallResult.Ok, "default", 20), Ct);
        await _log.WriteAsync(new AuditRecord(T0.AddMinutes(30), "Claude Code", "ping", "", "", "", CallResult.Ok, null, 1, 10), Ct);

        Assert.Equal(2, (await _log.QueryAsync(new AuditFilter(WithoutRule: true), Ct)).Count);
        Assert.Equal("OpenCode", Assert.Single(await _log.QueryAsync(new AuditFilter(Client: "OpenCode"), Ct)).Client);
        Assert.Equal(2, (await _log.QueryAsync(new AuditFilter(Site: "WIKI.example.local"), Ct)).Count);
        Assert.Equal(CallResult.Blocked, Assert.Single(await _log.QueryAsync(new AuditFilter(Result: CallResult.Blocked), Ct)).Result);
        Assert.Equal(2, (await _log.QueryAsync(new AuditFilter(Search: "LAB"), Ct)).Count);
        Assert.Equal(2, (await _log.QueryAsync(new AuditFilter(From: T0.AddMinutes(5), To: T0.AddMinutes(25)), Ct)).Count);
        Assert.Single(await _log.QueryAsync(new AuditFilter(Limit: 1), Ct));
        Assert.Equal(["Claude Code", "OpenCode"], await _log.ClientsAsync(Ct));
    }

    [Fact]
    public async Task Retention_and_clear()
    {
        await _log.WriteAsync(Rec("wiki.example.local", "/old", minutes: -31 * 24 * 60), Ct);
        await _log.WriteAsync(Rec("wiki.example.local", "/new"), Ct);

        Assert.Equal(1, await _log.DeleteOlderThanAsync(T0.AddDays(-30), Ct));
        Assert.Equal("/new", Assert.Single(await _log.QueryAsync(new AuditFilter(), Ct)).Path);
        Assert.Equal(1, await _log.ClearAsync(Ct));
        Assert.Empty(await _log.QueryAsync(new AuditFilter(), Ct));
        Assert.Equal(0, await _log.ClearAsync(Ct));
    }

    [Fact]
    public void Mode_now_follows_rules_added_later()
    {
        var row = Rec("wiki.example.local", "/display/HR/Salaries?…", CallResult.Approved);
        var blocked = new SiteRuleSet([new SiteRule(SitePattern.Parse("wiki.example.local/display/HR"), AccessMode.Blocked)]);

        Assert.Equal(AccessMode.Ask, row.ModeNow(SiteRuleSet.Empty));
        Assert.Equal(AccessMode.Blocked, row.ModeNow(blocked));
        Assert.True(row.DecidedByDefault);
        Assert.Null(new AuditRecord(T0, "c", "ping", "", "", "", CallResult.Ok, null, 0, 0).ModeNow(blocked));
    }

    [Fact]
    public async Task New_sites_lists_default_decisions_without_a_rule()
    {
        await _log.WriteAsync(Rec("jira.example.local", "/a", CallResult.Approved, minutes: 1), Ct);
        await _log.WriteAsync(Rec("jira.example.local", "/b", CallResult.Denied, minutes: 2), Ct);
        await _log.WriteAsync(Rec("wiki.example.local", "/c", CallResult.Ok, "wiki.example.local", 3), Ct);
        await _log.WriteAsync(Rec("files.example.local:8443", "/d", minutes: 4), Ct);
        await _log.WriteAsync(Rec("old.example.local", "/e", minutes: 0), Ct);
        var dismissed = new Dictionary<string, DateTimeOffset> { ["old.example.local"] = T0.AddMinutes(1) };

        var sites = await _log.NewSitesAsync(SiteRuleSet.Empty, dismissed, Ct);

        Assert.Equal(["files.example.local:8443", "jira.example.local"], sites.Select(s => s.Site));
        Assert.Equal(2, sites[1].Calls);
        Assert.Equal(T0.AddMinutes(2), sites[1].LastCall);

        var withRule = new SiteRuleSet([new SiteRule(SitePattern.Parse("jira.example.local"), AccessMode.Allowed)]);
        Assert.DoesNotContain(await _log.NewSitesAsync(withRule, dismissed, Ct), s => s.Site == "jira.example.local");

        await _log.WriteAsync(Rec("old.example.local", "/f", minutes: 5), Ct);
        Assert.Contains(await _log.NewSitesAsync(SiteRuleSet.Empty, dismissed, Ct), s => s.Site == "old.example.local");
    }

    [Fact]
    public void Csv_export_quotes_and_guards_formulas()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("Test/Plus1", TimeSpan.FromHours(1), "Test", "Test");
        var rows = new[]
        {
            Rec("wiki.example.local", "/a,b", client: "=cmd|' /C calc'!A0"),
            new AuditRecord(T0, "c", "ping", "", "", "", CallResult.Ok, null, 1, 2),
        };

        var csv = SqliteAuditLog.ToCsv(rows, SiteRuleSet.Empty, zone);
        var lines = csv.Split("\r\n");

        Assert.Equal("time,client,tool,site,path,result,rule,now,duration_ms,size", lines[0]);
        Assert.Equal("2026-11-12 09:00:00,'=cmd|' /C calc'!A0,intranet_read_page,wiki.example.local,\"/a,b\",ok,default,Ask,12,345", lines[1]);
        Assert.Equal("2026-11-12 09:00:00,c,ping,,,ok,,,1,2", lines[2]);
    }
}
