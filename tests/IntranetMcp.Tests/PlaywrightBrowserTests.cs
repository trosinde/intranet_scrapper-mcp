using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using IntranetMcp.Browser;
using IntranetMcp.Core;
using IntranetMcp.Core.Browsing;
using IntranetMcp.Core.Configuration;

namespace IntranetMcp.Tests;

/// <summary>Helpers of the Playwright adapter that need no browser.</summary>
public sealed class PlaywrightBrowserUnitTests
{
    [Fact]
    public void Launch_options_use_the_channel_headless_and_the_windows_sign_in_list()
    {
        var settings = new BrowserSettings { WindowsSignInFor = ["*.example.local", "wiki.example.local"] };

        var work = PlaywrightBrowser.LaunchOptions(EdgeBrowser.Channel, settings, signIn: false);
        var signIn = PlaywrightBrowser.LaunchOptions(EdgeBrowser.Channel, settings, signIn: true);

        Assert.Equal("msedge", work.Channel);
        Assert.True(work.Headless);
        Assert.False(signIn.Headless);
        Assert.Equal(["--disable-http2", "--auth-server-allowlist=*.example.local,wiki.example.local"], work.Args);
        Assert.Equal(Microsoft.Playwright.ServiceWorkerPolicy.Block, work.ServiceWorkers);
        Assert.False(work.AcceptDownloads);
        Assert.Equal(1280, work.ViewportSize!.Width);
        Assert.Equal(["--disable-http2"], PlaywrightBrowser.LaunchOptions(EdgeBrowser.Channel, new BrowserSettings(), false).Args);
        Assert.False(PlaywrightBrowser.LaunchOptions(EdgeBrowser.Channel, new BrowserSettings { ShowBrowser = true }, false).Headless);
    }

    [Fact]
    public void Missing_edge_is_recognized_by_the_playwright_message()
    {
        Assert.True(PlaywrightBrowser.IsNotInstalled("Chromium distribution 'msedge' is not found at C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe"));
        Assert.False(PlaywrightBrowser.IsNotInstalled("Browser closed."));
    }

    [Theory]
    [InlineData("net::ERR_NAME_NOT_RESOLVED at https://wiki.example.local/", ErrorCodes.NavigationFailed, "Could not open wiki.example.local: net::ERR_NAME_NOT_RESOLVED.")]
    [InlineData("net::ERR_TOO_MANY_REDIRECTS", ErrorCodes.NavigationFailed, "Too many redirects for wiki.example.local.")]
    [InlineData("net::ERR_INVALID_AUTH_CREDENTIALS at https://wiki.example.local/", ErrorCodes.SignInNeeded, "wiki.example.local asks for your Windows sign-in, but Edge does not send it to this site. Check \"Windows sign-in for\" on the page Browser of Intranet MCP Manager.")]
    [InlineData("Download is starting", ErrorCodes.UnsupportedContent, "wiki.example.local/a is a file, not a page. Use intranet_read_document.")]
    [InlineData("Target page, context or browser has been closed", ErrorCodes.NavigationFailed, "The browser closed during the call.")]
    [InlineData("something else", ErrorCodes.NavigationFailed, "Could not open wiki.example.local.")]
    public void Playwright_errors_become_tool_errors(string message, string code, string expected)
    {
        var error = PlaywrightBrowser.Translate(message, new Uri("https://wiki.example.local/a"));

        Assert.Equal(code, error.Code);
        Assert.Equal(expected, error.Message);
    }

    [Theory]
    [InlineData("text/html", true)]
    [InlineData("application/xhtml+xml", true)]
    [InlineData("text/plain", true)]
    [InlineData("", true)]
    [InlineData("application/pdf", false)]
    [InlineData("application/octet-stream", false)]
    public void Pages_are_html_xml_or_text(string type, bool page) => Assert.Equal(page, PlaywrightBrowser.IsPageType(type));

    [Theory]
    [InlineData("text/html; charset=utf-8", "text/html")]
    [InlineData(" Application/PDF ", "application/pdf")]
    [InlineData(null, "")]
    public void Media_type_without_parameters(string? header, string expected) => Assert.Equal(expected, NavigationTab.MediaType(header));

