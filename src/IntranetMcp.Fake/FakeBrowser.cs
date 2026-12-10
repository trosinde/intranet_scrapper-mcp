using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using IntranetMcp.Core;
using IntranetMcp.Core.Browsing;
using IntranetMcp.Core.Sites;

namespace IntranetMcp.Fake;

/// <summary>A page of the fake web.</summary>
/// <param name="Main">HTML of the main content (what the heuristics would find).</param>
/// <param name="Parts">HTML per CSS selector, for <c>selector</c> and <c>wait_for_selector</c>.</param>
/// <param name="RedirectTo">Answer with a redirect to this URL instead of a page.</param>
/// <param name="Document">Bytes of a file; the page is then a download.</param>
/// <param name="Hangs">Never finishes loading (page timeout).</param>
public sealed record FakePage(
    string Title = "",
    string Main = "",
    int Status = 200,
    string? StatusText = null,
    IReadOnlyDictionary<string, string>? Parts = null,
    string? RedirectTo = null,
    byte[]? Document = null,
    string ContentType = "text/html",
    string? FileName = null,
    int Height = 1200,
    bool Hangs = false);

/// <summary>
/// In-memory <see cref="IBrowser"/> for tests and screenshots (architecture spec). Follows the same contract as the
/// Playwright browser: every hop is checked before it is "sent", and <see cref="Requests"/> records what was sent.
/// </summary>
public sealed partial class FakeBrowser : IBrowser
{
    /// <summary>A 1×1 transparent PNG.</summary>
    public static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=");

    private const int MaxRedirects = 20;

    private readonly ConcurrentDictionary<string, FakePage> _pages = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentQueue<Uri> _requests = new();
    private int _open;
    private int _maxOpen;

    public BrowserStatus Status { get; set; } = new(BrowserState.Idle);

    /// <summary>How long a hanging page waits before PAGE_TIMEOUT.</summary>
    public TimeSpan PageTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>URLs whose request was sent, in order (after the guard allowed them).</summary>
    public IReadOnlyList<Uri> Requests => [.. _requests];

    /// <summary>Most tabs open at the same time.</summary>
    public int MaxConcurrentTabs => _maxOpen;

    /// <summary>Delay of every page load, to observe concurrency.</summary>
    public TimeSpan LoadDelay { get; set; }

    public FakeBrowser Add(string url, FakePage page)
    {
        _pages[Key(new Uri(url))] = page;
        return this;
    }

    public FakeBrowser AddPage(string url, string title, string main) => Add(url, new FakePage(title, main));

    public FakeBrowser AddRedirect(string from, string to) => Add(from, new FakePage(RedirectTo: to, Status: 302));

    public async Task<PageSnapshot> OpenAsync(Uri url, OpenOptions options, INavigationGuard guard, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        var (final, page) = await NavigateAsync(url, guard, cancellationToken).ConfigureAwait(false);
        try
        {
            if (page.Document is not null)
            {
                throw new IntranetMcpException(ErrorCodes.UnsupportedContent,
                    $"{HostNames.Display(final)}{final.AbsolutePath} is a file ({page.ContentType}), not a page. Use intranet_read_document.");
            }

            if (options.WaitForSelector is { } wait && !Has(page, wait))
            {
                throw BrowserErrors.PageTimeout(final, PageTimeout);
            }

            var html = page.Main;
            if (options.Selector is { } selector)
            {
                html = page.Parts?.GetValueOrDefault(selector) ?? throw BrowserErrors.SelectorNotFound(selector);
            }

            return new PageSnapshot(final, page.Status, page.StatusText, page.Title, html);
        }
        finally
        {
            Interlocked.Decrement(ref _open);
        }
    }

    public async Task<DownloadedFile> DownloadAsync(Uri url, long maxBytes, INavigationGuard guard, CancellationToken cancellationToken)
    {
        var (final, page) = await NavigateAsync(url, guard, cancellationToken).ConfigureAwait(false);
        Interlocked.Decrement(ref _open);
        var bytes = page.Document ?? System.Text.Encoding.UTF8.GetBytes(page.Main);
        if (bytes.LongLength > maxBytes)
        {
            throw BrowserErrors.TooLarge(maxBytes);
        }

        return new DownloadedFile(final, page.Status, page.ContentType, page.FileName, bytes);
    }

    public async Task<PageScreenshot> ScreenshotAsync(Uri url, bool fullPage, int maxHeight, INavigationGuard guard, CancellationToken cancellationToken)
    {
        var (final, page) = await NavigateAsync(url, guard, cancellationToken).ConfigureAwait(false);
        Interlocked.Decrement(ref _open);
        var height = fullPage ? Math.Min(page.Height, maxHeight) : Math.Min(page.Height, 800);
        return new PageScreenshot(final, page.Status, page.Title, Png, page.Height, height);
    }

    private async Task<(Uri Final, FakePage Page)> NavigateAsync(Uri url, INavigationGuard guard, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(guard);
        if (!Status.IsAvailable)
        {
            throw BrowserErrors.Unavailable(Status.Detail ?? "Microsoft Edge not found");
        }

        Status = new BrowserStatus(BrowserState.Running);
        var open = Interlocked.Increment(ref _open);
        InterlockedMax(ref _maxOpen, open);
        try
        {
            Uri? from = null;
            var current = url;
            for (var hop = 0; hop <= MaxRedirects; hop++)
            {
                var verdict = await guard.CheckHopAsync(current, from, cancellationToken).ConfigureAwait(false);
                if (!verdict.Proceed)
                {
                    throw verdict.ToException();
                }

                _requests.Enqueue(current);
                if (LoadDelay > TimeSpan.Zero)
                {
                    await Task.Delay(LoadDelay, cancellationToken).ConfigureAwait(false);
                }

                var page = _pages.GetValueOrDefault(Key(current)) ?? _pages.GetValueOrDefault(current.GetLeftPart(UriPartial.Path)) ?? new FakePage("Not found", "<p>Not found</p>", 404, "Not Found");
                if (page.Hangs)
                {
                    throw BrowserErrors.PageTimeout(current, PageTimeout);
                }

                if (page.RedirectTo is null)
                {
                    return (current, page);
                }

                from = current;
                current = new Uri(current, page.RedirectTo);
            }

            throw BrowserErrors.TooManyRedirects(url);
        }
        catch
        {
            Interlocked.Decrement(ref _open);
            throw;
        }
    }

    private static bool Has(FakePage page, string selector) =>
        page.Parts?.ContainsKey(selector) == true || IdSelector().Match(selector) is { Success: true } m && page.Main.Contains($"id=\"{m.Groups[1].Value}\"", StringComparison.Ordinal);

    private static string Key(Uri url) => url.GetLeftPart(UriPartial.Query);

    private static void InterlockedMax(ref int target, int value)
    {
        int current;
        while ((current = Volatile.Read(ref target)) < value && Interlocked.CompareExchange(ref target, value, current) != current)
        {
        }
    }

    [GeneratedRegex("^#([A-Za-z][\\w-]*)$")]
    private static partial Regex IdSelector();
}
