using System.Text.Json;
using System.Text.Json.Serialization;
using IntranetMcp.Core.Permissions;
using IntranetMcp.Core.SharePoint;

namespace IntranetMcp.Core.Configuration;

/// <summary>settings.json (design D10). Ranges are enforced by <see cref="Normalize"/> on every load and save.</summary>
public sealed class AppSettings
{
    public const int CurrentSchemaVersion = 1;

    public static IReadOnlyList<string> DefaultSignInHosts { get; } =
        ["login.microsoftonline.com", "login.windows.net", "login.live.com"];

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Approval timeout in seconds, 10–3600 (approval-flow spec).</summary>
    public int ApprovalTimeoutSeconds { get; set; } = 120;

    /// <summary>Days the log keeps records, 1–365 (audit-log spec).</summary>
    public int LogRetentionDays { get; set; } = 30;

    /// <summary>Off: query strings and fragments are logged as "?…".</summary>
    public bool KeepQueryStrings { get; set; }

    /// <summary>Hosts that may appear as intermediate hops without a rule (site-access spec: every hop is checked).</summary>
    public List<string> SignInHosts { get; set; } = [.. DefaultSignInHosts];

    public ToolPermissions ToolPermissions { get; set; } = new();

    public BrowserSettings Browser { get; set; } = new();

    public SharePointSettings SharePoint { get; set; } = new();

    /// <summary>Settings of a newer version, kept when the file is saved again.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }

    [JsonIgnore]
    public TimeSpan ApprovalTimeout => TimeSpan.FromSeconds(ApprovalTimeoutSeconds);

    /// <summary>Clamps every number into its range and cleans the host lists.</summary>
    public void Normalize()
    {
        ApprovalTimeoutSeconds = Math.Clamp(ApprovalTimeoutSeconds, 10, 3600);
        LogRetentionDays = Math.Clamp(LogRetentionDays, 1, 365);
        SignInHosts = CleanHosts(SignInHosts);
        ToolPermissions ??= new ToolPermissions();
        ToolPermissions.Groups ??= [];
        ToolPermissions.Tools ??= new Dictionary<string, Sites.AccessMode>(StringComparer.Ordinal);
        ToolPermissions.Groups.Remove(ToolGroup.System);
        foreach (var tool in ToolInfos.All.Where(t => t.Group == ToolGroup.SharePointWrite))
        {
            if (ToolPermissions.Tools.TryGetValue(tool.Name, out var mode))
            {
                ToolPermissions.Tools[tool.Name] = ToolPermissions.ClampWrite(mode);
            }
        }

        if (ToolPermissions.Groups.TryGetValue(ToolGroup.SharePointWrite, out var write))
        {
            ToolPermissions.Groups[ToolGroup.SharePointWrite] = ToolPermissions.ClampWrite(write);
        }

        Browser ??= new BrowserSettings();
        Browser.Normalize();
        SharePoint ??= new SharePointSettings();
        SharePoint.Normalize();
    }

    internal static List<string> CleanHosts(IEnumerable<string>? hosts) =>
    [
        .. (hosts ?? []).Select(h => Sites.HostNames.Normalize(h ?? string.Empty)).OfType<string>().Distinct(StringComparer.Ordinal),
    ];
}

/// <summary>Browser settings (browser-session spec).</summary>
public sealed class BrowserSettings
{
    /// <summary>Close the browser after this many minutes without a call, 1–120.</summary>
    public int IdleCloseMinutes { get; set; } = 10;

    /// <summary>Tabs loading at once, 1–8.</summary>
    public int MaxTabs { get; set; } = 4;

    /// <summary>Page load timeout in seconds, 5–120.</summary>
    public int PageTimeoutSeconds { get; set; } = 30;

    /// <summary>"Show browser while working" for troubleshooting.</summary>
    public bool ShowBrowser { get; set; }

    /// <summary>
    /// "Windows sign-in for": host patterns passed to Edge as --auth-server-allowlist. Not empty, the list replaces the
    /// Windows intranet zone instead of adding to it (decision 0012), so it stays empty unless the user fills it.
    /// </summary>
    public List<string> WindowsSignInFor { get; set; } = [];

    /// <summary>Start URL of the sign-in window: the last site that needed sign-in.</summary>
    public string? LastSignInUrl { get; set; }

    [JsonIgnore]
    public TimeSpan PageTimeout => TimeSpan.FromSeconds(PageTimeoutSeconds);

    public void Normalize()
    {
        IdleCloseMinutes = Math.Clamp(IdleCloseMinutes, 1, 120);
        MaxTabs = Math.Clamp(MaxTabs, 1, 8);
        PageTimeoutSeconds = Math.Clamp(PageTimeoutSeconds, 5, 120);
        WindowsSignInFor = [.. (WindowsSignInFor ?? []).Select(p => p?.Trim()).OfType<string>().Where(p => p.Length > 0 && !p.Contains(',', StringComparison.Ordinal)).Distinct(StringComparer.OrdinalIgnoreCase)];
    }
}
