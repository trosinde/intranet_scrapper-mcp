using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;

namespace IntranetMcp.Core.Security;

/// <summary>
/// One allowlist entry. Syntax: <c>host</c>, <c>host:port</c>, <c>*.domain</c> or <c>*.domain:port</c>.
/// Hosts are compared case-insensitively in their IDN ASCII (punycode) form.
/// Without a port the pattern matches every port. <c>*.domain</c> matches subdomains only, not
/// <c>domain</c> itself.
/// </summary>
public sealed class HostPattern
{
    private static readonly IdnMapping Idn = new() { AllowUnassigned = false, UseStd3AsciiRules = true };

    private HostPattern(string original, string host, bool wildcard, int? port)
    {
        Original = original;
        Host = host;
        IsWildcard = wildcard;
        Port = port;
    }

    public string Original { get; }

    /// <summary>Normalized ASCII host; for wildcards the domain after <c>*.</c>.</summary>
    public string Host { get; }

    public bool IsWildcard { get; }

    public int? Port { get; }

    public override string ToString() => (IsWildcard ? "*." : string.Empty) + Host + (Port is { } p ? ":" + p.ToString(CultureInfo.InvariantCulture) : string.Empty);

    public static HostPattern Parse(string pattern) =>
        TryParse(pattern, out HostPattern? result, out string? error)
            ? result
            : throw new FormatException($"Invalid host pattern '{pattern}': {error}");

    public static bool TryParse(string? pattern, [NotNullWhen(true)] out HostPattern? result, [NotNullWhen(false)] out string? error)
    {
        result = null;
        string text = (pattern ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            error = "pattern is empty";
            return false;
        }

        if (text.Contains("://", StringComparison.Ordinal) || text.Contains('/', StringComparison.Ordinal)
            || text.Contains('@', StringComparison.Ordinal) || text.Contains('?', StringComparison.Ordinal)
            || text.Contains('#', StringComparison.Ordinal) || text.Any(char.IsWhiteSpace))
        {
            error = "only a host name is allowed (no scheme, path, user or spaces)";
            return false;
        }

        bool wildcard = false;
        if (text.StartsWith("*.", StringComparison.Ordinal))
        {
            wildcard = true;
            text = text[2..];
        }

        if (text.Contains('*', StringComparison.Ordinal))
        {
            error = "'*' is only allowed as leading '*.'";
            return false;
        }

        if (!SplitHostPort(text, out string hostPart, out int? port, out error))
        {
            return false;
        }

        if (!TryNormalizeHost(hostPart, out string? host))
        {
            error = "host name is not valid";
            return false;
        }

        bool isIp = IPAddress.TryParse(host.Trim('[', ']'), out _);
        if (wildcard)
        {
            if (isIp)
            {
                error = "wildcards are not allowed for IP addresses";
                return false;
            }

            if (!host.Contains('.', StringComparison.Ordinal))
            {
                error = "wildcard must name at least a second-level domain (e.g. *.corp.example)";
                return false;
            }
        }

        result = new HostPattern(pattern!.Trim(), host, wildcard, port);
        error = null;
        return true;
    }

    public bool Matches(string normalizedHost, int port)
    {
        if (Port is { } p && p != port)
        {
            return false;
        }

        if (!IsWildcard)
        {
            return string.Equals(normalizedHost, Host, StringComparison.Ordinal);
        }

        return normalizedHost.Length > Host.Length + 1
            && normalizedHost.EndsWith("." + Host, StringComparison.Ordinal);
    }

    /// <summary>Lower-case ASCII (punycode) form without trailing dot; IPv6 keeps its brackets.</summary>
    internal static bool TryNormalizeHost(string host, [NotNullWhen(true)] out string? normalized)
    {
        normalized = null;
        string h = host.Trim();
        if (h.EndsWith('.'))
        {
            h = h[..^1];
        }

        if (h.Length == 0)
        {
            return false;
        }

        if (h.StartsWith('['))
        {
            if (!h.EndsWith(']') || !IPAddress.TryParse(h[1..^1], out IPAddress? v6)
                || v6.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6)
            {
                return false;
            }

            normalized = "[" + v6.ToString().ToLowerInvariant() + "]";
            return true;
        }

        if (IPAddress.TryParse(h, out IPAddress? ip) && ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork
            && h.Count(c => c == '.') == 3)
        {
            normalized = ip.ToString();
            return true;
        }

        try
        {
            string ascii = Idn.GetAscii(h).ToLowerInvariant();
            if (ascii.Split('.').Any(label => label.Length == 0 || label.Length > 63) || ascii.Length > 253)
            {
                return false;
            }

            normalized = ascii;
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool SplitHostPort(string text, out string host, out int? port, [NotNullWhen(false)] out string? error)
    {
        host = text;
        port = null;
        error = null;
        string? portText = null;

        if (text.StartsWith('['))
        {
            int close = text.IndexOf(']', StringComparison.Ordinal);
            if (close < 0)
            {
                error = "missing ']' in IPv6 address";
                return false;
            }

            host = text[..(close + 1)];
            string rest = text[(close + 1)..];
            if (rest.Length > 0)
            {
                if (!rest.StartsWith(':'))
                {
                    error = "unexpected text after IPv6 address";
                    return false;
                }

                portText = rest[1..];
            }
        }
        else
        {
            int colon = text.LastIndexOf(':');
            if (colon >= 0)
            {
                if (text.IndexOf(':', StringComparison.Ordinal) != colon)
                {
                    error = "IPv6 addresses must be written in brackets, e.g. [fd00::1]";
                    return false;
                }

                host = text[..colon];
                portText = text[(colon + 1)..];
            }
        }

        if (portText is not null)
        {
            if (!int.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture, out int p) || p is < 1 or > 65535)
            {
                error = "port must be a number between 1 and 65535";
                return false;
            }

            port = p;
        }

        return true;
    }
}
