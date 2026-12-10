using System.Net;

namespace IntranetMcp.Core.Content;

/// <summary>One page of a long text (design D8: results are paged by characters).</summary>
public sealed record TextPage(string Content, int TotalChars, bool Truncated, int? NextOffset);

public static class Paging
{
    public const int DefaultMaxChars = 20_000;
    public const int MaxChars = 100_000;

    /// <summary>
    /// Characters <paramref name="offset"/> to <paramref name="offset"/> + <paramref name="maxChars"/>;
    /// <paramref name="maxChars"/> is capped at <see cref="MaxChars"/>. A cut never splits a surrogate pair.
    /// </summary>
    public static TextPage Slice(string text, int offset, int maxChars)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (offset < 0)
        {
            throw IntranetMcpException.InvalidArgument("offset must be 0 or more.");
        }

        if (maxChars < 1)
        {
            throw IntranetMcpException.InvalidArgument("max_chars must be 1 or more.");
        }

        maxChars = Math.Min(maxChars, MaxChars);
        if (offset >= text.Length)
        {
            return new TextPage(string.Empty, text.Length, false, null);
        }

        var end = Math.Min(text.Length, offset + maxChars);
        if (end < text.Length && end > offset + 1 && char.IsHighSurrogate(text[end - 1]))
        {
            end--;
        }

        var truncated = end < text.Length;
        return new TextPage(text[offset..end], text.Length, truncated, truncated ? end : null);
    }
}

/// <summary>Reason phrases for status codes when the browser does not report one (HTTP/2 has none).</summary>
public static class HttpStatusText
{
    public static string For(int status, string? reported)
    {
        if (!string.IsNullOrWhiteSpace(reported))
        {
            return reported.Trim();
        }

        return status switch
        {
            400 => "Bad Request",
            401 => "Unauthorized",
            403 => "Forbidden",
            404 => "Not Found",
            405 => "Method Not Allowed",
            408 => "Request Timeout",
            410 => "Gone",
            429 => "Too Many Requests",
            500 => "Internal Server Error",
            502 => "Bad Gateway",
            503 => "Service Unavailable",
            504 => "Gateway Timeout",
            _ => Enum.IsDefined(typeof(HttpStatusCode), status) ? ((HttpStatusCode)status).ToString() : "Error",
        };
    }
}
