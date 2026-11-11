using System.Text.Json;

namespace IntranetMcp.Core.Tools;

/// <summary>One MCP tool: name, description and the JSON input schema shown in tools/list.</summary>
public sealed record ToolDefinition(string Name, string Description, JsonElement InputSchema, bool ReadOnly, bool HasUrl);
