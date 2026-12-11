using System.Security.Principal;
using IntranetMcp.Core;
using IntranetMcp.Core.Bridge;
using IntranetMcp.Stdio;

// IntranetMcp.exe --stdio: relays stdio 1:1 to the manager's named pipe and starts the manager if needed
// (architecture spec). stdout belongs to the MCP protocol; messages for humans go to stderr only.
if (args.Length > 1 || args.Length == 1 && !string.Equals(args[0], ProductInfo.StdioSwitch, StringComparison.OrdinalIgnoreCase))
{
    await Console.Error.WriteLineAsync(
        $"Usage: {ProductInfo.BridgeExeName} {ProductInfo.StdioSwitch}\nStarted by MCP clients; {ProductInfo.DisplayName} sets this up on the page MCP clients.");
    return 2;
}

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stop.Cancel();
};

try
{
    var sid = WindowsIdentity.GetCurrent().User?.Value
        ?? throw new ManagerUnavailableException("The current Windows user has no SID.");
    var pipeName = UserScope.PipeName(sid, InstanceName.FromEnvironment());
    var managerPath = Path.Combine(AppContext.BaseDirectory, ProductInfo.ManagerExeName);

    var connector = new ManagerConnector(new NamedPipeConnector(pipeName), new ManagerProcessStarter(managerPath), TimeProvider.System);
    Stream manager;
    try
    {
        manager = await connector.ConnectAsync(stop.Token);
    }
    catch (ManagerUnavailableException ex)
    {
        await Console.Error.WriteLineAsync($"{ProductInfo.DisplayName}: {ex.Message}");
        await using var input = Console.OpenStandardInput();
        await using var output = Console.OpenStandardOutput();
        await UnavailableResponder.RunAsync(input, output, stop.Token);
        return 2;
    }

    await using (manager)
    {
        await using var stdin = Console.OpenStandardInput();
        await using var stdout = Console.OpenStandardOutput();
        await StreamRelay.RunAsync(stdin, stdout, manager, stop.Token);
    }

    return 0;
}
catch (ManagerUnavailableException ex)
{
    await Console.Error.WriteLineAsync($"{ProductInfo.DisplayName}: {ex.Message}");
    return 2;
}
catch (ArgumentException ex)
{
    await Console.Error.WriteLineAsync($"{ProductInfo.DisplayName}: {ex.Message}");
    return 2;
}
catch (OperationCanceledException)
{
    return 0;
}
catch (IOException)
{
    // Client or manager went away mid-stream; nothing left to relay.
    return 0;
}
