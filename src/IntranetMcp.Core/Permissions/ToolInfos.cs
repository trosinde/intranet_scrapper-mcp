using IntranetMcp.Core.Sites;

namespace IntranetMcp.Core.Permissions;

/// <summary>Tool groups of the tool-permissions spec. System is always Allowed.</summary>
public enum ToolGroup
{
    Read,
    Documents,
    Search,
    Screenshots,
    SharePointWrite,
    System,
}

/// <param name="Mutates">Changes a site: always asks for approval (sharepoint-write spec).</param>
public sealed record ToolInfo(string Name, ToolGroup Group, bool UsesUrl, bool Mutates = false);

/// <summary>The tool catalogue (intranet-tools spec).</summary>
public static class ToolInfos
{
    public const string ReadPage = "intranet_read_page";
    public const string GetLinks = "intranet_get_links";
    public const string ReadDocument = "intranet_read_document";
    public const string Search = "intranet_search";
    public const string Screenshot = "intranet_screenshot";
    public const string ListSites = "intranet_list_sites";
    public const string Ping = "ping";
    public const string SharePointList = "sharepoint_list";
    public const string SharePointDelete = "sharepoint_delete";
    public const string SharePointUploadLink = "sharepoint_upload_link";

    public static IReadOnlyList<ToolInfo> All { get; } =
    [
        new(ReadPage, ToolGroup.Read, true),
        new(GetLinks, ToolGroup.Read, true),
        new(ReadDocument, ToolGroup.Documents, true),
        new(Search, ToolGroup.Search, true),
        new(Screenshot, ToolGroup.Screenshots, true),
        new(ListSites, ToolGroup.System, false),
        new(Ping, ToolGroup.System, false),
        new(SharePointList, ToolGroup.SharePointWrite, false),
        new(SharePointDelete, ToolGroup.SharePointWrite, false, Mutates: true),
        new(SharePointUploadLink, ToolGroup.SharePointWrite, false, Mutates: true),
    ];

    public static ToolInfo? Find(string name) => All.FirstOrDefault(t => t.Name == name);
}

/// <summary>
/// Modes per group and per tool (tool-permissions spec). A tool without its own mode inherits the group mode;
/// a missing group mode is Allowed (fresh install: only the site rules decide), except SharePoint write: Blocked.
/// </summary>
public sealed class ToolPermissions
{
    public Dictionary<ToolGroup, AccessMode> Groups { get; set; } = [];

    public Dictionary<string, AccessMode> Tools { get; set; } = new(StringComparer.Ordinal);

    public AccessMode ModeFor(string tool)
    {
        var info = ToolInfos.Find(tool);
        if (info is null)
        {
            return AccessMode.Blocked;
        }

        if (info.Group == ToolGroup.System)
        {
            return AccessMode.Allowed;
        }

        var mode = Tools.TryGetValue(tool, out var own) ? own : GroupMode(info.Group);
        return info.Group == ToolGroup.SharePointWrite ? ClampWrite(mode) : mode;
    }

    public AccessMode GroupMode(ToolGroup group) => group switch
    {
        ToolGroup.System => AccessMode.Allowed,
        ToolGroup.SharePointWrite => ClampWrite(Groups.GetValueOrDefault(group, AccessMode.Blocked)),
        _ => Groups.GetValueOrDefault(group, AccessMode.Allowed),
    };

    /// <summary>The group SharePoint write is never Allowed and starts Blocked (sharepoint-write spec).</summary>
    public static AccessMode ClampWrite(AccessMode mode) => mode == AccessMode.Allowed ? AccessMode.Ask : mode;

    /// <summary>Tools offered in tools/list: every tool that is not Blocked.</summary>
    public bool IsOffered(string tool) => ModeFor(tool) != AccessMode.Blocked;
}
