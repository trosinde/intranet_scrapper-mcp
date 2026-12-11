namespace IntranetMcp.Core.Sites;

/// <summary>What a remembered decision applies to (approval dialog, "Set rule" in the log).</summary>
public enum ScopeKind
{
    Page,
    Path,
    Site,
    Domain,
}

public sealed record RuleScope(ScopeKind Kind, SitePattern Pattern)
{
    public override string ToString() => Pattern.ToString();
}

/// <summary>
/// The scopes offered for a URL: this page, each parent path, the site and the parent domain – never a public
/// suffix (design D6). Most specific first.
/// </summary>
public static class RuleScopes
{
    public static IReadOnlyList<RuleScope> For(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (BuiltInBlocks.Check(url) is not null)
        {
            return [];
        }

        var site = HostNames.Display(url);
        var scopes = new List<RuleScope>();
        var segments = Uri.UnescapeDataString(url.AbsolutePath).Split('/', StringSplitOptions.RemoveEmptyEntries);
        for (var n = segments.Length; n > 0; n--)
        {
            var path = "/" + string.Join('/', segments.Take(n));
            if (SitePattern.TryParse(site + path, out var pattern, out _))
            {
                scopes.Add(new RuleScope(n == segments.Length ? ScopeKind.Page : ScopeKind.Path, pattern));
            }
        }

        scopes.Add(new RuleScope(ScopeKind.Site, SitePattern.Parse(site)));

        var host = HostNames.Of(url);
        var dot = host.IndexOf('.', StringComparison.Ordinal);
        if (!HostNames.IsIpAddress(host) && dot > 0)
        {
            var parent = host[(dot + 1)..];
            if (parent.Contains('.', StringComparison.Ordinal) && !HostNames.IsPublicSuffix(parent)
                && SitePattern.TryParse("*." + parent, out var domain, out _))
            {
                scopes.Add(new RuleScope(ScopeKind.Domain, domain));
            }
        }

        return scopes;
    }
}
