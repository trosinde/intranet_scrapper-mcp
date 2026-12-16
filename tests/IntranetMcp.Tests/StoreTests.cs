using IntranetMcp.Core.Configuration;
using IntranetMcp.Core.Permissions;
using IntranetMcp.Core.Sites;

namespace IntranetMcp.Tests;

/// <summary>sites.json and settings.json: atomic save, change event, import/export, broken files, ranges.</summary>
public sealed class StoreTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly ManualTime _time = new();

    public void Dispose() => _dir.Dispose();

    private SiteRuleStore Sites() => new(_dir.File("sites.json"), _time);

    [Fact]
    public void Rules_are_saved_and_apply_at_once()
    {
        var store = Sites();
        store.Load();
        var changed = 0;
        store.Changed += (_, _) => changed++;

        store.Upsert(new SiteRule(SitePattern.Parse("wiki.example.local"), AccessMode.Allowed, "Wiki", "https://wiki.example.local/s?q={query}", "#main-content"));

        Assert.Equal(1, changed);
        Assert.Equal(AccessMode.Allowed, store.Current.Decide(new Uri("https://wiki.example.local/x")).Mode);
        var reloaded = Sites();
        reloaded.Load();
        var rule = Assert.Single(reloaded.Current.Rules);
        Assert.Equal("Wiki", rule.Label);
        Assert.Equal("#main-content", rule.ContentSelector);
        Assert.Equal(_time.GetUtcNow(), rule.Created);
        Assert.Contains("\"pattern\": \"wiki.example.local\"", File.ReadAllText(store.Path), StringComparison.Ordinal);
    }

    [Fact]
    public void Block_while_connected_changes_the_next_decision()
    {
        var store = Sites();
        store.Upsert(new SiteRule(SitePattern.Parse("wiki.example.local"), AccessMode.Allowed));
        Func<SiteRuleSet> rulesOfAClient = () => store.Current;

        store.SetMode(SitePattern.Parse("wiki.example.local"), AccessMode.Blocked, RuleSource.User);

        Assert.Equal(AccessMode.Blocked, rulesOfAClient().Decide(new Uri("https://wiki.example.local/")).Mode);
    }

    [Fact]
    public void Upsert_replaces_and_keeps_creation_time_and_set_mode_keeps_details()
    {
        var store = Sites();
        var pattern = SitePattern.Parse("wiki.example.local");
        store.Upsert(new SiteRule(pattern, AccessMode.Ask, "Wiki", ContentSelector: "main"));
        var created = store.Current.Rules[0].Created;
        _time.Advance(TimeSpan.FromDays(1));

        var saved = store.SetMode(SitePattern.Parse("WIKI.example.local"), AccessMode.Blocked, RuleSource.Log);

        Assert.Single(store.Current.Rules);
        Assert.Equal(AccessMode.Blocked, saved.Mode);
        Assert.Equal(RuleSource.Log, saved.Source);
        Assert.Equal("Wiki", saved.Label);
        Assert.Equal("main", saved.ContentSelector);
        Assert.Equal(created, saved.Created);
    }

    [Fact]
    public void Invalid_search_url_is_not_saved()
    {
        var store = Sites();

        Assert.Throws<ArgumentException>(() => store.Upsert(new SiteRule(SitePattern.Parse("wiki.example.local"), AccessMode.Allowed, SearchUrl: "https://wiki.example.local/search")));
        Assert.Empty(store.Current.Rules);
    }

    [Fact]
    public void Remove_and_default_mode()
    {
        var store = Sites();
        store.Upsert(new SiteRule(SitePattern.Parse("wiki.example.local"), AccessMode.Allowed));

        Assert.True(store.Remove(SitePattern.Parse("wiki.example.local")));
        Assert.False(store.Remove(SitePattern.Parse("wiki.example.local")));
        store.SetDefaultMode(AccessMode.Blocked);
        Assert.Throws<ArgumentException>(() => store.SetDefaultMode(AccessMode.Allowed));

        var reloaded = Sites();
        Assert.Equal(AccessMode.Blocked, reloaded.Load().DefaultMode);
        Assert.Empty(reloaded.Current.Rules);
    }

    [Fact]
    public void Dismissed_sites_are_kept()
    {
        var store = Sites();
        store.Dismiss("jira.example.local");

        var reloaded = Sites();
        reloaded.Load();

        Assert.Equal(_time.GetUtcNow(), reloaded.Dismissed["JIRA.example.local"]);
    }

    [Fact]
    public void Export_and_import_round_trip()
    {
        var store = Sites();
        store.Upsert(new SiteRule(SitePattern.Parse("wiki.example.local"), AccessMode.Allowed, "Wiki"));
        store.Upsert(new SiteRule(SitePattern.Parse("*.example.local"), AccessMode.Blocked));
        var json = store.Export();

        var other = new SiteRuleStore(_dir.File("other.json"), _time);
        other.Upsert(new SiteRule(SitePattern.Parse("wiki.example.local"), AccessMode.Ask));
        var result = other.Import(json, replace: false);

        Assert.Equal(1, result.Added);
        Assert.Equal(1, result.Updated);
        Assert.Empty(result.Errors);
        Assert.Equal(AccessMode.Allowed, other.Current.Find(SitePattern.Parse("wiki.example.local"))!.Mode);
        Assert.All(other.Current.Rules, r => Assert.Equal(RuleSource.Import, r.Source));
    }

    [Fact]
    public void Import_with_replace_reports_invalid_rules()
    {
        var store = Sites();
        store.Upsert(new SiteRule(SitePattern.Parse("old.example.local"), AccessMode.Allowed));

        var result = store.Import("""{"rules":[{"pattern":"*.com","mode":"allowed"},{"pattern":"wiki.example.local","mode":"ask"},{"pattern":"wiki.example.local","mode":"blocked"},{"pattern":"jira.example.local","mode":"ask","search_url":"nope"}]}""", replace: true);

        Assert.Equal(1, result.Added);
        Assert.Equal(3, result.Errors.Count);
        Assert.Equal("wiki.example.local", Assert.Single(store.Current.Rules).Pattern.ToString());
        Assert.Throws<FormatException>(() => store.Import("not json", replace: false));
    }

    [Fact]
    public void Broken_sites_file_is_kept_as_backup()
    {
        File.WriteAllText(_dir.File("sites.json"), "{ broken");
        var store = Sites();

        var rules = store.Load();

        Assert.Empty(rules.Rules);
        Assert.NotNull(store.BrokenBackup);
        Assert.True(File.Exists(store.BrokenBackup));
    }

    [Fact]
    public void Invalid_rules_in_the_file_are_skipped()
    {
        File.WriteAllText(_dir.File("sites.json"), """{"default_mode":"blocked","rules":[{"pattern":"*","mode":"allowed"},{"pattern":"wiki.example.local","mode":"allowed","source":"dialog"}]}""");
        var store = Sites();

        var rules = store.Load();

        Assert.Equal(AccessMode.Blocked, rules.DefaultMode);
        Assert.Equal(RuleSource.Dialog, Assert.Single(rules.Rules).Source);
        Assert.Single(store.SkippedOnLoad);
    }

    [Fact]
    public void Missing_files_give_defaults()
    {
        Assert.Same(SiteRuleSet.Empty, Sites().Load());
        var settings = new SettingsStore(_dir.File("settings.json"), _time).Load();
        Assert.Equal(120, settings.ApprovalTimeoutSeconds);
        Assert.Equal(30, settings.LogRetentionDays);
        Assert.False(settings.KeepQueryStrings);
        Assert.Equal(AppSettings.DefaultSignInHosts, settings.SignInHosts);
        Assert.Equal(10, settings.Browser.IdleCloseMinutes);
        Assert.Equal(4, settings.Browser.MaxTabs);
        Assert.Equal(TimeSpan.FromSeconds(30), settings.Browser.PageTimeout);
    }

    [Fact]
    public void Settings_are_clamped_and_saved()
    {
        var store = new SettingsStore(_dir.File("settings.json"), _time);
        store.Load();
        var changed = 0;
        store.Changed += (_, _) => changed++;

        store.Update(s =>
        {
            s.ApprovalTimeoutSeconds = 5;
            s.LogRetentionDays = 999;
            s.Browser.MaxTabs = 20;
            s.Browser.PageTimeoutSeconds = 1;
            s.Browser.IdleCloseMinutes = 0;
            s.Browser.WindowsSignInFor = ["*.example.local", " ", "a,b", "*.EXAMPLE.local"];
            s.SignInHosts = ["Login.Example.Local.", "bad host", "login.example.local"];
            s.ToolPermissions.Groups[ToolGroup.Screenshots] = AccessMode.Ask;
            s.ToolPermissions.Groups[ToolGroup.System] = AccessMode.Blocked;
        });

        var loaded = new SettingsStore(_dir.File("settings.json"), _time).Load();
        Assert.Equal(1, changed);
        Assert.Equal(10, loaded.ApprovalTimeoutSeconds);
        Assert.Equal(TimeSpan.FromSeconds(10), loaded.ApprovalTimeout);
        Assert.Equal(365, loaded.LogRetentionDays);
        Assert.Equal(8, loaded.Browser.MaxTabs);
        Assert.Equal(5, loaded.Browser.PageTimeoutSeconds);
        Assert.Equal(1, loaded.Browser.IdleCloseMinutes);
        Assert.Equal(["*.example.local"], loaded.Browser.WindowsSignInFor);
        Assert.Equal(["login.example.local"], loaded.SignInHosts);
        Assert.Equal(AccessMode.Ask, loaded.ToolPermissions.GroupMode(ToolGroup.Screenshots));
        Assert.False(loaded.ToolPermissions.Groups.ContainsKey(ToolGroup.System));
    }

    [Fact]
    public void Settings_of_a_newer_version_are_kept()
    {
        File.WriteAllText(_dir.File("settings.json"), """{"schema_version":9,"future_option":{"a":1},"keep_query_strings":true}""");
        var store = new SettingsStore(_dir.File("settings.json"), _time);

        Assert.True(store.Load().KeepQueryStrings);
        store.Update(s => s.LogRetentionDays = 7);

        var text = File.ReadAllText(store.Path);
        Assert.Contains("future_option", text, StringComparison.Ordinal);
        Assert.Contains("\"schema_version\": 9", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Broken_settings_file_is_kept_as_backup()
    {
        File.WriteAllText(_dir.File("settings.json"), "[1,2");
        var store = new SettingsStore(_dir.File("settings.json"), _time);

        Assert.Equal(120, store.Load().ApprovalTimeoutSeconds);
        Assert.True(File.Exists(store.BrokenBackup));
    }

    [Fact]
    public void Tool_modes_inherit_from_groups_and_system_is_fixed()
    {
        var permissions = new ToolPermissions();
        Assert.All(ToolInfos.All.Where(t => t.Group != ToolGroup.SharePointWrite), t => Assert.Equal(AccessMode.Allowed, permissions.ModeFor(t.Name)));
        Assert.All(ToolInfos.All.Where(t => t.Group == ToolGroup.SharePointWrite), t => Assert.Equal(AccessMode.Blocked, permissions.ModeFor(t.Name)));

        permissions.Groups[ToolGroup.Screenshots] = AccessMode.Ask;
        permissions.Groups[ToolGroup.Read] = AccessMode.Blocked;
        permissions.Tools[ToolInfos.GetLinks] = AccessMode.Allowed;
        permissions.Tools[ToolInfos.Ping] = AccessMode.Blocked;

        Assert.Equal(AccessMode.Ask, permissions.ModeFor(ToolInfos.Screenshot));
        Assert.Equal(AccessMode.Blocked, permissions.ModeFor(ToolInfos.ReadPage));
        Assert.Equal(AccessMode.Allowed, permissions.ModeFor(ToolInfos.GetLinks));
        Assert.Equal(AccessMode.Allowed, permissions.ModeFor(ToolInfos.Ping));
        Assert.Equal(AccessMode.Allowed, permissions.GroupMode(ToolGroup.System));
        Assert.Equal(AccessMode.Blocked, permissions.ModeFor("unknown_tool"));
        Assert.False(permissions.IsOffered(ToolInfos.ReadPage));
        Assert.True(permissions.IsOffered(ToolInfos.Screenshot));
    }
}
