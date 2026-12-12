using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IntranetMcp.Core.Audit;
using IntranetMcp.Core.Hosting;
using IntranetMcp.Core.Sites;
using IntranetMcp.Manager.Platform;
using IntranetMcp.Manager.Shell;
using Microsoft.Win32;

namespace IntranetMcp.Manager.Pages;

/// <summary>One row of the rule table; changing <see cref="Mode"/> saves at once (manager-ui spec).</summary>
internal sealed partial class RuleRow(SiteRule rule, int calls, DateTimeOffset? last, SiteRuleStore store, DateTimeOffset now) : ObservableObject
{
    public SiteRule Rule { get; } = rule;

    /// <summary>Where "Sign in…" opens; null = nothing to open (wildcard or Blocked).</summary>
    public Uri? SignInUrl { get; } = SignInStart.For(rule);

    public string Pattern => Rule.Pattern.ToString();

    public string Label => Rule.Label ?? string.Empty;

    public string Search => Rule.SearchUrl is null ? string.Empty : "yes";

    public int Calls => calls;

    public string LastCall => last is { } l ? PageSupport.Ago(l, now) : "–";

    public string Source => Rule.Source switch
    {
        RuleSource.User => "manual",
        RuleSource.NewSites => "new sites",
        var s => s.ToString().ToLowerInvariant(),
    };

    public AccessMode Mode
    {
        get => Rule.Mode;
        set
        {
            if (value != Rule.Mode)
            {
                store.Upsert(Rule with { Mode = value });
            }
        }
    }
}

/// <summary>A site under "New sites" with one-click decisions.</summary>
internal sealed record NewSiteRow(string Site, int Calls, string LastCall);

/// <summary>Sites page (manager-ui spec): default, add rule, test a URL, new sites, rule table, import and export.</summary>
internal sealed partial class SitesViewModel : ObservableObject, IPage
{
    private readonly SiteRuleStore _store;
    private readonly SqliteAuditLog _audit;
    private readonly TimeProvider _time;
    private readonly UiDispatcher _ui;
    private readonly SignInFlow _signIn;

    public SitesViewModel(SiteRuleStore store, SqliteAuditLog audit, TimeProvider time, UiDispatcher ui, SignInFlow signIn)
    {
        _signIn = signIn;
        _store = store;
        _audit = audit;
        _time = time;
        _ui = ui;
        store.Changed += (_, _) => _ = LoadAsync();
    }

    public IReadOnlyList<AccessMode> Modes { get; } = [AccessMode.Allowed, AccessMode.Ask, AccessMode.Blocked];

    public ObservableCollection<RuleRow> Rules { get; } = [];

    public ObservableCollection<NewSiteRow> NewSites { get; } = [];

    public AccessMode DefaultMode
    {
        get => _store.Current.DefaultMode;
        set => _store.SetDefaultMode(value);
    }

    [ObservableProperty]
    public partial string NewPattern { get; set; } = string.Empty;

    [ObservableProperty]
    public partial AccessMode NewMode { get; set; } = AccessMode.Allowed;

