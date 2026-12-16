using System.Reflection;
using IntranetMcp.Core.Hosting;
using IntranetMcp.Core.Permissions;
using ModelContextProtocol.Server;

namespace IntranetMcp.Core.Tools;

/// <summary>Builds the tools and puts the offered ones into the shared registry.</summary>
public static class ToolCatalog
{
    /// <summary>All tools (the seven read tools and the SharePoint write tools), each wrapped by the gate.</summary>
    public static IReadOnlyList<McpServerTool> Create(ToolGate gate)
    {
        ArgumentNullException.ThrowIfNull(gate);
        return [.. Wrap(new IntranetTools(gate.Environment), gate), .. Wrap(new SharePointTools(gate.Environment), gate)];
    }

    private static IEnumerable<McpServerTool> Wrap(object target, ToolGate gate) =>
        target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Select(m => (Method: m, Attribute: m.GetCustomAttribute<McpServerToolAttribute>()))
            .Where(t => t.Attribute is not null)
            .Select(t => (McpServerTool)new GatedTool(
                McpServerTool.Create(t.Method, target, new McpServerToolCreateOptions { Name = t.Attribute!.Name }), gate));

    /// <summary>
    /// Replaces the registry content in one step, so clients get a single <c>notifications/tools/list_changed</c>;
    /// Blocked tools are left out (tool-permissions spec). Nothing happens when the list stays the same.
    /// </summary>
    public static void Publish(ToolRegistry registry, IEnumerable<McpServerTool> tools, ToolPermissions permissions)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(tools);
        ArgumentNullException.ThrowIfNull(permissions);
        var offered = tools.Where(t => permissions.IsOffered(t.ProtocolTool.Name)).ToList();
        var current = registry.Tools.Select(t => t.ProtocolTool.Name).Order(StringComparer.Ordinal);
        if (current.SequenceEqual(offered.Select(t => t.ProtocolTool.Name).Order(StringComparer.Ordinal)))
        {
            return;
        }

        using (registry.Tools.DeferChangedEvents())
        {
            registry.Tools.Clear();
            foreach (var tool in offered)
            {
                registry.Tools.Add(tool);
            }
        }
    }
}
