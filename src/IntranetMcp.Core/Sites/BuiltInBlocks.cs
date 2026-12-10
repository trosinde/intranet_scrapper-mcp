using System.Net;
using System.Net.Sockets;

namespace IntranetMcp.Core.Sites;

/// <summary>
/// URLs that are always Blocked, whatever the rules say (site-access spec: built-in blocks). Not configurable.
/// </summary>
public static class BuiltInBlocks
{
    /// <summary>The reason without "Blocked: ", or null if the URL passes.</summary>
    public static string? Check(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (!url.IsAbsoluteUri || (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps))
        {
            return "only http and https";
        }

        if (!string.IsNullOrEmpty(url.UserInfo))
        {
            return "user name or password in the URL";
        }

        var host = HostNames.Of(url);
        if (host.Length == 0)
        {
            return "no host in the URL";
        }

        if (host == "localhost" || host.EndsWith(".localhost", StringComparison.Ordinal))
        {
            return "loopback address";
        }

        return IPAddress.TryParse(host, out var ip) ? CheckAddress(ip) : null;
    }

    internal static string? CheckAddress(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6)
        {
            ip = ip.MapToIPv4();
        }

        if (IPAddress.IsLoopback(ip))
        {
            return "loopback address";
        }

        if (ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))
        {
            return "unspecified address";
        }

        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            var bytes = ip.GetAddressBytes();
            return bytes[0] == 169 && bytes[1] == 254 ? "link-local address" : null;
        }

        return ip.IsIPv6LinkLocal ? "link-local address" : null;
    }
}
