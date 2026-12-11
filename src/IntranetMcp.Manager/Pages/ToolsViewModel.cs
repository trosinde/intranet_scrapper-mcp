using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IntranetMcp.Core.Access;
using IntranetMcp.Core.Configuration;
using IntranetMcp.Core.Permissions;
using IntranetMcp.Core.Sites;
using IntranetMcp.Manager.Platform;
using IntranetMcp.Manager.Shell;

namespace IntranetMcp.Manager.Pages;

/// <summary>A tool group or a single tool with its mode; changing the mode saves at once.</summary>
internal sealed class ToolRow(string name, string description, bool isGroup, bool fixedMode, Func<AccessMode> get, Action<AccessMode> set)
{
    public string Name => name;

    public string Description => description;

    public bool IsGroup => isGroup;

    /// <summary>System tools (ping, list sites) are always Allowed.</summary>
    public bool CanChange => !fixedMode;

    public AccessMode Mode
    {
        get => get();
        set
        {
            if (value != get())
            {
                set(value);
            }
        }
    }
}

/// <summary>Tools page (tool-permissions and manager-ui specs): groups, tools, approval timeout, session exceptions.</summary>
internal sealed partial class ToolsViewModel : ObservableObject, IPage
{
    private readonly SettingsStore _settings;
    private readonly SessionAllowances _session;
    private readonly UiDispatcher _ui;

    public ToolsViewModel(SettingsStore settings, SessionAllowances session, UiDispatcher ui)
    {
        _settings = settings;
        _session = session;
        _ui = ui;
        session.Changed += (_, _) => _ui.Post(LoadSession);
        settings.Changed += (_, _) => _ui.Post(Load);
        Load();
    }

    public ObservableCollection<ToolRow> Rows { get; } = [];

    public ObservableCollection<SitePattern> SessionExceptions { get; } = [];

    [ObservableProperty]
    public partial int ApprovalTimeoutSeconds { get; set; }

    [ObservableProperty]
    public partial string Message { get; set; } = string.Empty;

    public void OnShown()
    {
        Load();
        LoadSession();
    }

    [RelayCommand]
    private void SaveTimeout()
    {
        _settings.Update(s => s.ApprovalTimeoutSeconds = ApprovalTimeoutSeconds);
        ApprovalTimeoutSeconds = _settings.Current.ApprovalTimeoutSeconds;
        Message = $"Approvals wait {ApprovalTimeoutSeconds} s, then deny.";
    }

    [RelayCommand]
    private void Revoke(SitePattern? pattern)
    {
        if (pattern is not null)
        {
            _session.Remove(pattern);
        }
    }

    private void Load()
    {
        ApprovalTimeoutSeconds = _settings.Current.ApprovalTimeoutSeconds;
        Rows.Clear();
        foreach (var group in Enum.GetValues<ToolGroup>())
        {
            var g = group;
            Rows.Add(new ToolRow(g.ToString(), GroupText(g), true, g == ToolGroup.System,
                () => _settings.Current.ToolPermissions.GroupMode(g),
                mode => _settings.Update(s => s.ToolPermissions.Groups[g] = mode)));
            foreach (var tool in ToolInfos.All.Where(t => t.Group == g))
            {
                var name = tool.Name;
                Rows.Add(new ToolRow(name, string.Empty, false, g == ToolGroup.System,
                    () => _settings.Current.ToolPermissions.ModeFor(name),
                    mode => _settings.Update(s => s.ToolPermissions.Tools[name] = mode)));
            }
        }
    }

    private void LoadSession()
    {
        SessionExceptions.Clear();
        foreach (var p in _session.Patterns)
        {
            SessionExceptions.Add(p);
        }
    }

    private static string GroupText(ToolGroup group) => group switch
    {
        ToolGroup.Read => "Read pages and their links",
        ToolGroup.Documents => "Read PDF, Word, Excel and PowerPoint files",
        ToolGroup.Search => "Search sites with a search URL",
        ToolGroup.Screenshots => "Screenshots of pages",
        _ => "Status and the list of allowed sites; always allowed",
    };
}
