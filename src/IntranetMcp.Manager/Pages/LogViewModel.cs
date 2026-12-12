using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IntranetMcp.Core.Audit;
using IntranetMcp.Core.Access;
using IntranetMcp.Core.Sites;
using IntranetMcp.Manager.Platform;
using IntranetMcp.Manager.Shell;
using Microsoft.Win32;

namespace IntranetMcp.Manager.Pages;

/// <summary>One log row with "Decided by" and "Now".</summary>
internal sealed record LogRow(AuditRecord Record, string Time, string Target, Pill Result, string Rule, Pill? Now)
{
    public string Client => Record.Client;

    public string Tool => Record.Tool;
}

/// <summary>Log page (manager-ui and audit-log specs): filters, live update, Set rule, CSV export.</summary>
internal sealed partial class LogViewModel : ObservableObject, IPage
{
    private readonly SqliteAuditLog _audit;
    private readonly SiteRuleStore _rules;
    private readonly TimeProvider _time;
    private readonly UiDispatcher _ui;
    private readonly SignInFlow _signIn;
    private bool _shown;

    public LogViewModel(SqliteAuditLog audit, SiteRuleStore rules, TimeProvider time, UiDispatcher ui, SignInFlow signIn)
    {
        _signIn = signIn;
        _audit = audit;
        _rules = rules;
        _time = time;
        _ui = ui;
        audit.Changed += (_, _) =>
        {
            if (_shown)
            {
                _ = LoadAsync();
            }
        };
        rules.Changed += (_, _) => _ = LoadAsync();
    }

    public IReadOnlyList<string> Periods { get; } = ["Today", "7 days", "30 days", "All"];

    public IReadOnlyList<string> Results { get; } = ["All results", .. Enum.GetNames<CallResult>().Select(n => n.ToLowerInvariant())];

    public ObservableCollection<string> Clients { get; } = ["All clients"];

    public ObservableCollection<LogRow> Rows { get; } = [];

    public IReadOnlyList<AccessMode> Modes { get; } = [AccessMode.Allowed, AccessMode.Ask, AccessMode.Blocked];

    [ObservableProperty]
    public partial string Period { get; set; } = "7 days";

    [ObservableProperty]
    public partial string Client { get; set; } = "All clients";

    [ObservableProperty]
    public partial string Result { get; set; } = "All results";

    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool WithoutRule { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Scopes))]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial LogRow? Selected { get; set; }

    [ObservableProperty]
    public partial RuleScope? Scope { get; set; }

    [ObservableProperty]
    public partial AccessMode RuleMode { get; set; } = AccessMode.Allowed;

    [ObservableProperty]
    public partial string Message { get; set; } = string.Empty;

    /// <summary>"Set rule" scopes of the selected row: page, parent paths, site, domain.</summary>
    public IReadOnlyList<RuleScope> Scopes => Selected?.Record.Url is { } url ? RuleScopes.For(url) : [];

    public void OnShown()
    {
        _shown = true;
        _ = LoadAsync();
    }

    partial void OnPeriodChanged(string value) => _ = LoadAsync();

    partial void OnClientChanged(string value) => _ = LoadAsync();

    partial void OnResultChanged(string value) => _ = LoadAsync();

    partial void OnSearchChanged(string value) => _ = LoadAsync();

    partial void OnWithoutRuleChanged(bool value) => _ = LoadAsync();

    partial void OnSelectedChanged(LogRow? value) => Scope = Scopes.FirstOrDefault(s => s.Kind == ScopeKind.Site) ?? Scopes.FirstOrDefault();

    [RelayCommand]
    private void SetRule(System.Collections.IList? selection)
    {
        var rows = selection?.OfType<LogRow>().ToList() ?? [];
        if (rows.Count <= 1 && Scope is { } scope)
        {
            _rules.SetMode(scope.Pattern, RuleMode, RuleSource.Log);
            Message = $"Rule {scope.Pattern}: {RuleMode}.";
            return;
        }

        // Several rows: one rule per site of the selection.
        var sites = rows.Where(r => r.Record.Site.Length > 0).Select(r => r.Record.Site).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var site in sites)
        {
            if (SitePattern.TryParse(site, out var pattern, out _))
            {
                _rules.SetMode(pattern, RuleMode, RuleSource.Log);
            }
        }

        Message = $"{sites.Count} site rules: {RuleMode}.";
    }

    private bool CanSignIn() => Selected is { } row && SignInStart.For(row.Record) is not null;

    /// <summary>"Sign in…" at the address of the selected row.</summary>
    [RelayCommand(CanExecute = nameof(CanSignIn))]
    private Task SignInAsync() =>
        Selected is { } row && SignInStart.For(row.Record) is { } url ? _signIn.StartAsync(url) : Task.CompletedTask;

    [RelayCommand]
    private async Task ExportAsync()
    {
        var dialog = new SaveFileDialog { FileName = $"intranet-mcp-log-{_time.GetLocalNow():yyyyMMdd}.csv", Filter = "CSV|*.csv" };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var records = await _audit.QueryAsync(Filter() with { Limit = 1_000_000 }, CancellationToken.None).ConfigureAwait(true);
        await File.WriteAllTextAsync(dialog.FileName, SqliteAuditLog.ToCsv(records, _rules.Current, TimeZoneInfo.Local)).ConfigureAwait(true);
        Message = $"{records.Count} rows exported.";
    }

    [RelayCommand]
    private async Task ClearAsync()
    {
        if (PageSupport.Confirm("Delete the whole log? This cannot be undone."))
        {
            await _audit.ClearAsync(CancellationToken.None).ConfigureAwait(true);
            await LoadAsync().ConfigureAwait(true);
        }
    }

    private AuditFilter Filter()
    {
        var now = _time.GetLocalNow();
        DateTimeOffset? from = Period switch
        {
            "Today" => new DateTimeOffset(now.Date, now.Offset),
            "7 days" => now.AddDays(-7),
            "30 days" => now.AddDays(-30),
            _ => null,
        };
        CallResult? result = Enum.TryParse<CallResult>(Result, ignoreCase: true, out var r) ? r : null;
        return new AuditFilter(From: from, Client: Client == "All clients" ? null : Client, Result: result,
            WithoutRule: WithoutRule, Search: string.IsNullOrWhiteSpace(Search) ? null : Search.Trim());
    }

    private async Task LoadAsync()
    {
        var records = await _audit.QueryAsync(Filter(), CancellationToken.None).ConfigureAwait(false);
        var clients = await _audit.ClientsAsync(CancellationToken.None).ConfigureAwait(false);
        var rules = _rules.Current;
        var rows = records.Select(r => new LogRow(
            r,
            TimeZoneInfo.ConvertTime(r.Time, _time.LocalTimeZone).ToString("g", CultureInfo.CurrentCulture),
            r.Site + r.Path,
            new Pill(AuditRecord.ResultText(r.Result), OverviewViewModel.ResultTone(r.Result)),
            r.Rule ?? "–",
            r.ModeNow(rules) is { } now ? new Pill(now.ToString(), ToneBrushes.Of(now)) : null)).ToList();
        _ui.Post(() =>
        {
            foreach (var c in clients.Where(c => !Clients.Contains(c)))
            {
                Clients.Add(c);
            }

            Rows.Clear();
            foreach (var row in rows)
            {
                Rows.Add(row);
            }
        });
    }
}
