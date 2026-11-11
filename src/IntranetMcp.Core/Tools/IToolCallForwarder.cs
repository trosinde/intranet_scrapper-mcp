using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;

namespace IntranetMcp.Core.Tools;

/// <summary>Sends a tool call to the manager and returns its result unchanged.</summary>
public interface IToolCallForwarder
{
    Task<CallToolResult> CallAsync(string toolName, JsonObject arguments, string? clientName, CancellationToken cancellationToken);
}

/// <summary>Runs one tool on the manager side (browser, PDF). Implemented in change add-browser-tools.</summary>
public interface IToolExecutor
{
    Task<CallToolResult> ExecuteAsync(string toolName, JsonObject arguments, CancellationToken cancellationToken);
}
