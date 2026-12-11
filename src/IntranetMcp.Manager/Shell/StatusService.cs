using CommunityToolkit.Mvvm.ComponentModel;
using IntranetMcp.Browser;
using IntranetMcp.Core.Access;
using IntranetMcp.Core.Audit;
using IntranetMcp.Core.Configuration;
using IntranetMcp.Core.Hosting;
using IntranetMcp.Core.Sites;
using IntranetMcp.Core.Tools;
using IntranetMcp.Manager.Platform;

namespace IntranetMcp.Manager.Shell;

/// <summary>
/// Collects the facts the tray and the Overview show and raises <see cref="ObservableObject.PropertyChanged"/> on the
/// UI thread whenever one of them changes.
/// </summary>
internal sealed partial class StatusService : ObservableObject
{
    private readonly PlaywrightBrowser _browser;
    private readonly AccessController _access;
    private readonly ApprovalBroker _broker;
    private readonly McpSession _session;
    private readonly SqliteAuditLog _audit;
    private readonly SiteRuleStore _rules;
    private readonly SettingsStore _settings;
    private readonly UiDispatcher _ui;
    private int _refreshingNewSites;

    public StatusService(PlaywrightBrowser browser, AccessController access, ApprovalBroker broker, McpSession session,
        SqliteAuditLog audit, SiteRuleStore rules, SettingsStore settings, ToolEnvironment tools, UiDispatcher ui)
    {
        _browser = browser;
        _access = access;
        _broker = broker;
        _session = session;
        _audit = audit;
        _rules = rules;
        _settings = settings;
        _ui = ui;
        browser.StatusChanged += (_, s) =>
        {
            if (s.State == Core.Browsing.BrowserState.SigningIn)
            {
                SignInNeeded = false;
            }

            Refresh();
        };
        access.PausedChanged += (_, _) => Refresh();
        broker.Changed += (_, _) => Refresh();
        session.ClientsChanged += (_, _) => Refresh();
        settings.Changed += (_, _) => Refresh();
        tools.SignInNeeded += (_, _) =>
        {
            SignInNeeded = true;
            Refresh();
        };
        audit.Changed += (_, _) => RefreshNewSites();
        rules.Changed += (_, _) => RefreshNewSites();
        RefreshNewSites();
    }

    /// <summary>A call landed on a sign-in page; cleared when the sign-in window opens.</summary>
    public bool SignInNeeded { get; private set; }

    public int NewSites { get; private set; }

    public StatusFacts Facts => new(_browser.Status, _access.Paused, _broker.Pending.Count, SignInNeeded, NewSites,
        _session.ActiveClients, _browser.OpenTabs, _settings.Current.Browser.ShowBrowser);

    public Tone Tone => ManagerStatus.Overall(Facts);

    public string ToolTip => ManagerStatus.ToolTip(Facts);

    public IReadOnlyList<StatusLine> Lines => ManagerStatus.Lines(Facts);

    public bool Paused => _access.Paused;

    public string BrowserText => ManagerStatus.BrowserText(Facts);

    public void Refresh() => _ui.Post(() => OnPropertyChanged(string.Empty));

    public void RefreshNewSites()
    {
        if (Interlocked.Exchange(ref _refreshingNewSites, 1) == 1)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                var sites = await _audit.NewSitesAsync(_rules.Current, _rules.Dismissed, CancellationToken.None).ConfigureAwait(false);
                NewSites = sites.Count;
            }
            catch (Microsoft.Data.Sqlite.SqliteException)
            {
                // Shown again with the next change.
            }
            finally
            {
                Volatile.Write(ref _refreshingNewSites, 0);
                Refresh();
            }
        });
    }
}
