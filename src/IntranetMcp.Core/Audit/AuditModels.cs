using IntranetMcp.Core.Access;
using IntranetMcp.Core.Sites;

namespace IntranetMcp.Core.Audit;

/// <summary>
/// One tool call in the log (audit-log spec). Never page or document content, search terms, cookies or tokens;
/// <see cref="Path"/> is already redacted by <see cref="UrlRedaction"/>.
/// </summary>
/// <param name="Scheme">"http" or "https"; empty for tools without a URL.</param>
/// <param name="Site">Host, with ":port" if not the default port; empty for tools without a URL.</param>
/// <param name="Rule">Deciding rule pattern, "default", "built-in" or null (no URL decided).</param>
/// <param name="Size">Characters (or bytes for images) returned to the client.</param>
public sealed record AuditRecord(
    DateTimeOffset Time,
    string Client,
    string Tool,
    string Scheme,
    string Site,
    string Path,
    CallResult Result,
    string? Rule,
    long DurationMs,
    long Size,
    long Id = 0)
{
    public bool DecidedByDefault => Rule == "default";

    /// <summary>The URL rebuilt from the stored parts (query strings may be "?…"), or null for tools without a URL.</summary>
    public Uri? Url => Site.Length > 0 && Uri.TryCreate($"{Scheme}://{Site}{Path}", UriKind.Absolute, out var url) ? url : null;

    /// <summary>The mode this record's URL would get now (audit-log spec: mode now), or null without a URL.</summary>
    public AccessMode? ModeNow(SiteRuleSet rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return Url is { } url ? rules.Decide(url).Mode : null;
    }

    public static string ResultText(CallResult result) => result.ToString().ToLowerInvariant();
}

/// <summary>Filter of the Log page (audit-log spec: filters and export). Null fields do not filter.</summary>
/// <param name="Search">Case-insensitive text in site or path.</param>
/// <param name="WithoutRule">Only rows decided by the default.</param>
public sealed record AuditFilter(
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    string? Client = null,
    string? Site = null,
    CallResult? Result = null,
    bool WithoutRule = false,
    string? Search = null,
    int Limit = 1000);

/// <summary>A site on the Sites page under "New sites".</summary>
public sealed record NewSite(string Site, int Calls, DateTimeOffset LastCall);

public interface IAuditLog
{
    Task<long> WriteAsync(AuditRecord record, CancellationToken cancellationToken);
}

/// <summary>Reduces a URL to what the log may store (design D10).</summary>
public static class UrlRedaction
{
    public const string Redacted = "?…";

    /// <summary>Path, plus "?…" if the URL had a query string or a fragment, unless <paramref name="keepQuery"/>.</summary>
    public static string Path(Uri url, bool keepQuery)
    {
        ArgumentNullException.ThrowIfNull(url);
        var hasExtra = url.Query.Length > 0 || url.Fragment.Length > 0;
        if (!hasExtra)
        {
            return url.AbsolutePath;
        }

        return keepQuery ? url.AbsolutePath + url.Query + url.Fragment : url.AbsolutePath + Redacted;
    }
}
