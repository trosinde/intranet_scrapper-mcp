using IntranetMcp.Core.Mcp;
using IntranetMcp.Server;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

// stdout is the MCP channel. Anything a library writes to Console.Out goes to stderr instead;
// the SDK's stdio transport writes to the raw stdout stream, not to Console.Out.
TextWriter stderr = Console.Error;
Console.SetOut(stderr);

if (!args.Contains("--stdio", StringComparer.Ordinal))
{
    await stderr.WriteLineAsync("Usage: intranet-mcp --stdio").ConfigureAwait(false);
    return 2;
}

LogLevel level = Environment.GetEnvironmentVariable("INTRANETMCP_LOG_LEVEL") is { } l && Enum.TryParse(l, ignoreCase: true, out LogLevel parsed)
    ? parsed
    : LogLevel.Warning;
using ILoggerFactory loggerFactory = new StderrLoggerFactory(level);

AdapterOptions options = AdapterOptions.FromEnvironment();
await using var manager = new ManagerConnection(options, new ManagerLauncher(new Logger<ManagerLauncher>(loggerFactory)), new Logger<ManagerConnection>(loggerFactory));

string version = typeof(ManagerConnection).Assembly.GetName().Version?.ToString(3) ?? "2.0.0";
McpServerOptions serverOptions = IntranetMcpServer.CreateOptions(manager, version);

// Runs until the client closes stdin; every client starts its own adapter process.
await using var transport = new StdioServerTransport(IntranetMcpServer.ServerName, loggerFactory);
await using McpServer server = McpServer.Create(transport, serverOptions, loggerFactory);
await server.RunAsync().ConfigureAwait(false);
return 0;
