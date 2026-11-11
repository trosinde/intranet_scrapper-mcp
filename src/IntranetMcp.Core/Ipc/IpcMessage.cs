using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace IntranetMcp.Core.Ipc;

/// <summary>
/// One line on the pipe (JSON lines, same scheme as AzdoMcp v2). The adapter opens the
/// connection lazily and sends <c>hello</c> first; afterwards several <c>tool_call</c>s may be in
/// flight at once and are matched to <c>tool_result</c>/<c>error</c> by <see cref="Id"/>.
/// </summary>
public sealed record IpcMessage
{
    public required string Type { get; init; }

    public string? Id { get; init; }

    /// <summary>hello: IPC protocol version of the adapter.</summary>
    public int? ProtocolVersion { get; init; }

    /// <summary>hello: MCP clientInfo.name of the session (for the call log).</summary>
    public string? ClientName { get; init; }

    /// <summary>hello: process id of the adapter.</summary>
    public int? Pid { get; init; }

    /// <summary>tool_call: tool name.</summary>
    public string? Tool { get; init; }

    /// <summary>tool_call: arguments as sent by the MCP client.</summary>
    public JsonObject? Arguments { get; init; }

    /// <summary>tool_result: MCP CallToolResult, passed to the client unchanged.</summary>
    public JsonElement? Result { get; init; }

    /// <summary>error: why a message could not be processed.</summary>
    public IpcError? Error { get; init; }
}

public sealed record IpcError(string Code, string Message);

public static class IpcMessageTypes
{
    public const string Hello = "hello";
    public const string ToolCall = "tool_call";
    public const string ToolCancel = "tool_cancel";
    public const string ToolResult = "tool_result";
    public const string Error = "error";

    // Reserved for add-tool-permissions (same names as AzdoMcp v2):
    // event, approval_request, approval_response, approval_cancel.
}

public static class IpcErrorCodes
{
    public const string UnsupportedVersion = "unsupported_version";
    public const string BadRequest = "bad_request";
    public const string Internal = "internal";
}

public static class IpcProtocol
{
    /// <summary>Incremented on breaking changes of the message shapes.</summary>
    public const int Version = 1;

    /// <summary>Longest accepted line. Large enough for capped screenshots/PDFs as base64.</summary>
    public const int MaxLineBytes = 64 * 1024 * 1024;

    public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        RespectNullableAnnotations = true,
        WriteIndented = false,
    };
}
