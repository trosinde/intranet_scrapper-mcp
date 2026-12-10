using IntranetMcp.Core;

// IntranetMcp.exe: will relay stdio 1:1 to the manager's named pipe (milestone M4).
// stdout belongs to the MCP protocol; messages for humans go to stderr only.
await Console.Error.WriteLineAsync(
    $"{ProductInfo.BridgeExeName}: foundation build – the bridge to {ProductInfo.DisplayName} arrives with milestone M4.");
return 1;
