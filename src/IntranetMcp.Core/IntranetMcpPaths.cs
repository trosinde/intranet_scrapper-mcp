namespace IntranetMcp.Core;

/// <summary>
/// Per-user data paths of IntranetMcp. Default root is %LOCALAPPDATA%\IntranetMcpData, outside the
/// Velopack install root %LOCALAPPDATA%\IntranetMcp, so config, Edge profile (login) and downloads
/// survive uninstall and updates (same reason as AzdoMcpData). "data\" in the specs is this root.
/// </summary>
public sealed class IntranetMcpPaths
{
    public const string DataFolderName = "IntranetMcpData";

    public IntranetMcpPaths(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        Root = Path.GetFullPath(root);
    }

    /// <summary>The data root (data\ in the specs).</summary>
    public string Root { get; }

    public string Data => Root;

    public string Logs => Path.Combine(Root, "logs");

    public string Downloads => Path.Combine(Root, "downloads");

    public string EdgeProfile => Path.Combine(Root, "edge-profile");

    public string ConfigFile => Path.Combine(Root, "config.json");

    public static IntranetMcpPaths ForCurrentUser() =>
        new(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
            DataFolderName));
}
