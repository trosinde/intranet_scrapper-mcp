using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;

namespace IntranetMcp.Core.Ipc;

/// <summary>Who is calling: values from the adapter's hello.</summary>
public sealed record IpcClientInfo(string? ClientName, int? Pid);

/// <summary>Manager-side handler for tool calls arriving over the pipe.</summary>
public interface IIpcToolHandler
{
    Task<CallToolResult> HandleAsync(IpcClientInfo client, string tool, JsonObject arguments, CancellationToken cancellationToken);
}
