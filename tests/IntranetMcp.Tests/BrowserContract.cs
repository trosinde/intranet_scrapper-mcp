using IntranetMcp.Core;
using IntranetMcp.Core.Browsing;
using IntranetMcp.Fake;

namespace IntranetMcp.Tests;

/// <summary>A small web the contract tests put pages into; one host, paths relative to <see cref="Url"/>.</summary>
public interface IContractWeb
{
    IBrowser Browser { get; }

    /// <summary>Paths whose request reached the web, in order.</summary>
    IReadOnlyList<string> SentPaths { get; }

    Uri Url(string path);

    void AddPage(string path, string title, string mainHtml, string? partSelector = null, string? partHtml = null);

    void AddRedirect(string path, Uri target);

    void AddStatus(string path, int status);

    void AddFile(string path, byte[] content, string contentType);
}

/// <summary>Guard that records hops and refuses the URLs in <see cref="Refuse"/>.</summary>
public sealed class RecordingGuard : INavigationGuard
{
    public HashSet<string> Refuse { get; } = new(StringComparer.OrdinalIgnoreCase);

    public List<(Uri Url, Uri? From)> Hops { get; } = [];

    public Task<HopVerdict> CheckHopAsync(Uri url, Uri? redirectFrom, CancellationToken cancellationToken)
    {
        Hops.Add((url, redirectFrom));
        return Task.FromResult(Refuse.Contains(url.Host)
            ? new HopVerdict(false, ErrorCodes.Blocked, $"Blocked: redirect to {url.Host}")
            : HopVerdict.Continue);
    }
}

/// <summary>
/// The <see cref="IBrowser"/> contract (architecture spec: contract tests). Runs against the fake here and against
/// Playwright with a real Edge in the Browser test category.
/// </summary>
public abstract class BrowserContract
{
    protected abstract IContractWeb CreateWeb();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Opens_a_page_and_returns_its_main_content()
    {
        var web = CreateWeb();
        web.AddPage("/display/LAB/Home", "Home", "<h1>Lab</h1><p>Hello</p>");
        var guard = new RecordingGuard();

        var page = await web.Browser.OpenAsync(web.Url("/display/LAB/Home"), new OpenOptions(), guard, Ct);

        Assert.Equal("Home", page.Title);
        Assert.Equal(web.Url("/display/LAB/Home"), page.FinalUrl);
        Assert.Equal(200, page.Status);
        Assert.Contains("Hello", page.ContentHtml, StringComparison.Ordinal);
        Assert.Equal(web.Url("/display/LAB/Home"), Assert.Single(guard.Hops).Url);
    }

    [Fact]
    public async Task Every_redirect_hop_is_checked_before_it_is_sent()
    {
        var web = CreateWeb();
        web.AddRedirect("/go", web.Url("/target"));
        web.AddPage("/target", "Target", "<p>t</p>");
        var guard = new RecordingGuard();

        var page = await web.Browser.OpenAsync(web.Url("/go"), new OpenOptions(), guard, Ct);

        Assert.Equal(web.Url("/target"), page.FinalUrl);
        Assert.Equal([(web.Url("/go"), (Uri?)null), (web.Url("/target"), web.Url("/go"))], guard.Hops);
        Assert.Equal(["/go", "/target"], web.SentPaths);
    }

    [Fact]
    public async Task Refused_hop_aborts_and_nothing_is_sent_to_it()
    {
        var web = CreateWeb();
        var blocked = new Uri("https://hr.example.local/salaries");
        web.AddRedirect("/go", blocked);
        var guard = new RecordingGuard { Refuse = { "hr.example.local" } };

        var error = await Assert.ThrowsAsync<IntranetMcpException>(() => web.Browser.OpenAsync(web.Url("/go"), new OpenOptions(), guard, Ct));

        Assert.Equal(ErrorCodes.Blocked, error.Code);
        Assert.Equal("Blocked: redirect to hr.example.local", error.Message);
        Assert.Equal(["/go"], web.SentPaths);
    }

    [Fact]
    public async Task Refused_first_hop_sends_nothing()
    {
        var web = CreateWeb();
        web.AddPage("/a", "A", "<p>a</p>");
        var guard = new RecordingGuard { Refuse = { web.Url("/").Host } };

        await Assert.ThrowsAsync<IntranetMcpException>(() => web.Browser.OpenAsync(web.Url("/a"), new OpenOptions(), guard, Ct));

        Assert.Empty(web.SentPaths);
    }