    [ObservableProperty]
    public partial string NewLabel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string NewSearchUrl { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string NewSelector { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Message { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string TestUrl { get; set; } = string.Empty;

    [ObservableProperty]
    public partial Pill? TestResult { get; set; }

    [ObservableProperty]
    public partial RuleRow? Selected { get; set; }

    public void OnShown() => _ = LoadAsync();

    [RelayCommand]
    private void AddRule()
    {
        if (!SitePattern.TryParse(NewPattern, out var pattern, out var error))
        {
            Message = error;
            return;
        }

        var search = string.IsNullOrWhiteSpace(NewSearchUrl) ? null : NewSearchUrl.Trim();
        if (SiteRule.ValidateSearchUrl(search) is { } searchError)
        {
            Message = searchError;
            return;
        }

        var existing = _store.Current.Find(pattern);
        _store.Upsert(new SiteRule(pattern, NewMode, Empty(NewLabel), search, Empty(NewSelector), existing?.Source ?? RuleSource.User, existing?.Created));
        Message = existing is null ? $"Rule {pattern} added." : $"Rule {pattern} updated.";
        NewPattern = NewLabel = NewSearchUrl = NewSelector = string.Empty;
    }

    [RelayCommand]
    private void Edit(RuleRow? row)
    {
        if (row is null)
        {
            return;
        }

        NewPattern = row.Pattern;
        NewMode = row.Rule.Mode;
        NewLabel = row.Label;
        NewSearchUrl = row.Rule.SearchUrl ?? string.Empty;
        NewSelector = row.Rule.ContentSelector ?? string.Empty;
        Message = "Change the fields and click Save rule.";
    }

    [RelayCommand]
    private void Delete(RuleRow? row)
    {
        if (row is not null && PageSupport.Confirm($"Delete the rule {row.Pattern}?"))
        {
            _store.Remove(row.Rule.Pattern);
        }
    }

    private static bool CanSignIn(RuleRow? row) => row?.SignInUrl is not null;

    [RelayCommand(CanExecute = nameof(CanSignIn))]
    private Task SignInAsync(RuleRow? row) => row?.SignInUrl is { } url ? _signIn.StartAsync(url) : Task.CompletedTask;

    [RelayCommand]
    private void Test()
    {
        var text = TestUrl.Trim();
        if (!text.Contains("://", StringComparison.Ordinal))
        {
            text = "https://" + text;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var url))
        {
            TestResult = new Pill("Not a URL", Tone.Neutral);
            return;
        }

        var decision = _store.Current.Decide(url);
        TestResult = new Pill(decision.Summary, ToneBrushes.Of(decision.Mode));
    }

    [RelayCommand]
    private void AllowSite(NewSiteRow? row) => Decide(row, AccessMode.Allowed);

    [RelayCommand]
    private void AskSite(NewSiteRow? row) => Decide(row, AccessMode.Ask);

    [RelayCommand]
    private void BlockSite(NewSiteRow? row) => Decide(row, AccessMode.Blocked);

    [RelayCommand]
    private void DismissSite(NewSiteRow? row)
    {
        if (row is not null)
        {
            _store.Dismiss(row.Site);
        }
    }

    [RelayCommand]
    private void Export()
    {
        var dialog = new SaveFileDialog { FileName = "intranet-mcp-sites.json", Filter = "JSON|*.json" };
        if (dialog.ShowDialog() == true)
        {
            File.WriteAllText(dialog.FileName, _store.Export());
            Message = $"Exported to {dialog.FileName}.";
        }
    }

    [RelayCommand]
    private void Import()
    {
        var dialog = new OpenFileDialog { Filter = "JSON|*.json" };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var replace = PageSupport.Confirm("Replace all rules with the file? Choose No to merge the file into the existing rules.");
        try
        {
            var result = _store.Import(File.ReadAllText(dialog.FileName), replace);
            Message = $"{result.Added} added, {result.Updated} updated" + (result.Errors.Count > 0 ? $", {result.Errors.Count} skipped: {string.Join("; ", result.Errors)}" : ".");
        }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or InvalidDataException)
        {
            Message = $"Import failed: {ex.Message}";
        }
    }

    private void Decide(NewSiteRow? row, AccessMode mode)
    {
        if (row is not null)
        {
            _store.SetMode(SitePattern.Parse(row.Site), mode, RuleSource.NewSites);
        }
    }

    private static string? Empty(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private async Task LoadAsync()
    {
        var now = _time.GetUtcNow();
        var rules = _store.Current;
        var month = await _audit.QueryAsync(new AuditFilter(From: now.AddDays(-30), Limit: 100000), CancellationToken.None).ConfigureAwait(false);
        var byRule = month.Where(r => r.Rule is not null).GroupBy(r => r.Rule!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => (Calls: g.Count(), Last: g.Max(r => r.Time)), StringComparer.OrdinalIgnoreCase);
        var fresh = await _audit.NewSitesAsync(rules, _store.Dismissed, CancellationToken.None).ConfigureAwait(false);
        _ui.Post(() =>
        {
            OnPropertyChanged(nameof(DefaultMode));
            Rules.Clear();
            foreach (var rule in rules.Rules)
            {
                var use = byRule.GetValueOrDefault(rule.Pattern.ToString());
                Rules.Add(new RuleRow(rule, use.Calls, use.Calls > 0 ? use.Last : null, _store, now));
            }

            NewSites.Clear();
            foreach (var site in fresh)
            {
                NewSites.Add(new NewSiteRow(site.Site, site.Calls, PageSupport.Ago(site.LastCall, now)));
            }
        });
    }
}
