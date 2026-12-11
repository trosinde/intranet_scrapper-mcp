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

    /// <summary>Argument MCP clients start the bridge with.</summary>
    public const string StdioSwitch = "--stdio";

    /// <summary>Name of the autostart value under HKCU\Software\Microsoft\Windows\CurrentVersion\Run.</summary>
    public const string AutostartValueName = "IntranetMcpManager";

    /// <summary>The manager was started by the Windows autostart: stay in the tray.</summary>
    public const string AutostartSwitch = "--autostart";

    /// <summary>The manager was started by the bridge: stay in the tray.</summary>
    public const string FromBridgeSwitch = "--from-bridge";

    /// <summary>Tray "Restart": the new manager waits until the old one has ended.</summary>
    public const string RestartSwitch = "--restart";

    /// <summary>Environment variable that overrides the data folder (tests and manual server runs).</summary>
    public const string DataEnvironmentVariable = "INTRANETMCP_DATA";
}