    [Fact]
    public async Task Selector_returns_that_part_and_a_missing_selector_fails()
    {
        var web = CreateWeb();
        web.AddPage("/p", "P", "<div id=\"main\">Main</div><div id=\"side\">Side</div>", "#side", "<div id=\"side\">Side</div>");

        var part = await web.Browser.OpenAsync(web.Url("/p"), new OpenOptions(Selector: "#side"), new RecordingGuard(), Ct);
        var error = await Assert.ThrowsAsync<IntranetMcpException>(() =>
            web.Browser.OpenAsync(web.Url("/p"), new OpenOptions(Selector: "#nothing"), new RecordingGuard(), Ct));

        Assert.Contains("Side", part.ContentHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("Main", part.ContentHtml, StringComparison.Ordinal);
        Assert.Equal("Selector '#nothing' not found on the page", error.Message);
        Assert.Equal(ErrorCodes.InvalidArgument, error.Code);
    }

    [Fact]
    public async Task Http_errors_are_reported_with_their_status()
    {
        var web = CreateWeb();
        web.AddStatus("/gone", 404);

        var page = await web.Browser.OpenAsync(web.Url("/gone"), new OpenOptions(), new RecordingGuard(), Ct);

        Assert.Equal(404, page.Status);
    }

    [Fact]
    public async Task Files_download_into_memory_with_the_limit()
    {
        var web = CreateWeb();
        var pdf = FakeDocuments.Pdf("Quarterly report");
        web.AddFile("/docs/report.pdf", pdf, "application/pdf");

        var file = await web.Browser.DownloadAsync(web.Url("/docs/report.pdf"), 1024, new RecordingGuard(), Ct);
        var error = await Assert.ThrowsAsync<IntranetMcpException>(() =>
            web.Browser.DownloadAsync(web.Url("/docs/report.pdf"), 10, new RecordingGuard(), Ct));

        Assert.Equal(pdf, file.Content.ToArray());
        Assert.Equal("application/pdf", file.ContentType);
        Assert.Equal(ErrorCodes.UnsupportedContent, error.Code);
    }

    [Fact]
    public async Task Screenshot_is_a_png_within_the_height()
    {
        var web = CreateWeb();
        web.AddPage("/s", "S", "<p>s</p>");

        var shot = await web.Browser.ScreenshotAsync(web.Url("/s"), fullPage: true, maxHeight: 4000, new RecordingGuard(), Ct);

        Assert.True(shot.Png.Span.StartsWith(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' }));
        Assert.InRange(shot.Height, 1, 4000);
        Assert.Equal("S", shot.Title);
    }
}

/// <summary>The contract against the in-memory fake.</summary>
public sealed class FakeBrowserContractTests : BrowserContract
{
    protected override IContractWeb CreateWeb() => new FakeWeb();

    private sealed class FakeWeb : IContractWeb
    {
        private static readonly Uri Root = new("https://wiki.example.local/");
        private readonly FakeBrowser _browser = new();

        public IBrowser Browser => _browser;

        public IReadOnlyList<string> SentPaths => [.. _browser.Requests.Where(r => r.Host == Root.Host).Select(r => r.AbsolutePath)];

        public Uri Url(string path) => new(Root, path);

        public void AddPage(string path, string title, string mainHtml, string? partSelector = null, string? partHtml = null) =>
            _browser.Add(Url(path).AbsoluteUri, new FakePage(title, mainHtml,
                Parts: partSelector is null ? null : new Dictionary<string, string> { [partSelector] = partHtml ?? string.Empty }));

        public void AddRedirect(string path, Uri target) => _browser.AddRedirect(Url(path).AbsoluteUri, target.AbsoluteUri);

        public void AddStatus(string path, int status) => _browser.Add(Url(path).AbsoluteUri, new FakePage("Status", "<p>status</p>", status));

        public void AddFile(string path, byte[] content, string contentType) =>
            _browser.Add(Url(path).AbsoluteUri, new FakePage(Document: content, ContentType: contentType, FileName: System.IO.Path.GetFileName(path)));
    }
}
