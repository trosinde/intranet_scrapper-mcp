using IntranetMcp.Core;
using IntranetMcp.Core.Access;
using IntranetMcp.Core.Audit;
using IntranetMcp.Core.Clients;
using IntranetMcp.Core.Sites;
using IntranetMcp.Manager;
using IntranetMcp.Manager.Hosting;
using IntranetMcp.Manager.Shell;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace IntranetMcp.Screenshots;

/// <summary>
/// The Manager's real composition (not started: no pipe, no browser) on a temporary data folder with placeholder
/// sites, log rows, a session exception and a waiting approval. Hosts are *.example.local and contoso.sharepoint.com.
/// </summary>
internal sealed class Fixture : IAsyncDisposable
{
    public const string ProgramFolder = @"C:\Users\max.muster\AppData\Local\IntranetMcp\current";

    /// <summary>Shown on the page Browser instead of the runner's Edge, so two runs render the same pixels.</summary>
    public const string EdgePlaceholder = "Microsoft Edge 140.0.0.0";

    /// <summary>Every run sees the same time; the log, "min ago" and the approval countdown stay the same.</summary>
    public static TimeProvider Clock { get; } = new FixedClock(new DateTimeOffset(2026, 11, 12, 9, 30, 0, TimeSpan.Zero));

    private readonly string _root = Path.Combine(Path.GetTempPath(), "intranetmcp-screenshots", Guid.NewGuid().ToString("N"));
    private IHost? _host;

    public IServiceProvider Services => _host!.Services;

    public string Root => _root;

