namespace IntranetMcp.Browser;

/// <summary>
/// The only script the adapter runs in a page (read only, never client-provided): finds the main content and returns
/// its HTML. Markdown, text and links are made in Core (<c>HtmlContent</c>).
/// </summary>
internal static class ContentScript
{
    /// <summary>
    /// Argument: the CSS selector or null. Result: null if the selector matches nothing, else <c>{ title, html }</c>.
    /// Without a selector the first landmark with real text wins (main, Confluence, SharePoint, MediaWiki, article),
    /// else the body without navigation, header and footer.
    /// </summary>
    public const string Extract = """
        (selector) => {
          const landmarks = ['main', '[role="main"]', '#main-content', '.wiki-content', '[data-automation-id="CanvasZone"]',
            '#mw-content-text', 'article', '#content'];
          let root = null;
          if (selector) {
            root = document.querySelector(selector);
            if (!root) return null;
          } else {
            for (const l of landmarks) {
              const el = document.querySelector(l);
              if (el && (el.innerText || '').trim().length >= 40) { root = el; break; }
            }
            root = root || document.body || document.documentElement;
          }
          const clone = root.cloneNode(true);
          const drop = ['script', 'style', 'noscript', 'template', 'iframe', 'object', 'embed', 'canvas', 'svg', 'link', 'meta'];
          if (!selector) {
            drop.push('nav', 'aside', '[role="navigation"]', '[role="search"]', '[aria-hidden="true"]');
            if (root === document.body || root === document.documentElement) {
              drop.push('header', 'footer', '[role="banner"]', '[role="contentinfo"]');
            }
          }
          clone.querySelectorAll(drop.join(',')).forEach(n => n.remove());
          return { title: document.title || '', html: clone.outerHTML };
        }
        """;

    /// <summary>Full height of the page in CSS pixels.</summary>
    public const string PageHeight =
        "() => Math.max(document.documentElement ? document.documentElement.scrollHeight : 0, document.body ? document.body.scrollHeight : 0)";
}