    [Theory]
    [InlineData("attachment; filename=\"Report Q1.docx\"", "https://wiki.example.local/download?id=1", "Report Q1.docx")]
    [InlineData("attachment; filename*=UTF-8''Gr%C3%BC%C3%9Fe.pdf", "https://wiki.example.local/x", "Grüße.pdf")]
    [InlineData(null, "https://wiki.example.local/docs/Plan%20B.xlsx", "Plan B.xlsx")]
    [InlineData(null, "https://wiki.example.local/", null)]
    public void File_name_from_header_or_path(string? header, string url, string? expected) =>
        Assert.Equal(expected, NavigationTab.FileName(header, new Uri(url)));
}

/// <summary>
/// The <see cref="BrowserContract"/> against a real Microsoft Edge (category Browser, local only). The channel can be
/// changed with INTRANETMCP_TEST_BROWSER_CHANNEL, for example "chrome" on a machine without Edge.
/// </summary>
[Trait("Category", "Browser")]
public sealed class PlaywrightBrowserContractTests : BrowserContract, IAsyncDisposable
{
    private readonly List<LocalWeb> _webs = [];

    protected override IContractWeb CreateWeb()
    {
        var web = new LocalWeb();
        _webs.Add(web);
        return web;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var web in _webs)
        {
            await web.DisposeAsync();
        }
    }
}

/// <summary>Behaviour of the Playwright adapter beyond the contract (category Browser, local only).</summary>
[Trait("Category", "Browser")]
public sealed class PlaywrightBrowserTests : IAsyncLifetime
{
    private readonly LocalWeb _web = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public ValueTask DisposeAsync() => _web.DisposeAsync();

    [Fact]
    public async Task Sub_resources_and_frames_are_not_checked()
    {
        _web.AddPage("/frame", "Frame", "<p>inner</p>");
        _web.Server.Add("/pic.png", 200, "image/png", Fake.FakeBrowser.Png);
        _web.AddPage("/p", "P", "<main><p>Text of the page that is long enough to count.</p><img src=\"/pic.png\"><iframe src=\"/frame\"></iframe></main>");
        var guard = new RecordingGuard();

        await _web.Browser.OpenAsync(_web.Url("/p"), new OpenOptions(), guard, Ct);

        Assert.Equal(_web.Url("/p"), Assert.Single(guard.Hops).Url);
        await Wait.UntilAsync(() => _web.SentPaths.Contains("/frame") && _web.SentPaths.Contains("/pic.png"), "sub-resources loaded");
    }

