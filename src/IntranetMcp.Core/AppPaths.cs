namespace IntranetMcp.Core;

/// <summary>Where settings, site rules, log and browser profile live (architecture spec: folders, design D10).</summary>
public sealed record AppPaths(string DataDirectory)
{
    /// <summary>%LOCALAPPDATA%\IntranetMcpData\settings.json</summary>
    public string SettingsFile => Path.Combine(DataDirectory, "settings.json");

    /// <summary>%LOCALAPPDATA%\IntranetMcpData\sites.json – the site rules.</summary>
    public string SitesFile => Path.Combine(DataDirectory, "sites.json");

    /// <summary>%LOCALAPPDATA%\IntranetMcpData\audit.db – the log of tool calls.</summary>
    public string AuditDatabase => Path.Combine(DataDirectory, "audit.db");

    /// <summary>%LOCALAPPDATA%\IntranetMcpData\logs\ – technical log.</summary>
    public string LogDirectory => Path.Combine(DataDirectory, "logs");

    /// <summary>%LOCALAPPDATA%\IntranetMcpData\browser-profile\ – the Edge profile of the manager.</summary>
    public string BrowserProfileDirectory => Path.Combine(DataDirectory, "browser-profile");

    /// <summary>Data folder below <paramref name="localAppData"/>, or <paramref name="overrideDirectory"/> if set.</summary>
    public static AppPaths FromRoot(string localAppData, string? overrideDirectory = null)
    {
        if (!string.IsNullOrWhiteSpace(overrideDirectory))
        {
            return new AppPaths(Path.GetFullPath(overrideDirectory));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(localAppData);
        return new AppPaths(Path.Combine(localAppData, ProductInfo.DataFolderName));
    }

    public static AppPaths ForCurrentUser() =>
        FromRoot(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetEnvironmentVariable(ProductInfo.DataEnvironmentVariable));
}
