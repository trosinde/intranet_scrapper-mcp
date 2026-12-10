namespace IntranetMcp.Core;

/// <summary>Fixed names shared by the manager, the bridge and the tests.</summary>
public static class ProductInfo
{
    public const string DisplayName = "Intranet MCP Manager";

    /// <summary>
    /// Folder name of settings, site rules, log and browser profile under %LOCALAPPDATA%. Kept apart from
    /// <see cref="InstallFolderName"/> because Velopack deletes the install folder on uninstall (design D10).
    /// </summary>
    public const string DataFolderName = "IntranetMcpData";

    /// <summary>Velopack package id; the installer puts the program into %LOCALAPPDATA%\IntranetMcp.</summary>
    public const string InstallFolderName = "IntranetMcp";

    public const string ManagerExeName = "IntranetMcpManager.exe";

    public const string BridgeExeName = "IntranetMcp.exe";

    /// <summary>Server name announced to MCP clients and used when registering in a client.</summary>
    public const string McpServerName = "intranet";

    /// <summary>Environment variable that overrides the data folder (tests and manual server runs).</summary>
    public const string DataEnvironmentVariable = "INTRANETMCP_DATA";
}
