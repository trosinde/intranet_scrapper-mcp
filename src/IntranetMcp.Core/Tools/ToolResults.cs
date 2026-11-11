using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace IntranetMcp.Core.Tools;

public static class ToolResults
{
    public static CallToolResult Error(string message) => new()
    {
        IsError = true,
        Content = [new TextContentBlock { Text = message }],
    };

    public static CallToolResult Text(string text) => new()
    {
        Content = [new TextContentBlock { Text = text }],
    };

    public static JsonElement ToJson(CallToolResult result) =>
        JsonSerializer.SerializeToElement(result, McpJsonUtilities.DefaultOptions);

    public static CallToolResult FromJson(JsonElement json) =>
        json.Deserialize<CallToolResult>(McpJsonUtilities.DefaultOptions)
        ?? throw new JsonException("CallToolResult is null.");
}
