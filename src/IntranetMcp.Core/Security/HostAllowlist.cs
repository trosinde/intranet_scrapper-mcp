using IntranetMcp.Core.Configuration;

namespace IntranetMcp.Core.Security;

/// <summary>Decides which URLs may be fetched and receive Windows credentials.</summary>
public sealed class HostAllowlist
{
    private readonly HostPattern[] _patterns;

    public HostAllowlist(IEnumerable<HostPattern> patterns)
    {
        _patterns = [.. patterns];
    }

    public static HostAllowlist Empty { get; } = new([]);

    public IReadOnlyList<HostPattern> Patterns => _patterns;

    public static HostAllowlist FromConfig(IntranetMcpConfig config) =>
        new(config.Hosts.Select(h => HostPattern.Parse(h.Pattern)));

    public HostCheckResult Check(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri? uri))
        {
            return HostCheckResult.Deny(HostCheckOutcome.InvalidUrl, host: null, $"Invalid URL: {url}");
        }

        return Check(uri);
    }

    public HostCheckResult Check(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);

        if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
        {
            return HostCheckResult.Deny(HostCheckOutcome.UnsupportedScheme, uri.Host, $"Unsupported URL scheme: {uri.Scheme}");
        }

        string displayHost = uri.Host;
        if (!HostPattern.TryNormalizeHost(uri.IdnHost.Length > 0 && uri.HostNameType == UriHostNameType.IPv6 ? "[" + uri.IdnHost.Trim('[', ']') + "]" : uri.IdnHost, out string? host))
        {
            return HostCheckResult.Deny(HostCheckOutcome.InvalidUrl, displayHost, $"Invalid URL: {uri}");
        }

        foreach (HostPattern pattern in _patterns)
        {
            if (pattern.Matches(host, uri.Port))
            {
                return HostCheckResult.Allow(displayHost);
            }
        }

        return HostCheckResult.Deny(HostCheckOutcome.HostNotAllowed, displayHost, $"Host not allowed: {displayHost}");
    }

    public bool IsAllowed(Uri uri) => Check(uri).IsAllowed;
}

public enum HostCheckOutcome
{
    Allowed,
    HostNotAllowed,
    InvalidUrl,
    UnsupportedScheme,
}

public sealed record HostCheckResult(HostCheckOutcome Outcome, string? Host, string? Message)
{
    public bool IsAllowed => Outcome == HostCheckOutcome.Allowed;

    public static HostCheckResult Allow(string host) => new(HostCheckOutcome.Allowed, host, null);

    public static HostCheckResult Deny(HostCheckOutcome outcome, string? host, string message) => new(outcome, host, message);
}
