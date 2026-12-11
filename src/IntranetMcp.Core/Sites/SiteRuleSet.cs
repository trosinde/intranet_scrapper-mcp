namespace IntranetMcp.Core.Sites;

/// <summary>Where a rule came from, shown on the Sites page.</summary>
public enum RuleSource
{
    User,
    Dialog,
    Log,
    NewSites,
    Import,
}

/// <summary>One site rule (site-access spec: site rules).</summary>
/// <param name="SearchUrl">Search URL template with <c>{query}</c>, for <c>intranet_search</c>.</param>
/// <param name="ContentSelector">CSS selector of the main content, used when the call gives none.</param>
public sealed record SiteRule(
    SitePattern Pattern,
    AccessMode Mode,
    string? Label = null,
    string? SearchUrl = null,
    string? ContentSelector = null,
    RuleSource Source = RuleSource.User,
    DateTimeOffset? Created = null)
{
    public const string QueryPlaceholder = "{query}";

    /// <summary>Null if the template is usable, else why not.</summary>
    public static string? ValidateSearchUrl(string? template)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return null;
        }

        if (!template.Contains(QueryPlaceholder, StringComparison.Ordinal))
        {
            return "The search URL needs {query} where the search words go.";
        }

        var probe = template.Replace(QueryPlaceholder, "x", StringComparison.Ordinal);
        return Uri.TryCreate(probe, UriKind.Absolute, out var url) && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps)
            ? null
            : "The search URL must be a full http or https address.";
    }
}

/// <summary>How a decision was reached.</summary>
public enum DecisionKind
{
    BuiltIn,
    Rule,
    Default,
}

/// <summary>The mode a URL gets and why (site-access spec).</summary>
public sealed record SiteDecision(AccessMode Mode, DecisionKind Kind, string Host, SiteRule? Rule, string? BuiltInReason = null)
{
    /// <summary>Text for clients and the approval dialog, for example "No rule for wiki.example.local – default: Ask".</summary>
    public string Reason => Kind switch
    {
        DecisionKind.BuiltIn => $"Blocked: {BuiltInReason}",
        DecisionKind.Default when Mode == AccessMode.Blocked => $"Blocked: no rule for {Host}",
        DecisionKind.Default => $"No rule for {Host} – default: {Mode}",
        _ when Mode == AccessMode.Blocked => $"Blocked: rule {Rule!.Pattern}",
        _ => $"Rule {Rule!.Pattern} – {Mode}",
    };

    /// <summary>Text for "Test a URL" and the log, for example "Blocked – rule wiki.example.local/display/HR".</summary>
    public string Summary => Kind switch
    {
        DecisionKind.BuiltIn => $"Blocked – built-in: {BuiltInReason}",
        DecisionKind.Default => $"{Mode} – default (no rule for {Host})",
        _ => $"{Mode} – rule {Rule!.Pattern}",
    };

    /// <summary>Value of the log column "rule": the pattern, "default" or "built-in".</summary>
    public string RuleText => Kind switch
    {
        DecisionKind.BuiltIn => "built-in",
        DecisionKind.Default => "default",
        _ => Rule!.Pattern.ToString(),
    };
}

/// <summary>
/// Immutable set of rules plus the default for sites without a rule. Decides a URL: built-in blocks, then the
/// most specific rule, then the default (design D4). The order of <see cref="Rules"/> does not matter.
/// </summary>
public sealed class SiteRuleSet
{
    public SiteRuleSet(IEnumerable<SiteRule> rules, AccessMode defaultMode = AccessMode.Ask)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (defaultMode == AccessMode.Allowed)
        {
            throw new ArgumentException("Allowed is not offered as default for sites without a rule.", nameof(defaultMode));
        }

        Rules = [.. rules];
        DefaultMode = defaultMode;
    }

    public static SiteRuleSet Empty { get; } = new([]);

    public IReadOnlyList<SiteRule> Rules { get; }

    public AccessMode DefaultMode { get; }

    public SiteDecision Decide(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        var builtIn = BuiltInBlocks.Check(url);
        var host = url.IsAbsoluteUri ? HostNames.Display(url) : string.Empty;
        if (builtIn is not null)
        {
            return new SiteDecision(AccessMode.Blocked, DecisionKind.BuiltIn, host, null, builtIn);
        }

        var best = Rules.Where(r => r.Pattern.Matches(url)).OrderByDescending(r => r, Specificity.Instance).FirstOrDefault();
        return best is null
            ? new SiteDecision(DefaultMode, DecisionKind.Default, host, null)
            : new SiteDecision(best.Mode, DecisionKind.Rule, host, best);
    }

    /// <summary>The rule with exactly this pattern, if any.</summary>
    public SiteRule? Find(SitePattern pattern) => Rules.FirstOrDefault(r => r.Pattern.Equals(pattern));

    /// <summary>True if any rule covers some URL on <paramref name="host"/>; such a site is not "new".</summary>
    public bool HasRuleFor(string host) => Rules.Any(r => r.Pattern.CoversHost(host));

    /// <summary>Most specific first: exact host, more host labels, port given, longer path, more restrictive.</summary>
    private sealed class Specificity : IComparer<SiteRule>
    {
        public static readonly Specificity Instance = new();

        public int Compare(SiteRule? x, SiteRule? y)
        {
            ArgumentNullException.ThrowIfNull(x);
            ArgumentNullException.ThrowIfNull(y);
            int c;
            if ((c = (!x.Pattern.IsWildcard).CompareTo(!y.Pattern.IsWildcard)) != 0
                || (c = x.Pattern.HostLabels.CompareTo(y.Pattern.HostLabels)) != 0
                || (c = (x.Pattern.Port is not null).CompareTo(y.Pattern.Port is not null)) != 0
                || (c = x.Pattern.PathSegments.CompareTo(y.Pattern.PathSegments)) != 0
                || (c = x.Pattern.Path.Length.CompareTo(y.Pattern.Path.Length)) != 0)
            {
                return c;
            }

            return x.Mode.CompareTo(y.Mode);
        }
    }
}
