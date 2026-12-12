using IntranetMcp.Core.Audit;

namespace IntranetMcp.Core.Sites;

/// <summary>Start URL of "Sign in…" for one site (browser-session spec: sign in).</summary>
public static class SignInStart
{
    /// <summary>
    /// The address a rule stands for, or null if there is nothing to open: a wildcard has no single host, and calls
    /// to a site on Blocked never reach it.
    /// </summary>
    public static Uri? For(SiteRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return rule.Mode == AccessMode.Blocked || rule.Pattern.IsWildcard ? null : Open($"https://{rule.Pattern}/");
    }

    /// <summary>The logged address without its query string ("?…" in the log is not a real one), or null without a site.</summary>
    public static Uri? For(AuditRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return record.Url is { } url ? Open(url.GetLeftPart(UriPartial.Path)) : null;
    }

    private static Uri? Open(string text) =>
        Uri.TryCreate(text, UriKind.Absolute, out var url) && BuiltInBlocks.Check(url) is null ? url : null;
}
