using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace IntranetMcp.Core.Sites;

/// <summary>
/// Pattern of a site rule: <c>host[:port][/path]</c> (site-access spec, design D4). The host may start with
/// <c>*.</c> and then matches every subdomain but not the domain itself; the path is a prefix on segment
/// boundaries. Host and path compare case-insensitively; the scheme does not matter.
/// </summary>
public sealed class SitePattern : IEquatable<SitePattern>
{
    private SitePattern(string host, bool wildcard, int? port, string path)
    {
        Host = host;
        IsWildcard = wildcard;
        Port = port;
        Path = path;
    }

    /// <summary>Host without "*.", lower-case ASCII.</summary>
    public string Host { get; }

    public bool IsWildcard { get; }

    public int? Port { get; }

    /// <summary>Path prefix starting with "/" and without a trailing "/", or empty for the whole site.</summary>
    public string Path { get; }

    public int HostLabels => Host.Split('.').Length;

    public int PathSegments => Path.Length == 0 ? 0 : Path.Count(c => c == '/');

    /// <summary>Canonical text, as stored in sites.json and shown in the list.</summary>
    public override string ToString()
    {
        var host = (IsWildcard ? "*." : string.Empty) + (Host.Contains(':', StringComparison.Ordinal) ? $"[{Host}]" : Host);
        var port = Port is { } p ? ":" + p.ToString(CultureInfo.InvariantCulture) : string.Empty;
        return host + port + Path;
    }

    public static SitePattern Parse(string text) =>
        TryParse(text, out var pattern, out var error) ? pattern : throw new FormatException(error);

    /// <summary>Parses and validates; <paramref name="error"/> says why a pattern is rejected (shown at the field).</summary>
    public static bool TryParse(string? text, [NotNullWhen(true)] out SitePattern? pattern, [NotNullWhen(false)] out string? error)
    {
        pattern = null;
        var value = text?.Trim() ?? string.Empty;
        error = Validate(value, out var hostPart, out var pathPart);
        if (error is not null)
        {
            return false;
        }

        var wildcard = hostPart.StartsWith("*.", StringComparison.Ordinal);
        if (wildcard)
        {
            hostPart = hostPart[2..];
        }

        int? port = null;
        string host;
        if (hostPart.StartsWith('['))
        {
            var close = hostPart.IndexOf(']', StringComparison.Ordinal);
            if (close < 0 || !System.Net.IPAddress.TryParse(hostPart[1..close], out var v6))
            {
                error = "The IPv6 address is not valid.";
                return false;
            }

            host = v6.ToString().ToLowerInvariant();
            hostPart = hostPart[(close + 1)..];
            if (hostPart.Length > 0 && !TryPort(hostPart, out port, out error))
            {
                return false;
            }
        }
        else
        {
            var colon = hostPart.LastIndexOf(':');
            if (colon >= 0)
            {
                if (!TryPort(hostPart[colon..], out port, out error))
                {
                    return false;
                }

                hostPart = hostPart[..colon];
            }

            if (hostPart.Contains('*', StringComparison.Ordinal))
            {
                error = "A wildcard is only allowed as \"*.\" at the start, for example *.example.local.";
                return false;
            }

            host = HostNames.Normalize(hostPart) ?? string.Empty;
            if (host.Length == 0)
            {
                error = $"\"{hostPart}\" is not a valid host name.";
                return false;
            }
        }

        if (wildcard && (HostNames.IsIpAddress(host) || HostNames.IsPublicSuffix(host)))
        {
            error = $"\"*.{host}\" would cover sites of many owners. Use a domain you know, for example *.example.local.";
            return false;
        }

        pattern = new SitePattern(host, wildcard, port, NormalizePath(pathPart));
        return true;
    }