    [Fact]
    public async Task Main_content_without_navigation_and_scripts()
    {
        _web.AddPage("/m", "M", "<nav>Menu entries</nav><header>Site header</header><main><h1>Title</h1><p>The main text of this page, long enough.</p><script>var secret = 1;</script></main><footer>Footer</footer>");

        var page = await _web.Browser.OpenAsync(_web.Url("/m"), new OpenOptions(), new RecordingGuard(), Ct);

        Assert.Contains("The main text", page.ContentHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("Menu entries", page.ContentHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("Footer", page.ContentHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", page.ContentHtml, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Body_without_landmarks_drops_header_and_footer()
    {
        _web.AddPage("/b", "B", "<header>Site header</header><div>Body text</div><footer>Footer</footer>");

        var page = await _web.Browser.OpenAsync(_web.Url("/b"), new OpenOptions(), new RecordingGuard(), Ct);

        Assert.Contains("Body text", page.ContentHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("Site header", page.ContentHtml, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Content_rendered_by_script_is_read_after_wait_for_selector()
    {
        _web.AddPage("/spa", "SPA", "<div id=\"app\"></div><script>setTimeout(() => { document.getElementById('app').innerHTML = '<p id=\"done\">Rendered later</p>'; }, 300);</script>");

        var page = await _web.Browser.OpenAsync(_web.Url("/spa"), new OpenOptions(WaitForSelector: "#done"), new RecordingGuard(), Ct);

        Assert.Contains("Rendered later", page.ContentHtml, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Invalid_selector_is_an_invalid_argument()
    {
        _web.AddPage("/s", "S", "<p>s</p>");

        var error = await Assert.ThrowsAsync<IntranetMcpException>(() =>
            _web.Browser.OpenAsync(_web.Url("/s"), new OpenOptions(Selector: "##"), new RecordingGuard(), Ct));

        Assert.Equal(ErrorCodes.InvalidArgument, error.Code);
    }

    [Fact]
    public async Task Windows_sign_in_that_edge_holds_back_is_sign_in_needed()
    {
        // The list is not empty and lacks the test server, so Edge sends nothing, whatever the zone of 127.0.0.1 is.
        _web.Settings.WindowsSignInFor = ["wiki.example.local"];
        _web.Server.Add("/n", 401, "text/html", "<p>401</p>"u8.ToArray(), headers: new() { ["WWW-Authenticate"] = "Negotiate" });

        var page = await Assert.ThrowsAsync<IntranetMcpException>(() =>
            _web.Browser.OpenAsync(_web.Url("/n"), new OpenOptions(), new RecordingGuard(), Ct));
        var file = await Assert.ThrowsAsync<IntranetMcpException>(() =>
            _web.Browser.DownloadAsync(_web.Url("/n"), BrowserErrors.MaxDocumentBytes, new RecordingGuard(), Ct));

        Assert.Equal(ErrorCodes.SignInNeeded, page.Code);
        Assert.Equal(ErrorCodes.SignInNeeded, file.Code);
    }

    [Fact]
    public async Task Slow_page_times_out_and_the_tab_is_closed()
    {
        _web.Settings.PageTimeoutSeconds = 5;
        _web.Server.Add("/slow", 200, "text/html", "<p>late</p>"u8.ToArray(), delay: TimeSpan.FromSeconds(20));

        var started = DateTime.UtcNow;
        var error = await Assert.ThrowsAsync<IntranetMcpException>(() =>
            _web.Browser.OpenAsync(_web.Url("/slow"), new OpenOptions(), new RecordingGuard(), Ct));

        Assert.Equal(ErrorCodes.PageTimeout, error.Code);
        Assert.InRange(DateTime.UtcNow - started, TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(15));
    }

    [Fact]
    public async Task Waiting_for_an_approval_does_not_count_as_load_time()
    {
        _web.Settings.PageTimeoutSeconds = 5;
        _web.AddPage("/a", "A", "<p>approved</p>");
        var guard = new SlowGuard(TimeSpan.FromSeconds(7));

        var page = await _web.Browser.OpenAsync(_web.Url("/a"), new OpenOptions(), guard, Ct);

        Assert.Equal("A", page.Title);
    }

    [Fact]
    public async Task A_file_is_not_a_page()
    {
        _web.AddFile("/docs/plan.pdf", RealDocuments.Pdf("Plan"), "application/pdf");

        var error = await Assert.ThrowsAsync<IntranetMcpException>(() =>
            _web.Browser.OpenAsync(_web.Url("/docs/plan.pdf"), new OpenOptions(), new RecordingGuard(), Ct));

        Assert.Equal(ErrorCodes.UnsupportedContent, error.Code);
        Assert.EndsWith("not a page. Use intranet_read_document.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Attachment_download_after_a_checked_redirect()
    {
        var docx = RealDocuments.Docx(["Lab handbook"], []);
        _web.Server.Add("/download", 200, "application/octet-stream", docx, headers: new() { ["Content-Disposition"] = "attachment; filename=\"handbook.docx\"" });
        _web.AddRedirect("/get", _web.Url("/download"));
        var guard = new RecordingGuard();

        var file = await _web.Browser.DownloadAsync(_web.Url("/get"), BrowserErrors.MaxDocumentBytes, guard, Ct);

        Assert.Equal(docx, file.Content.ToArray());
        Assert.Equal("handbook.docx", file.FileName);
        Assert.Equal(_web.Url("/download"), file.FinalUrl);
        Assert.Equal(200, file.Status);
        Assert.Equal(2, guard.Hops.Count);
        Assert.Equal(_web.Url("/get"), guard.Hops[1].From);
    }

    [Fact]
    public async Task Full_page_screenshot_is_cut_at_the_height()
    {
        _web.AddPage("/tall", "Tall", "<div style=\"height:3000px\">tall</div>");

        var shot = await _web.Browser.ScreenshotAsync(_web.Url("/tall"), fullPage: true, maxHeight: 1000, new RecordingGuard(), Ct);
        var view = await _web.Browser.ScreenshotAsync(_web.Url("/tall"), fullPage: false, maxHeight: 4000, new RecordingGuard(), Ct);

        Assert.Equal(1000, shot.Height);
        Assert.True(shot.PageHeight >= 3000);
        Assert.Equal(EdgeBrowser.ViewportHeight, view.Height);
    }

    [Fact]
    public async Task At_most_max_tabs_load_at_once()
    {
        _web.Settings.MaxTabs = 1;
        for (var i = 0; i < 3; i++)
        {
            _web.Server.Add($"/t{i}", 200, "text/html", Encoding.UTF8.GetBytes($"<title>T{i}</title><p>t</p>"), delay: TimeSpan.FromMilliseconds(400));
        }

        await Task.WhenAll(Enumerable.Range(0, 3).Select(i => _web.Browser.OpenAsync(_web.Url($"/t{i}"), new OpenOptions(), new RecordingGuard(), Ct)));

        Assert.Equal(1, _web.Server.MaxConcurrent);
    }

    [Fact]
    public async Task Idle_browser_closes_and_starts_again()
    {
        _web.AddPage("/i", "I", "<p>i</p>");
        await _web.Browser.OpenAsync(_web.Url("/i"), new OpenOptions(), new RecordingGuard(), Ct);
        Assert.Equal(BrowserState.Running, _web.Browser.Status.State);

        _web.Time.Advance(TimeSpan.FromMinutes(_web.Settings.IdleCloseMinutes));
        await Wait.UntilAsync(() => _web.Browser.Status.State == BrowserState.Idle, "browser closed");
        var again = await _web.Browser.OpenAsync(_web.Url("/i"), new OpenOptions(), new RecordingGuard(), Ct);

        Assert.Equal("I", again.Title);
    }

    [Fact]
    public async Task Clear_profile_deletes_the_folder()
    {
        _web.AddPage("/c", "C", "<p>c</p>");
        await _web.Browser.OpenAsync(_web.Url("/c"), new OpenOptions(), new RecordingGuard(), Ct);
        Assert.True(Directory.Exists(_web.ProfileDirectory));

        await _web.Browser.ClearProfileAsync(Ct);

        Assert.False(Directory.Exists(_web.ProfileDirectory));
        Assert.Equal(BrowserState.Idle, _web.Browser.Status.State);
    }

    [Fact]
    public async Task Calls_wait_for_the_sign_in_window()
    {
        _web.Settings.ShowBrowser = false;
        _web.AddPage("/w", "W", "<p>w</p>");
        if (Environment.GetEnvironmentVariable("DISPLAY") is null && !OperatingSystem.IsWindows())
        {
            Assert.Skip("The sign-in window needs a display.");
        }

        await _web.Browser.SignInAsync(_web.Url("/w"), Ct);
        Assert.True(_web.Browser.IsSignInOpen);
        Assert.Equal(BrowserState.SigningIn, _web.Browser.Status.State);

        var call = _web.Browser.OpenAsync(_web.Url("/w"), new OpenOptions(), new RecordingGuard(), Ct);
        await Task.Delay(500, Ct);
        Assert.False(call.IsCompleted);
        await _web.Browser.FinishSignInAsync();

        Assert.Equal("W", (await call).Title);
        Assert.False(_web.Browser.IsSignInOpen);
    }

    private sealed class SlowGuard(TimeSpan delay) : INavigationGuard
    {
        public async Task<HopVerdict> CheckHopAsync(Uri url, Uri? redirectFrom, CancellationToken cancellationToken)
        {
            await Task.Delay(delay, cancellationToken);
            return HopVerdict.Continue;
        }
    }
}

/// <summary>A local HTTP server and a <see cref="PlaywrightBrowser"/> with a throwaway profile.</summary>
internal sealed class LocalWeb : IContractWeb, IAsyncDisposable
{
    private readonly TempDir _dir = new();
    private readonly PlaywrightBrowser _browser;

    public LocalWeb()
    {
        var channel = Environment.GetEnvironmentVariable("INTRANETMCP_TEST_BROWSER_CHANNEL") is { Length: > 0 } c ? c : EdgeBrowser.Channel;
        _browser = new PlaywrightBrowser(new PlaywrightBrowserOptions(ProfileDirectory, () => Settings, channel) { Time = Time });
    }

    public TestServer Server { get; } = new();

    public BrowserSettings Settings { get; } = new();

    public ManualTime Time { get; } = new();

    public string ProfileDirectory => _dir.File("browser-profile");

    public PlaywrightBrowser Browser => _browser;

    IBrowser IContractWeb.Browser => _browser;

    public IReadOnlyList<string> SentPaths => Server.Paths;

    public Uri Url(string path) => new(Server.Root, path);

    public void AddPage(string path, string title, string mainHtml, string? partSelector = null, string? partHtml = null) =>
        Server.Add(path, 200, "text/html; charset=utf-8", Encoding.UTF8.GetBytes($"<!DOCTYPE html><html><head><title>{title}</title></head><body>{mainHtml}</body></html>"));

    public void AddRedirect(string path, Uri target) =>
        Server.Add(path, 302, "text/html", [], headers: new() { ["Location"] = target.AbsoluteUri });

    public void AddStatus(string path, int status) =>
        Server.Add(path, status, "text/html", Encoding.UTF8.GetBytes($"<title>{status}</title><p>status {status}</p>"));

    public void AddFile(string path, byte[] content, string contentType) => Server.Add(path, 200, contentType, content);

    public async ValueTask DisposeAsync()
    {
        await _browser.DisposeAsync();
        Server.Dispose();
        _dir.Dispose();
    }
}

/// <summary>Minimal HTTP server on 127.0.0.1 that records the paths it was asked for.</summary>
internal sealed class TestServer : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly ConcurrentDictionary<string, Response> _responses = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<string> _paths = new();
    private readonly CancellationTokenSource _stop = new();
    private int _current;
    private int _max;

    public TestServer()
    {
        var port = FreePort();
        Root = new Uri($"http://127.0.0.1:{port}/");
        _listener.Prefixes.Add(Root.AbsoluteUri);
        _listener.Start();
        _ = Task.Run(LoopAsync);
    }

    public Uri Root { get; }

    public IReadOnlyList<string> Paths => [.. _paths];

    public int MaxConcurrent => Volatile.Read(ref _max);

    public void Add(string path, int status, string contentType, byte[] body, TimeSpan delay = default, Dictionary<string, string>? headers = null) =>
        _responses[path] = new Response(status, contentType, body, delay, headers ?? []);

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Close();
        _stop.Dispose();
    }

    private async Task LoopAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException or InvalidOperationException)
            {
                return;
            }

            _ = Task.Run(() => AnswerAsync(context));
        }
    }

    private async Task AnswerAsync(HttpListenerContext context)
    {
        var path = context.Request.Url!.AbsolutePath;
        if (path != "/favicon.ico")
        {
            _paths.Enqueue(path);
        }

        var now = Interlocked.Increment(ref _current);
        int seen;
        while ((seen = Volatile.Read(ref _max)) < now && Interlocked.CompareExchange(ref _max, now, seen) != seen)
        {
        }

        try
        {
            var response = _responses.GetValueOrDefault(path) ?? new Response(404, "text/html", "<title>Not Found</title>"u8.ToArray(), default, []);
            if (response.Delay > TimeSpan.Zero)
            {
                await Task.Delay(response.Delay, _stop.Token);
            }

            context.Response.StatusCode = response.Status;
            context.Response.ContentType = response.ContentType;
            foreach (var (name, value) in response.Headers)
            {
                context.Response.Headers[name] = value;
            }

            context.Response.ContentLength64 = response.Body.Length;
            await context.Response.OutputStream.WriteAsync(response.Body);
            context.Response.Close();
        }
        catch (Exception e) when (e is HttpListenerException or ObjectDisposedException or OperationCanceledException or InvalidOperationException)
        {
            // Client went away or server stopped.
        }
        finally
        {
            Interlocked.Decrement(ref _current);
        }
    }

    private static int FreePort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }

    private sealed record Response(int Status, string ContentType, byte[] Body, TimeSpan Delay, Dictionary<string, string> Headers);
}
