using System.Text.Json;
using System.Text.Json.Nodes;
using IntranetMcp.Core.Tools;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace IntranetMcp.Core.Mcp;

/// <summary>
/// MCP server of the adapter, built on the official SDK with low-level handlers
/// (same approach as AzdoMcp v2): tools/list is answered locally from <see cref="ToolCatalog"/>,
/// tools/call is forwarded to the manager. initialize, ping and notifications/cancelled are
/// handled by the SDK; requests run concurrently.
/// </summary>
public static class IntranetMcpServer
{
    public const string ServerName = "intranet-mcp";

    public static McpServerOptions CreateOptions(IToolCallForwarder forwarder, string version)
    {
        ArgumentNullException.ThrowIfNull(forwarder);
        IList<Tool> tools = [.. ToolCatalog.All.Select(ToProtocolTool)];

        return new McpServerOptions
        {
            ServerInfo = new Implementation { Name = ServerName, Version = version },
            // Not pinned: the SDK answers initialize with the version the client asked for
            // (2024-11-05 … 2025-11-25). Pinning would force 2025-11-25 on older clients.
            ProtocolVersion = null,
            Capabilities = new ServerCapabilities { Tools = new ToolsCapability { ListChanged = false } },
            Handlers = new McpServerHandlers
            {
                ListToolsHandler = (_, _) => ValueTask.FromResult(new ListToolsResult { Tools = tools }),
                CallToolHandler = async (ctx, ct) =>
                {
                    string name = ctx.Params?.Name ?? string.Empty;
                    if (ToolCatalog.Find(name) is null)
                    {
                        return ToolResults.Error($"Unknown tool: {name}");
                    }

                    JsonObject args = ToJsonObject(ctx.Params?.Arguments);
                    return await forwarder.CallAsync(name, args, ctx.Server.ClientInfo?.Name, ct).ConfigureAwait(false);
                },
            },
        };
    }

    public static Tool ToProtocolTool(ToolDefinition d) => new()
    {
        Name = d.Name,
        Description = d.Description,
        InputSchema = d.InputSchema,
        Annotations = new ToolAnnotations
        {
            ReadOnlyHint = d.ReadOnly,
            DestructiveHint = d.Name == ToolNames.ExecuteJs,
            OpenWorldHint = false,
        },
    };

    private static JsonObject ToJsonObject(IDictionary<string, JsonElement>? arguments)
    {
        var obj = new JsonObject();
        if (arguments is not null)
        {
            foreach ((string key, JsonElement value) in arguments)
            {
                obj[key] = JsonNode.Parse(value.GetRawText());
            }
        }

        return obj;
    }
}