    /// <summary>True if the URL is covered: host (and port, if set) match and the path starts with the prefix on a segment boundary.</summary>
    public bool Matches(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (!url.IsAbsoluteUri)
        {
            return false;
        }

        var host = HostNames.Of(url);
        var hostMatches = IsWildcard
            ? host.EndsWith("." + Host, StringComparison.Ordinal)
            : string.Equals(host, Host, StringComparison.Ordinal);
        if (!hostMatches || (Port is { } port && url.Port != port))
        {
            return false;
        }

        return PathMatches(Path, Uri.UnescapeDataString(url.AbsolutePath));
    }

    /// <summary>True if every URL this pattern matches is also matched by <paramref name="other"/>.</summary>
    public bool IsCoveredBy(SitePattern other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var hostCovered = other.IsWildcard
            ? (IsWildcard ? Host == other.Host || Host.EndsWith("." + other.Host, StringComparison.Ordinal) : Host.EndsWith("." + other.Host, StringComparison.Ordinal))
            : !IsWildcard && Host == other.Host;
        var portCovered = other.Port is null || other.Port == Port;
        return hostCovered && portCovered && PathMatches(other.Path, Uri.UnescapeDataString(Path));
    }

    /// <summary>True if the pattern matches some URL on <paramref name="host"/> (any path, any port the pattern allows).</summary>
    public bool CoversHost(string host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return IsWildcard ? host.EndsWith("." + Host, StringComparison.Ordinal) : host == Host;
    }

    public bool Equals(SitePattern? other) =>
        other is not null && string.Equals(ToString(), other.ToString(), StringComparison.OrdinalIgnoreCase);

    public override bool Equals(object? obj) => Equals(obj as SitePattern);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(ToString());

    internal static bool PathMatches(string prefix, string path)
    {
        if (prefix.Length == 0)
        {
            return true;
        }

        var unescaped = Uri.UnescapeDataString(prefix);
        return path.StartsWith(unescaped, StringComparison.OrdinalIgnoreCase)
            && (path.Length == unescaped.Length || path[unescaped.Length] == '/');
    }

    private static string? Validate(string value, out string hostPart, out string pathPart)
    {
        hostPart = string.Empty;
        pathPart = string.Empty;
        if (value.Length == 0)
        {
            return "Enter a host, for example wiki.example.local.";
        }

        if (value.Contains("://", StringComparison.Ordinal))
        {
            return "Leave out the scheme (http:// or https://); a rule applies to both.";
        }

        if (value.Contains('?', StringComparison.Ordinal) || value.Contains('#', StringComparison.Ordinal))
        {
            return "A rule cannot contain a query string or a fragment.";
        }

        var slash = value.IndexOf('/', StringComparison.Ordinal);
        hostPart = slash < 0 ? value : value[..slash];
        pathPart = slash < 0 ? string.Empty : value[slash..];
        if (hostPart.Any(char.IsWhiteSpace) || pathPart.Any(c => char.IsWhiteSpace(c) && c != ' ')
            || value.Contains('@', StringComparison.Ordinal) || value.Contains('\\', StringComparison.Ordinal))
        {
            return "A rule cannot contain spaces in the host, line breaks, \"@\" or \"\\\".";
        }
        if (hostPart.Length == 0)
        {
            return "Enter a host before the path, for example wiki.example.local/display/LAB.";
        }

        if (hostPart is "*" or "*.")
        {
            return "\"*\" alone would match every site. Enter a host or a domain such as *.example.local.";
        }

        return pathPart.Contains('*', StringComparison.Ordinal) ? "A path cannot contain \"*\"; it is a prefix anyway." : null;
    }

    private static bool TryPort(string text, out int? port, [NotNullWhen(false)] out string? error)
    {
        port = null;
        error = null;
        if (text.Length > 1 && text[0] == ':' && int.TryParse(text[1..], NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value is > 0 and <= 65535)
        {
            port = value;
            return true;
        }

        error = $"\"{text}\" is not a valid port.";
        return false;
    }

    private static string NormalizePath(string path)
    {
        var trimmed = path.TrimEnd('/');
        while (trimmed.Contains("//", StringComparison.Ordinal))
        {
            trimmed = trimmed.Replace("//", "/", StringComparison.Ordinal);
        }

        return trimmed;
    }
}
