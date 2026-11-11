namespace IntranetMcp.Core;

/// <summary>
/// Per-user paths of IntranetMcp. Default root is %LOCALAPPDATA%\IntranetMcp
/// (on Linux the equivalent of LocalApplicationData, used only for tests).
/// </summary>
public sealed class IntranetMcpPaths
{
    public IntranetMcpPaths(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        Root = Path.GetFullPath(root);
    }

    public string Root { get; }

    public string Data => Path.Combine(Root, "data");

    public string Logs => Path.Combine(Root, "logs");

    public string Downloads => Path.Combine(Data, "downloads");

    public string EdgeProfile => Path.Combine(Data, "edge-profile");

    public string ConfigFile => Path.Combine(Data, "config.json");

    public static IntranetMcpPaths ForCurrentUser() =>
        new(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
            "IntranetMcp"));
}
