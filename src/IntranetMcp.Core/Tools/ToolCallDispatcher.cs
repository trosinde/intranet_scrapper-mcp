using System.Diagnostics;
using System.Text.Json.Nodes;
using IntranetMcp.Core.Ipc;
using IntranetMcp.Core.Security;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

namespace IntranetMcp.Core.Tools;

/// <summary>
/// Manager-side entry point for forwarded calls. Checks the host allowlist before any tool
/// touches the browser; blocked calls are logged with outcome "blocked".
/// </summary>
public sealed partial class ToolCallDispatcher(
    Func<HostAllowlist> allowlist,
    IToolExecutor executor,
    ILogger<ToolCallDispatcher> logger) : IIpcToolHandler
{
    public async Task<CallToolResult> HandleAsync(IpcClientInfo client, string tool, JsonObject arguments, CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        ToolDefinition? definition = ToolCatalog.Find(tool);
        if (definition is null)
        {
            LogCall(logger, client.ClientName, tool, null, "rejected", sw.ElapsedMilliseconds);
            return ToolResults.Error($"Unknown tool: {tool}");
        }

        string? host = null;
        if (definition.HasUrl)
        {
            string? url = arguments["url"] is JsonValue v && v.TryGetValue(out string? s) ? s : null;
            HostCheckResult check = allowlist().Check(url);
            host = check.Host;
            if (!check.IsAllowed)
            {
                LogCall(logger, client.ClientName, tool, host, "blocked", sw.ElapsedMilliseconds);
                return ToolResults.Error(check.Message ?? "Host not allowed");
            }
        }

        CallToolResult result = await executor.ExecuteAsync(tool, arguments, cancellationToken).ConfigureAwait(false);
        LogCall(logger, client.ClientName, tool, host, result.IsError == true ? "error" : "ok", sw.ElapsedMilliseconds);
        return result;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Tool call {Tool} host={Host} client={Client} outcome={Outcome} durationMs={DurationMs}")]
    private static partial void LogCall(ILogger logger, string? client, string tool, string? host, string outcome, long durationMs);
}
