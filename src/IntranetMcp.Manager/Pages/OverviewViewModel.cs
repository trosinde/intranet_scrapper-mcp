using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IntranetMcp.Core.Access;
using IntranetMcp.Core.Audit;
using IntranetMcp.Core.Clients;
using IntranetMcp.Core.Hosting;
using IntranetMcp.Core.Sites;
using IntranetMcp.Manager.Platform;
using IntranetMcp.Manager.Shell;

namespace IntranetMcp.Manager.Pages;

internal sealed record SiteUse(string Site, int Calls, AccessMode Mode)
{
    public Tone Tone => ToneBrushes.Of(Mode);

    public string Text => Mode.ToString();
}

internal sealed record Activity(string Time, string Client, string Tool, string Target, string Result, Tone Tone)
{
    public string Text => Result;
}

/// <summary>Overview (manager-ui spec): status, figures, most used sites, recent activity, pause.</summary>
internal sealed partial class OverviewViewModel : ObservableObject, IPage
{
    private readonly SqliteAuditLog _audit;
    private readonly SiteRuleStore _rules;
    private readonly AccessController _access;
    private readonly TimeProvider _time;
    private readonly ClientSetupService _clients;
    private readonly UiDispatcher _ui;
    private readonly Lazy<IWindowService> _windows;

    public OverviewViewModel(StatusService status, SqliteAuditLog audit, SiteRuleStore rules, AccessController access,
        ClientSetupService clients, TimeProvider time, UiDispatcher ui, Lazy<IWindowService> windows)
    {
        Status = status;
        _audit = audit;
        _rules = rules;
        _access = access;
        _clients = clients;
        _time = time;
        _ui = ui;
        _windows = windows;
        status.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(PauseText));
            OnPropertyChanged(nameof(NewSitesText));
            OnPropertyChanged(nameof(Clients));
        };
        audit.Changed += (_, _) => _ = LoadAsync();
    }

    public StatusService Status { get; }

    public ObservableCollection<SiteUse> TopSites { get; } = [];

    public ObservableCollection<Activity> Recent { get; } = [];

    /// <summary>What the client files say; read when the page is shown.</summary>
    private IReadOnlyList<ClientState> _clientStates = [];

    /// <summary>All supported clients with "active", "set up" or "not set up".</summary>
    public IReadOnlyList<ClientRow> Clients => ClientRow.List(_clientStates, Status.Facts.Clients);

    [ObservableProperty]
    public partial int CallsToday { get; set; }

    [ObservableProperty]
    public partial int BlockedToday { get; set; }

    public string PauseText => _access.Paused ? "Resume access" : "Pause access";

    /// <summary>"3 new sites – decide", empty without new sites.</summary>
    public string NewSitesText => Status.NewSites switch
    {
        0 => string.Empty,
        1 => "1 new site – decide",
        var n => $"{n} new sites – decide",
    };

    public void OnShown()
    {
        _clientStates = _clients.DetectAll();
        OnPropertyChanged(nameof(Clients));
        _ = LoadAsync();
    }

    [RelayCommand]
    private void TogglePause()
    {
        if (_access.Paused)
        {
            _access.Resume();
        }
        else
        {
            _access.Pause();
        }
    }

    [RelayCommand]
    private void DecideNewSites() => _windows.Value.Show(PageKey.Sites);

    [RelayCommand]
    private void ConnectClients() => _windows.Value.Show(PageKey.Clients);

    [RelayCommand]
    private void OpenLog() => _windows.Value.Show(PageKey.Log);

    private async Task LoadAsync()
    {
        var now = _time.GetLocalNow();
        var midnight = new DateTimeOffset(now.Date, now.Offset);
        var today = await _audit.QueryAsync(new AuditFilter(From: midnight), CancellationToken.None).ConfigureAwait(false);
        var month = await _audit.QueryAsync(new AuditFilter(From: now.AddDays(-30), Limit: 10000), CancellationToken.None).ConfigureAwait(false);
        var rules = _rules.Current;
        var top = month.Where(r => r.Site.Length > 0).GroupBy(r => r.Site, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count()).Take(5)
            .Select(g => new SiteUse(g.Key, g.Count(), g.First().ModeNow(rules) ?? rules.DefaultMode)).ToList();
        var recent = today.Take(8).Select(r => new Activity(
            TimeZoneInfo.ConvertTime(r.Time, _time.LocalTimeZone).ToString("HH:mm", System.Globalization.CultureInfo.CurrentCulture), r.Client, r.Tool,
            r.Site + r.Path, AuditRecord.ResultText(r.Result), ResultTone(r.Result))).ToList();
        _ui.Post(() =>
        {
            CallsToday = today.Count;
            BlockedToday = today.Count(r => r.Result is CallResult.Blocked or CallResult.Denied or CallResult.Timeout);
            TopSites.Clear();
            foreach (var s in top)
            {
                TopSites.Add(s);
            }

            Recent.Clear();
            foreach (var a in recent)
            {
                Recent.Add(a);
            }
        });
    }

    internal static Tone ResultTone(CallResult result) => result switch
    {
        CallResult.Ok or CallResult.Approved => Tone.Ok,
        CallResult.Paused or CallResult.Timeout => Tone.Attention,
        CallResult.Error => Tone.Neutral,
        _ => Tone.Error,
    };
}
