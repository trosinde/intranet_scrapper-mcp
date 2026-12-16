using System.Text.Json.Serialization;

namespace IntranetMcp.Core.SharePoint;

/// <summary>Settings of the SharePoint write tools (sharepoint-write spec): empty means no write tool works.</summary>
public sealed class SharePointSettings
{
    public List<WriteRoot> WriteRoots { get; set; } = [];

    public void Normalize()
    {
        WriteRoots = [.. (WriteRoots ?? []).Where(r => r is not null && r.Normalize())];
    }
}

/// <summary>One folder tree the write tools may touch.</summary>
public sealed class WriteRoot
{
    /// <summary>The site, for example <c>https://mt1.sharepoint.com/sites/AIMT-CH</c>.</summary>
    public string SiteUrl { get; set; } = string.Empty;

    /// <summary>Server-relative path of the root folder, for example <c>/sites/AIMT-CH/Shared Documents/General/tools</c>.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>Folder names inside the root that no tool may touch (case-insensitive).</summary>
    public List<string> Exclude { get; set; } = [];

    /// <summary>https prefixes a link file may point to, for example <c>https://github.com/trosinde/</c>.</summary>
    public List<string> LinkUrlPrefixes { get; set; } = [];

    [JsonIgnore]
    public Uri Site => new(SiteUrl);

    /// <summary>Cleans the values; false if the root is unusable and must be dropped.</summary>
    public bool Normalize()
    {
        if (!Uri.TryCreate(SiteUrl?.Trim(), UriKind.Absolute, out var site) || site.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        SiteUrl = site.GetLeftPart(UriPartial.Path).TrimEnd('/');
        var path = (Path ?? string.Empty).Trim().TrimEnd('/');
        var sitePath = Uri.UnescapeDataString(site.AbsolutePath).TrimEnd('/');
        if (!path.StartsWith(sitePath + "/", StringComparison.OrdinalIgnoreCase)
            || path.Contains("..", StringComparison.Ordinal) || path.Contains('\\') || path.Contains('%') || path.Any(char.IsControl))
        {
            return false;
        }

        Path = path;
        Exclude = [.. (Exclude ?? []).Select(e => e?.Trim()).OfType<string>().Where(e => e.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)];
        LinkUrlPrefixes = [.. (LinkUrlPrefixes ?? []).Select(p => p?.Trim()).OfType<string>()
            .Where(p => p.StartsWith("https://", StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.Ordinal)];
        return true;
    }
}

/// <summary>A file or folder of a SharePoint folder listing.</summary>
public sealed record SharePointItem(string Name, string ServerRelativeUrl, string Id, long Size, DateTimeOffset? Modified, bool IsFolder);
