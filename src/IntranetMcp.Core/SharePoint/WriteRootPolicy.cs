namespace IntranetMcp.Core.SharePoint;

/// <summary>A folder the server resolved itself: site, server-relative path and the segment the client named.</summary>
public sealed record ResolvedFolder(WriteRoot Root, string Path, string Name);

/// <summary>
/// Path and name rules of the write tools (sharepoint-write spec: write roots, folder argument, links). SharePoint
/// resolves ".." itself, so nothing here relies on the site to refuse a path.
/// </summary>
public static class WriteRootPolicy
{
    public const string NoRoot = "No write root configured – add one on the Tools page";
    public const int MaxNameLength = 128;

    private static readonly System.Buffers.SearchValues<char> ForbiddenSegmentChars = System.Buffers.SearchValues.Create("/\\%");

    private static readonly System.Buffers.SearchValues<char> ForbiddenNameChars = System.Buffers.SearchValues.Create("/\\:*?\"<>|%#");

    /// <summary>The root of the call: <paramref name="root"/> names one by its path or last segment; null needs a single root.</summary>
    public static WriteRoot FindRoot(SharePointSettings settings, string? root)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.WriteRoots.Count == 0)
        {
            throw IntranetMcpException.InvalidArgument(NoRoot);
        }

        if (string.IsNullOrWhiteSpace(root))
        {
            return settings.WriteRoots.Count == 1
                ? settings.WriteRoots[0]
                : throw IntranetMcpException.InvalidArgument("Several write roots are configured – pass root.");
        }

        var name = root.Trim().TrimEnd('/');
        return settings.WriteRoots.FirstOrDefault(r =>
                   string.Equals(r.Path, name, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(r.Path[(r.Path.LastIndexOf('/') + 1)..], name, StringComparison.OrdinalIgnoreCase))
               ?? throw IntranetMcpException.InvalidArgument($"Unknown write root '{name}'.");
    }

    /// <summary>
    /// The folder below the root for one segment. An empty segment is the root itself and only allowed with
    /// <paramref name="allowRoot"/> (listing).
    /// </summary>
    public static ResolvedFolder Resolve(WriteRoot root, string? folder, bool allowRoot)
    {
        ArgumentNullException.ThrowIfNull(root);
        var segment = folder?.Trim() ?? string.Empty;
        if (segment.Length == 0)
        {
            return allowRoot
                ? new ResolvedFolder(root, root.Path, string.Empty)
                : throw IntranetMcpException.InvalidArgument("folder is required.");
        }

        if (segment is "." or ".." || segment.Contains("..", StringComparison.Ordinal)
            || segment.AsSpan().IndexOfAny(ForbiddenSegmentChars) >= 0 || segment.Any(char.IsControl) || segment.Length > MaxNameLength)
        {
            throw IntranetMcpException.InvalidArgument("Invalid folder: pass the name of one folder below the write root.");
        }

        if (root.Exclude.Contains(segment, StringComparer.OrdinalIgnoreCase))
        {
            throw IntranetMcpException.InvalidArgument("Folder is excluded.");
        }

        return new ResolvedFolder(root, $"{root.Path}/{segment}", segment);
    }

    /// <summary>A file name SharePoint accepts, ending in <c>.url</c> (added if missing).</summary>
    public static string LinkFileName(string? name)
    {
        var value = string.IsNullOrWhiteSpace(name) ? "GitHub.url" : name.Trim();
        if (!value.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
        {
            value += ".url";
        }

        if (value.Length > MaxNameLength || value.AsSpan().IndexOfAny(ForbiddenNameChars) >= 0 || value.Any(char.IsControl)
            || value.StartsWith('.') || value.StartsWith('~') || value.EndsWith(' ') || value.StartsWith(".url", StringComparison.OrdinalIgnoreCase))
        {
            throw IntranetMcpException.InvalidArgument("Invalid file name.");
        }

        return value;
    }

    /// <summary>The link target if it is https, free of credentials and under one of the root's prefixes.</summary>
    public static Uri LinkTarget(WriteRoot root, string? url)
    {
        ArgumentNullException.ThrowIfNull(root);
        var text = url?.Trim() ?? string.Empty;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var target) || target.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(target.UserInfo) || text.Any(char.IsControl) || text.Contains(' ', StringComparison.Ordinal))
        {
            throw IntranetMcpException.InvalidArgument("URL not allowed: pass an https URL without credentials.");
        }

        var allowed = root.LinkUrlPrefixes.Any(p => target.AbsoluteUri.StartsWith(p, StringComparison.OrdinalIgnoreCase));
        return allowed ? target : throw IntranetMcpException.InvalidArgument("URL not allowed: it is not under a link URL prefix of the write root.");
    }

    /// <summary>Content of an Internet shortcut file.</summary>
    public static string ShortcutContent(Uri target) => $"[InternetShortcut]\r\nURL={target.AbsoluteUri}\r\n";
}