    public static async Task<Fixture> CreateAsync(App app)
    {
        var fx = new Fixture();
        var data = Path.Combine(fx._root, "data");
        var profile = Path.Combine(fx._root, "profile");
        Directory.CreateDirectory(data);
        Directory.CreateDirectory(profile);
        // Empty search path: whether the runner has a Copilot CLI must not change the picture.
        var setup = new ClientSetupService(new ClientEnvironment(Path.Combine(profile, "AppData", "Roaming"), profile,
            Path.Combine(ProgramFolder, ProductInfo.BridgeExeName), LocalAppData: @"C:\Users\max.muster\AppData\Local", SearchPath: ""));
        setup.WriteEntry(setup.ClaudeCodeConfig, ["mcpServers", ClientSetupService.ServerName], setup.ClaudeDesktopEntry());
        setup.WriteVsCode();
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(profile, ".config", "opencode")).FullName, "opencode.jsonc"),
            "{ \"mcp\": { \"servers\": {} } }");
        setup.WriteOpenCode();

        fx._host = ManagerHost.Build("S-1-5-21-1000-1000-1000-1001", "screenshots", new AppPaths(data), services =>
        {
            Ui.Register(services, app);
            services.AddSingleton(setup);
            services.AddSingleton(new ManagerEnvironment(Path.Combine(ProgramFolder, ProductInfo.ManagerExeName)));
            services.AddSingleton(new EdgeInstallation(EdgePlaceholder));
        }, Clock);

        var rules = fx.Services.GetRequiredService<SiteRuleStore>();
        rules.Upsert(new SiteRule(SitePattern.Parse("wiki.example.local"), AccessMode.Allowed, "Team wiki",
            "https://wiki.example.local/dosearchsite.action?queryString={query}", "#main-content"));
        rules.Upsert(new SiteRule(SitePattern.Parse("contoso.sharepoint.com/sites/Lab"), AccessMode.Allowed, "Lab SharePoint"));
        rules.Upsert(new SiteRule(SitePattern.Parse("jira.example.local"), AccessMode.Ask, "Jira", Source: RuleSource.Dialog));
        rules.Upsert(new SiteRule(SitePattern.Parse("wiki.example.local/display/HR"), AccessMode.Blocked, "HR space", Source: RuleSource.Log));
        rules.Upsert(new SiteRule(SitePattern.Parse("hr.example.local"), AccessMode.Blocked, "HR portal"));

        var audit = fx.Services.GetRequiredService<SqliteAuditLog>();
        var now = Clock.GetUtcNow();
        (int Minutes, string Client, string Tool, string Site, string Path, CallResult Result, string? Rule)[] calls =
        [
            (2, "Claude Code", ToolNames.ReadPage, "wiki.example.local", "/display/LAB/Home", CallResult.Ok, "wiki.example.local"),
            (5, "Claude Code", ToolNames.Search, "wiki.example.local", "/dosearchsite.action?…", CallResult.Ok, "wiki.example.local"),
            (9, "VS Code", ToolNames.ReadDocument, "contoso.sharepoint.com", "/sites/Lab/Shared Documents/Plan.docx", CallResult.Ok, "contoso.sharepoint.com/sites/Lab"),
            (14, "Claude Code", ToolNames.ReadPage, "jira.example.local", "/browse/LAB-42", CallResult.Approved, "jira.example.local"),
            (21, "Claude Code", ToolNames.ReadPage, "wiki.example.local", "/display/HR/Salaries", CallResult.Blocked, "wiki.example.local/display/HR"),
            (33, "VS Code", ToolNames.GetLinks, "docs.example.local", "/handbook", CallResult.Denied, "default"),
            (48, "Claude Code", ToolNames.Screenshot, "wiki.example.local", "/display/LAB/Roadmap", CallResult.Ok, "wiki.example.local"),
            (65, "Claude Code", ToolNames.ReadPage, "status.example.local", "/", CallResult.Timeout, "default"),
            (90, "VS Code", ToolNames.ReadPage, "wiki.example.local", "/display/LAB/Onboarding", CallResult.Ok, "wiki.example.local"),
        ];
        foreach (var c in calls)
        {
            await audit.WriteAsync(new AuditRecord(now.AddMinutes(-c.Minutes), c.Client, c.Tool, "https", c.Site, c.Path, c.Result, c.Rule,
                400 + c.Minutes * 7, 18_000 + c.Minutes * 113), CancellationToken.None);
        }

        fx.Services.GetRequiredService<SessionAllowances>().Add(SitePattern.Parse("files.example.local"));
        return fx;
    }

    /// <summary>Puts one call on jira.example.local into the approval broker; returns its prompt.</summary>
    public async Task<ApprovalPrompt> WaitingApprovalAsync()
    {
        var broker = Services.GetRequiredService<ApprovalBroker>();
        var url = new Uri("https://jira.example.local/browse/LAB-57");
        var request = new ApprovalRequest("Claude Code", ToolNames.ReadPage, url, null, "Rule jira.example.local – Ask");
        _ = broker.RequestAsync(request, CancellationToken.None);
        _ = broker.RequestAsync(request with { Url = new Uri("https://jira.example.local/browse/LAB-58") }, CancellationToken.None);
        for (var i = 0; i < 50 && (broker.Pending.Count == 0 || broker.Pending[0].Count < 2); i++)
        {
            await Task.Delay(20);
        }

        return broker.Pending[0];
    }

    public async ValueTask DisposeAsync()
    {
        Services.GetRequiredService<ApprovalBroker>().DenyAll();
        _host?.Dispose();
        await Task.Yield();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // SQLite may still hold the file for a moment; the temp folder is cleaned up by Windows.
        }
    }
}

internal static class ToolNames
{
    public const string ReadPage = Core.Permissions.ToolInfos.ReadPage;
    public const string GetLinks = Core.Permissions.ToolInfos.GetLinks;
    public const string ReadDocument = Core.Permissions.ToolInfos.ReadDocument;
    public const string Search = Core.Permissions.ToolInfos.Search;
    public const string Screenshot = Core.Permissions.ToolInfos.Screenshot;
}

/// <summary>A clock that stands still, in UTC; timers run on the real clock.</summary>
internal sealed class FixedClock(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}
