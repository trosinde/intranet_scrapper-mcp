using CommunityToolkit.Mvvm.ComponentModel;
using IntranetMcp.Core.Hosting;
using IntranetMcp.Manager.Pages;

namespace IntranetMcp.Manager.Shell;

/// <summary>Pages of the main window, in navigation order (manager-ui spec).</summary>
internal enum PageKey
{
    Overview,
    Sites,
    Log,
    Browser,
    Tools,
    Clients,
    Settings,
}

internal sealed record NavItem(PageKey Key, string Title, string Glyph);

/// <summary>A page of the main window; reloads its data whenever it is shown.</summary>
internal interface IPage
{
    void OnShown();
}

/// <summary>Navigation, footer and the pages of the main window.</summary>
internal sealed partial class MainViewModel : ObservableObject
{
    private readonly Dictionary<PageKey, object> _pages;

    public MainViewModel(OverviewViewModel overview, SitesViewModel sites, LogViewModel log, BrowserViewModel browser,
        ToolsViewModel tools, ClientsViewModel clients, SettingsViewModel settings, Hosting.ManagerEnvironment environment,
        Hosting.UpdateService updates)
    {
        Updates = updates;
        Log = log;
        Sites = sites;
        _pages = new()
        {
            [PageKey.Overview] = overview,
            [PageKey.Sites] = sites,
            [PageKey.Log] = log,
            [PageKey.Browser] = browser,
            [PageKey.Tools] = tools,
            [PageKey.Clients] = clients,
            [PageKey.Settings] = settings,
        };
        NavItems =
        [
            new(PageKey.Overview, "Overview", ""),
            new(PageKey.Sites, "Sites", ""),
            new(PageKey.Log, "Log", ""),
            new(PageKey.Browser, "Browser", ""),
            new(PageKey.Tools, "Tools", ""),
            new(PageKey.Clients, "MCP clients", ""),
            new(PageKey.Settings, "Settings", ""),
        ];
        FooterVersion = $"v{McpSession.ServerVersion}" + (environment.IsInstalled ? " · installed" : " · portable");
        Current = NavItems[0];
        Page = overview;
    }

    public IReadOnlyList<NavItem> NavItems { get; }

    public LogViewModel Log { get; }

    public SitesViewModel Sites { get; }

    public string FooterVersion { get; }

    /// <summary>Update state for the footer: "Updates: up to date", "Update available (x.y.z)" …</summary>
    public Hosting.UpdateService Updates { get; }

    /// <summary>Footer "Install update": asks first (family update standard).</summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private Task InstallUpdateAsync() => Updates.ConfirmAndApplyAsync();

    [ObservableProperty]
    public partial NavItem Current { get; set; }

    [ObservableProperty]
    public partial object Page { get; private set; }

    public void Navigate(PageKey key) => Current = NavItems.First(n => n.Key == key);

    partial void OnCurrentChanged(NavItem value)
    {
        if (value is null)
        {
            return;
        }

        Page = _pages[value.Key];
        if (Page is IPage page)
        {
            page.OnShown();
        }
    }
}
