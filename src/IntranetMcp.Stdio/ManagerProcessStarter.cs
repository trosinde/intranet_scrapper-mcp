using System.Diagnostics;
using IntranetMcp.Core;
using IntranetMcp.Core.Bridge;

namespace IntranetMcp.Stdio;

/// <summary>
/// Starts IntranetMcpManager.exe from the bridge's own folder. Shell execute is used on purpose:
/// the manager must not inherit the bridge's stdio handles, otherwise the MCP client would never
/// see the end of the stream when it closes.
/// </summary>
internal sealed class ManagerProcessStarter(string managerPath) : IManagerStarter
{
    public void Start()
    {
        if (!File.Exists(managerPath))
        {
            throw new FileNotFoundException($"{ProductInfo.ManagerExeName} not found next to {ProductInfo.BridgeExeName}.", managerPath);
        }

        var start = new ProcessStartInfo(managerPath, ProductInfo.FromBridgeSwitch)
        {
            UseShellExecute = true,
            WorkingDirectory = Path.GetDirectoryName(managerPath),
        };
        using var process = Process.Start(start);
    }
}
