using System.Globalization;
using System.Net;

namespace IntranetMcp.Core.Sites;

/// <summary>Host name helpers shared by patterns, decisions and scopes.</summary>
public static class HostNames
{
    private static readonly IdnMapping Idn = new();

    // Generic top-level domains that are never allowed as the base of "*." (two-letter labels are country codes).
    private static readonly HashSet<string> GenericTopLevel = new(StringComparer.Ordinal)
    {
        "com", "net", "org", "edu", "gov", "mil", "int", "info", "biz", "io", "app", "dev", "cloud", "online", "site",
        "xyz", "name", "pro", "mobi", "aero", "coop", "museum", "arpa",
    };

    // Second-level registries and shared hosting domains where one subdomain belongs to one customer
    // (a subset of the public suffix list; "*." on these would cover every tenant).
    private static readonly HashSet<string> SharedSuffixes = new(StringComparer.Ordinal)
    {
        "co.uk", "org.uk", "ac.uk", "gov.uk", "me.uk", "ltd.uk", "plc.uk",
        "com.au", "net.au", "org.au", "edu.au", "gov.au",
        "co.nz", "co.jp", "ne.jp", "or.jp", "co.in", "co.za", "co.kr", "com.br", "com.cn", "com.mx", "com.tr", "com.sg",
        "com.hk", "com.tw", "com.ar", "co.il", "co.at", "or.at", "gv.at",
        "sharepoint.com", "onmicrosoft.com", "atlassian.net", "github.io", "azurewebsites.net", "cloudapp.net",
        "blob.core.windows.net", "amazonaws.com", "cloudfront.net", "appspot.com", "herokuapp.com", "web.app",
        "firebaseapp.com", "netlify.app", "vercel.app", "pages.dev", "workers.dev",
    };

    /// <summary>Lower-case ASCII (punycode) host without a trailing dot; null if it is not a valid host name.</summary>
    public static string? Normalize(string host)
    {
        ArgumentNullException.ThrowIfNull(host);
        var value = host.Trim().TrimEnd('.');
        if (value.Length == 0)
        {
            return null;
        }

        if (IPAddress.TryParse(value, out var ip) && ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
        {
            return ip.ToString();
        }

        try
        {
            value = Idn.GetAscii(value).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return null;
        }

        var labels = value.Split('.');
        return labels.All(IsLabel) ? value : null;
    }

    /// <summary>The host of a URL in the same form as <see cref="Normalize"/> (IPv6 without brackets).</summary>
    public static string Of(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        return url.HostNameType == UriHostNameType.IPv6
            ? url.Host.Trim('[', ']').ToLowerInvariant()
            : url.IdnHost.TrimEnd('.').ToLowerInvariant();
    }

    /// <summary>Host with ":port" when the URL does not use the default port of its scheme.</summary>
    public static string Display(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        var host = url.HostNameType == UriHostNameType.IPv6 ? $"[{Of(url)}]" : Of(url);
        return url.IsDefaultPort ? host : $"{host}:{url.Port.ToString(CultureInfo.InvariantCulture)}";
    }

    public static bool IsIpAddress(string host) => IPAddress.TryParse(host, out _);

    /// <summary>
    /// True if "*.&lt;domain&gt;" would cover sites of different owners: a top-level domain, a two-letter country
    /// code or a known shared suffix such as <c>co.uk</c> or <c>sharepoint.com</c>.
    /// </summary>
    public static bool IsPublicSuffix(string domain)
    {
        ArgumentNullException.ThrowIfNull(domain);
        if (SharedSuffixes.Contains(domain))
        {
            return true;
        }

        return !domain.Contains('.', StringComparison.Ordinal) && (domain.Length == 2 || GenericTopLevel.Contains(domain));
    }

    private static bool IsLabel(string label) =>
        label.Length is > 0 and <= 63
        && label[0] != '-' && label[^1] != '-'
        && label.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '_');
}
