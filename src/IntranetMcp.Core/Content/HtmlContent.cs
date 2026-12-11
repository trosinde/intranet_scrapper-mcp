using System.Text;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace IntranetMcp.Core.Content;

/// <summary>A link of the main content.</summary>
public sealed record PageLink(string Text, Uri Url);

/// <summary>
/// Turns the main-content HTML from the browser into Markdown or plain text with absolute links, and lists its
/// links (design D8). Scripts, styles and embedded frames are dropped.
/// </summary>
public static class HtmlContent
{
    private static readonly string[] Dropped = ["script", "style", "noscript", "template", "iframe", "object", "embed", "svg", "canvas", "form"];

    private static readonly HashSet<string> Blocks = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "div", "section", "article", "main", "aside", "header", "footer", "nav", "h1", "h2", "h3", "h4", "h5", "h6",
        "ul", "ol", "li", "dl", "dt", "dd", "table", "thead", "tbody", "tfoot", "tr", "pre", "blockquote", "figure",
        "figcaption", "hr", "br", "address", "details", "summary",
    };

    private static readonly ReverseMarkdown.Converter Markdown = CreateConverter();

    public static string ToMarkdown(string html, Uri baseUrl)
    {
        var body = Prepare(html, baseUrl);
        return Tidy(Markdown.Convert(body.InnerHtml));
    }

    public static string ToText(string html, Uri baseUrl)
    {
        var body = Prepare(html, baseUrl);
        var text = new StringBuilder();
        AppendText(body, text);
        return Tidy(text.ToString(), trimStart: true);
    }

    /// <summary>Unique http(s) links in document order, without fragments.</summary>
    public static IReadOnlyList<PageLink> Links(string html, Uri baseUrl)
    {
        var body = Prepare(html, baseUrl);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var links = new List<PageLink>();
        foreach (var anchor in body.QuerySelectorAll("a[href]"))
        {
            if (!TryAbsolute(anchor.GetAttribute("href"), baseUrl, out var url))
            {
                continue;
            }

            url = new UriBuilder(url) { Fragment = string.Empty }.Uri;
            if (!seen.Add(url.AbsoluteUri))
            {
                continue;
            }

            var text = Collapse(anchor.TextContent);
            if (text.Length == 0)
            {
                text = Collapse(anchor.GetAttribute("title") ?? anchor.GetAttribute("aria-label") ?? string.Empty);
            }

            links.Add(new PageLink(text.Length == 0 ? url.AbsoluteUri : text, url));
        }

        return links;
    }

    /// <summary>Resolves <paramref name="href"/> against <paramref name="baseUrl"/>; only http and https count.</summary>
    public static bool TryAbsolute(string? href, Uri baseUrl, out Uri url)
    {
        ArgumentNullException.ThrowIfNull(baseUrl);
        url = baseUrl;
        var value = href?.Trim();
        if (string.IsNullOrEmpty(value) || value.StartsWith('#'))
        {
            return false;
        }

        if (!Uri.TryCreate(baseUrl, value, out var resolved) || (resolved.Scheme != Uri.UriSchemeHttp && resolved.Scheme != Uri.UriSchemeHttps))
        {
            return false;
        }

        url = resolved;
        return true;
    }

    private static ReverseMarkdown.Converter CreateConverter()
    {
        var config = new ReverseMarkdown.Config { GithubFlavored = true };
        config.Tags.Unknown = ReverseMarkdown.Config.UnknownTagsOption.Bypass;
        config.Formatting.RemoveComments = true;
        config.Formatting.OutputLineEnding = "\n";
        config.Links.SmartHref = true;
        return new ReverseMarkdown.Converter(config);
    }

    private static IElement Prepare(string html, Uri baseUrl)
    {
        ArgumentNullException.ThrowIfNull(html);
        ArgumentNullException.ThrowIfNull(baseUrl);
        var document = new HtmlParser().ParseDocument("<!DOCTYPE html><html><body>" + html + "</body></html>");
        var body = document.Body!;
        foreach (var element in body.QuerySelectorAll(string.Join(',', Dropped)).ToList())
        {
            element.Remove();
        }

        foreach (var anchor in body.QuerySelectorAll("a[href]"))
        {
            if (TryAbsolute(anchor.GetAttribute("href"), baseUrl, out var url))
            {
                anchor.SetAttribute("href", url.AbsoluteUri);
            }
            else if (anchor.GetAttribute("href")?.Trim().StartsWith('#') != true)
            {
                anchor.RemoveAttribute("href"); // javascript:, mailto: and the like are not useful to a client
            }
        }

        foreach (var image in body.QuerySelectorAll("img[src]"))
        {
            if (TryAbsolute(image.GetAttribute("src"), baseUrl, out var url))
            {
                image.SetAttribute("src", url.AbsoluteUri);
            }
            else
            {
                image.RemoveAttribute("src");
            }
        }

        return body;
    }

    private static void AppendText(INode node, StringBuilder text)
    {
        foreach (var child in node.ChildNodes)
        {
            switch (child)
            {
                case IText t:
                    text.Append(Collapse(t.Data, keepEdges: true));
                    break;
                case IElement e when string.Equals(e.LocalName, "pre", StringComparison.OrdinalIgnoreCase):
                    text.Append('\n').Append(e.TextContent).Append('\n');
                    break;
                case IElement e:
                    var block = Blocks.Contains(e.LocalName);
                    if (block)
                    {
                        text.Append('\n');
                    }
                    else if (e.LocalName is "td" or "th")
                    {
                        text.Append('\t');
                    }

                    AppendText(e, text);
                    if (block)
                    {
                        text.Append('\n');
                    }

                    break;
            }
        }
    }

    private static string Collapse(string value, bool keepEdges = false)
    {
        var builder = new StringBuilder(value.Length);
        var space = false;
        foreach (var c in value)
        {
            if (char.IsWhiteSpace(c))
            {
                space = true;
                continue;
            }

            if (space && (builder.Length > 0 || keepEdges))
            {
                builder.Append(' ');
            }

            space = false;
            builder.Append(c);
        }

        if (space && keepEdges && builder.Length > 0)
        {
            builder.Append(' ');
        }

        return builder.ToString();
    }

    /// <summary>Trims the end of every line and keeps at most one empty line in a row.</summary>
    private static string Tidy(string text, bool trimStart = false)
    {
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var result = new StringBuilder();
        var empty = 0;
        foreach (var raw in lines)
        {
            var line = trimStart ? raw.Trim() : raw.TrimEnd();
            if (line.Trim().Length == 0)
            {
                empty++;
                continue;
            }

            if (result.Length > 0)
            {
                result.Append(empty > 0 ? "\n\n" : "\n");
            }

            empty = 0;
            result.Append(line); // in Markdown leading spaces stay: they carry list nesting and code blocks
        }

        return result.ToString();
    }
}
