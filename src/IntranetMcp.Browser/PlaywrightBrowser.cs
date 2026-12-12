using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using IntranetMcp.Core;
using IntranetMcp.Core.Browsing;
using IntranetMcp.Core.Configuration;
using IntranetMcp.Core.Sites;
using Microsoft.Playwright;

namespace IntranetMcp.Browser;

/// <summary>
/// <see cref="IntranetMcp.Core.Browsing.IBrowser"/> with the installed Microsoft Edge through Playwright (design D2, browser-session spec): one
/// persistent profile, headless, started on the first call and closed after the idle time; a new tab per call, at most
/// <see cref="BrowserSettings.MaxTabs"/> at once; every main-frame hop checked by <see cref="NavigationTab"/>.
/// </summary>
public sealed partial class PlaywrightBrowser : IntranetMcp.Core.Browsing.IBrowser, IAsyncDisposable
{
    private static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(3);
    /// <summary>
    /// IIS accepts Kerberos and NTLM only over HTTP/1.1. Edge may send the ticket over a second HTTP/2 connection that
    /// is still open; the server resets it and Edge gives up with ERR_UNEXPECTED (decision 0012).
    /// </summary>
    private const string NoHttp2 = "--disable-http2";

    private static readonly TimeSpan LaunchTimeout = TimeSpan.FromSeconds(60);

    private readonly PlaywrightBrowserOptions _options;
    private readonly SemaphoreSlim _lifecycle = new(1, 1);
    private readonly Lock _gate = new();
    private IPlaywright? _playwright;
    private IBrowserContext? _context;
    private bool _visible;
    private TaskCompletionSource? _hold;
    private bool _holdIsSignIn;
    private SemaphoreSlim _tabs = new(4, 4);
    private int _tabsSize = 4;
    private int _active;
    private ITimer? _idleTimer;
    private BrowserStatus _status = new(BrowserState.Idle);

    public PlaywrightBrowser(PlaywrightBrowserOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
    }

    /// <summary>Raised on every change of <see cref="Status"/> (tray colour, Browser page).</summary>
    public event EventHandler<BrowserStatus>? StatusChanged;

    public BrowserStatus Status => _status;

    /// <summary>Calls with an open tab right now.</summary>
    public int OpenTabs => Volatile.Read(ref _active);

    /// <summary>True while the visible sign-in window is open.</summary>
    public bool IsSignInOpen
    {
        get
        {
            lock (_gate)
            {
                return _hold is not null && _holdIsSignIn;
            }
        }
    }

    public Task<PageSnapshot> OpenAsync(Uri url, OpenOptions options, INavigationGuard guard, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        return RunAsync(url, guard, 0, async call =>
        {
            CheckIsPage(call);
            await SettleAsync(call).ConfigureAwait(false);
            if (options.WaitForSelector is { } wait)
            {
                try
                {
                    await call.Page.WaitForSelectorAsync(wait, new() { State = WaitForSelectorState.Attached, Timeout = Ms(call.Remaining()) }).ConfigureAwait(false);
                }
                catch (TimeoutException)
                {
                    throw BrowserErrors.PageTimeout(call.FinalUrl, call.Timeout);
                }
                catch (PlaywrightException e) when (IsSelectorError(e))
                {
                    throw InvalidSelector(wait);
                }
            }

            JsonElement? result;
            try
            {
                result = await call.Page.EvaluateAsync<JsonElement?>(ContentScript.Extract, options.Selector).ConfigureAwait(false);
            }
            catch (PlaywrightException e) when (options.Selector is not null && IsSelectorError(e))
            {
                throw InvalidSelector(options.Selector);
            }

            if (result is not { ValueKind: JsonValueKind.Object } content)
            {
                throw BrowserErrors.SelectorNotFound(options.Selector ?? "body");
            }

            return new PageSnapshot(call.FinalUrl, call.Response?.Status ?? 0, call.Response?.StatusText,
                content.GetProperty("title").GetString() ?? string.Empty, content.GetProperty("html").GetString() ?? string.Empty);
        }, cancellationToken);
    }

    public Task<DownloadedFile> DownloadAsync(Uri url, long maxBytes, INavigationGuard guard, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxBytes, 1);
        return RunAsync(url, guard, maxBytes, call =>
        {
            var file = call.Tab.Captured ?? throw new IntranetMcpException(ErrorCodes.NavigationFailed,
                $"Could not download from {HostNames.Display(call.FinalUrl)}.");
            return Task.FromResult(new DownloadedFile(file.Url, file.Status, file.ContentType, file.FileName, file.Content));
        }, cancellationToken);
    }

    public Task<PageScreenshot> ScreenshotAsync(Uri url, bool fullPage, int maxHeight, INavigationGuard guard, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxHeight, 1);
        return RunAsync(url, guard, 0, async call =>
        {
            CheckIsPage(call);
            await SettleAsync(call).ConfigureAwait(false);
            var pageHeight = Math.Max(1, await call.Page.EvaluateAsync<int>(ContentScript.PageHeight).ConfigureAwait(false));
            var viewport = call.Page.ViewportSize ?? new PageViewportSizeResult { Width = EdgeBrowser.ViewportWidth, Height = EdgeBrowser.ViewportHeight };
            var height = Math.Max(1, Math.Min(fullPage ? pageHeight : viewport.Height, maxHeight));
            var png = await call.Page.ScreenshotAsync(new()
            {
                Type = ScreenshotType.Png,
                FullPage = fullPage,
                Clip = new Clip { X = 0, Y = 0, Width = viewport.Width, Height = height },
                Timeout = Ms(call.Remaining()),
            }).ConfigureAwait(false);
            var title = await call.Page.TitleAsync().ConfigureAwait(false);
            return new PageScreenshot(call.FinalUrl, call.Response?.Status ?? 0, title, png, pageHeight, height);
        }, cancellationToken);
    }

    /// <summary>
    /// "Sign in…": waits for running calls (at most the page timeout), closes the headless browser and opens the same
    /// profile visibly at <paramref name="startUrl"/>. Calls wait until <see cref="FinishSignInAsync"/> or the window closes.
    /// </summary>
    public async Task SignInAsync(Uri? startUrl, CancellationToken cancellationToken)
    {
        if (!BeginHold(signIn: true))
        {
            return;
        }

        try
        {
            var settings = _options.Settings();
            await DrainAsync(settings.PageTimeout, cancellationToken).ConfigureAwait(false);
            await _lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await CloseContextCoreAsync().ConfigureAwait(false);
                var context = await LaunchAsync(settings, signIn: true).ConfigureAwait(false);
                _visible = true;
                _context = context;
                SetStatus(BrowserState.SigningIn);
                var page = context.Pages.Count > 0 ? context.Pages[0] : await context.NewPageAsync().ConfigureAwait(false);
                if (startUrl is not null && (startUrl.Scheme == Uri.UriSchemeHttps || startUrl.Scheme == Uri.UriSchemeHttp))
                {
                    _ = page.GotoAsync(startUrl.AbsoluteUri, new() { Timeout = 0 }).ContinueWith(
                        t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
                }
            }
            finally
            {
                _lifecycle.Release();
            }
        }
        catch
        {
            EndHold(Status.State == BrowserState.Unavailable ? Status : new BrowserStatus(BrowserState.Idle));
            throw;
        }
    }

    /// <summary>"Done": closes the visible window; the next call starts headless with the new cookies.</summary>
    public async Task FinishSignInAsync()
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_visible)
            {
                await CloseContextCoreAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            _lifecycle.Release();
        }

        EndHold(new BrowserStatus(BrowserState.Idle), onlySignIn: true);
    }

    /// <summary>"Clear sign-ins and cookies": closes the browser and deletes the profile folder.</summary>
    /// <exception cref="IOException">The folder could not be deleted (Edge still running with it).</exception>
    public async Task ClearProfileAsync(CancellationToken cancellationToken)
    {
        if (!BeginHold(signIn: false))
        {
            throw new InvalidOperationException("Finish the sign-in first.");
        }

        try
        {
            await DrainAsync(_options.Settings().PageTimeout, cancellationToken).ConfigureAwait(false);
            await _lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await CloseContextCoreAsync().ConfigureAwait(false);
                await DeleteDirectoryAsync(_options.ProfileDirectory, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _lifecycle.Release();
            }
        }
        finally
        {
            EndHold(new BrowserStatus(BrowserState.Idle));
        }
    }

    /// <summary>Closes the browser now; the next call starts it again.</summary>
    public async Task CloseAsync()
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            await CloseContextCoreAsync().ConfigureAwait(false);
        }
        finally
        {
            _lifecycle.Release();
        }

        if (!IsSignInOpen && Status.State == BrowserState.Running)
        {
            SetStatus(BrowserState.Idle);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _idleTimer?.Dispose();
        await CloseAsync().ConfigureAwait(false);
        _playwright?.Dispose();
        _playwright = null;
    }

    internal static BrowserTypeLaunchPersistentContextOptions LaunchOptions(string channel, BrowserSettings settings, bool signIn) => new()
    {
        Channel = channel,
        Headless = !signIn && !settings.ShowBrowser,
        Args = settings.WindowsSignInFor.Count > 0
            ? [NoHttp2, $"--auth-server-allowlist={string.Join(',', settings.WindowsSignInFor)}"]
            : [NoHttp2],
        ServiceWorkers = ServiceWorkerPolicy.Block,
        AcceptDownloads = false,
        ViewportSize = signIn ? ViewportSize.NoViewport : new ViewportSize { Width = EdgeBrowser.ViewportWidth, Height = EdgeBrowser.ViewportHeight },
        Timeout = (float)LaunchTimeout.TotalMilliseconds,
    };

    /// <summary>Playwright says "Chromium distribution 'msedge' is not found at …" when the channel is not installed.</summary>
    internal static bool IsNotInstalled(string message) =>
        message.Contains("distribution", StringComparison.OrdinalIgnoreCase) && message.Contains("is not found", StringComparison.OrdinalIgnoreCase);

    internal static IntranetMcpException Translate(string message, Uri url)
    {
        if (message.Contains("ERR_TOO_MANY_REDIRECTS", StringComparison.Ordinal))
        {
            return BrowserErrors.TooManyRedirects(url);
        }

        // Edge has no sign-in it may send: the host is neither in the Windows intranet zone nor in the allowlist.
        if (message.Contains("ERR_INVALID_AUTH_CREDENTIALS", StringComparison.Ordinal))
        {
            return BrowserErrors.WindowsSignInNotSent(url);
        }

        if (message.Contains("Download is starting", StringComparison.Ordinal))
        {
            return NotAPage(url, null);
        }

        if (message.Contains("has been closed", StringComparison.Ordinal))
        {
            return new IntranetMcpException(ErrorCodes.NavigationFailed, "The browser closed during the call.");
        }

        var net = NetError().Match(message);
        return new IntranetMcpException(ErrorCodes.NavigationFailed,
            net.Success ? $"Could not open {HostNames.Display(url)}: {net.Value}." : $"Could not open {HostNames.Display(url)}.");
    }

    /// <summary>Documents and other files are read with intranet_read_document; pages are HTML, XML or text.</summary>
    internal static bool IsPageType(string mediaType) =>
        mediaType.Length == 0 || mediaType.StartsWith("text/", StringComparison.Ordinal) || mediaType.Contains("html", StringComparison.Ordinal)
        || mediaType.EndsWith("xml", StringComparison.Ordinal);

    private async Task<T> RunAsync<T>(Uri url, INavigationGuard guard, long captureLimit, Func<Call, Task<T>> afterLoad, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(guard);
        var settings = _options.Settings();
        var timeout = settings.PageTimeout;
        await WaitForHoldAsync(timeout, cancellationToken).ConfigureAwait(false);
        var tabs = TabGate(settings.MaxTabs);
        await tabs.WaitAsync(cancellationToken).ConfigureAwait(false);
        Interlocked.Increment(ref _active);
        _idleTimer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        IPage? page = null;
        try
        {
            var context = await EnsureContextAsync(settings, cancellationToken).ConfigureAwait(false);
            page = await context.NewPageAsync().ConfigureAwait(false);
            string? mainType = null;
            var mainFrame = page.MainFrame;
            page.Response += (_, r) =>
            {
                if (r.Frame == mainFrame && r.Request.IsNavigationRequest)
                {
                    mainType = NavigationTab.MediaType(r.Headers.GetValueOrDefault("content-type"));
                }
            };
            var tab = await NavigationTab.AttachAsync(context, page, guard, captureLimit, cancellationToken).ConfigureAwait(false);
            var started = Stopwatch.GetTimestamp();
            TimeSpan Remaining() => timeout - (Stopwatch.GetElapsedTime(started) - tab.GuardTime);
            var timedOut = false;
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var watchdog = WatchAsync(page, Remaining, () => timedOut = true, cancellationToken, stop.Token);
            try
            {
                IResponse? response = null;
                try
                {
                    response = await page.GotoAsync(url.AbsoluteUri, new() { Timeout = 0, WaitUntil = WaitUntilState.Load }).ConfigureAwait(false);
                }
                catch (PlaywrightException) when (captureLimit > 0 && tab.Captured is not null && tab.Refusal is null)
                {
                    // The main document was read into memory and its navigation aborted on purpose.
                }

                var final = captureLimit > 0 ? tab.Captured?.Url ?? url : new Uri(page.Url);
                return await afterLoad(new Call(page, tab, response, final, mainType ?? string.Empty, Remaining, timeout)).ConfigureAwait(false);
            }
            catch (Exception e) when (e is PlaywrightException or TimeoutException)
            {
                if (tab.Refusal is { } refusal)
                {
                    throw refusal;
                }

                if (timedOut || e is TimeoutException)
                {
                    throw BrowserErrors.PageTimeout(tab.LastHop ?? url, timeout);
                }

                cancellationToken.ThrowIfCancellationRequested();
                throw Translate(e.Message, tab.LastHop ?? url);
            }
            finally
            {
                await stop.CancelAsync().ConfigureAwait(false);
                await watchdog.ConfigureAwait(false);
            }
        }
        finally
        {
            if (page is not null)
            {
                await TryCloseAsync(page).ConfigureAwait(false);
            }

            tabs.Release();
            if (Interlocked.Decrement(ref _active) == 0)
            {
                ScheduleIdleClose();
            }
        }
    }

    /// <summary>Closes the tab when the load time (without guard waits) is used up or the client cancels.</summary>
    private static async Task WatchAsync(IPage page, Func<TimeSpan> remaining, Action onTimeout, CancellationToken call, CancellationToken stop)
    {
        try
        {
            while (true)
            {
                var left = remaining();
                if (left <= TimeSpan.Zero)
                {
                    onTimeout();
                    break;
                }

                await Task.Delay(left < TimeSpan.FromMilliseconds(250) ? left : TimeSpan.FromMilliseconds(250), stop).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            if (!call.IsCancellationRequested)
            {
                return;
            }
        }

        await TryCloseAsync(page).ConfigureAwait(false);
    }

    private static void CheckIsPage(Call call)
    {
        if (!IsPageType(call.MainType))
        {
            throw NotAPage(call.FinalUrl, call.MainType);
        }
    }

    private static IntranetMcpException NotAPage(Uri url, string? type) =>
        new(ErrorCodes.UnsupportedContent,
            $"{HostNames.Display(url)}{url.AbsolutePath} is a file{(string.IsNullOrEmpty(type) ? string.Empty : $" ({type})")}, not a page. Use intranet_read_document.");

    /// <summary>Gives client-side pages (SharePoint, Jira) a moment to render; never fails.</summary>
    private static async Task SettleAsync(Call call)
    {
        var left = call.Remaining();
        if (left <= TimeSpan.Zero)
        {
            return;
        }

        try
        {
            await call.Page.WaitForLoadStateAsync(LoadState.NetworkIdle, new() { Timeout = Ms(left < SettleTime ? left : SettleTime) }).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // Pages with polling never become idle; read what is there.
        }
    }

    private static bool IsSelectorError(PlaywrightException e) =>
        e.Message.Contains("not a valid selector", StringComparison.OrdinalIgnoreCase) || e.Message.Contains("Unexpected token", StringComparison.OrdinalIgnoreCase);

    private static IntranetMcpException InvalidSelector(string selector) =>
        IntranetMcpException.InvalidArgument($"Selector '{selector}' is not a valid CSS selector");

    private static float Ms(TimeSpan time) => (float)Math.Max(1, time.TotalMilliseconds);

    private async Task<IBrowserContext> EnsureContextAsync(BrowserSettings settings, CancellationToken cancellationToken)
    {
        await _lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_context is not null)
            {
                return _context;
            }

            _context = await LaunchAsync(settings, signIn: false).ConfigureAwait(false);
            _visible = false;
            SetStatus(BrowserState.Running);
            return _context;
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    private async Task<IBrowserContext> LaunchAsync(BrowserSettings settings, bool signIn)
    {
        try
        {
            Directory.CreateDirectory(_options.ProfileDirectory);
            _playwright ??= await Playwright.CreateAsync().ConfigureAwait(false);
            var context = await _playwright.Chromium.LaunchPersistentContextAsync(_options.ProfileDirectory, LaunchOptions(_options.Channel, settings, signIn)).ConfigureAwait(false);
            context.Close += (_, _) => OnContextClosed(context);
            return context;
        }
        catch (Exception e) when (e is PlaywrightException or IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            var missing = IsNotInstalled(e.Message);
            SetStatus(BrowserState.Unavailable, missing ? EdgeBrowser.NotFound : $"Microsoft Edge could not start: {FirstLine(e.Message)}");
            throw BrowserErrors.Unavailable(missing ? EdgeBrowser.NotFound : "Microsoft Edge could not start");
        }
    }

    private void OnContextClosed(IBrowserContext context)
    {
        bool wasVisible;
        lock (_gate)
        {
            if (!ReferenceEquals(_context, context))
            {
                return;
            }

            _context = null;
            wasVisible = _visible;
            _visible = false;
        }

        if (wasVisible)
        {
            // The user closed the sign-in window: same as "Done".
            EndHold(new BrowserStatus(BrowserState.Idle), onlySignIn: true);
        }
        else if (Status.State == BrowserState.Running)
        {
            SetStatus(BrowserState.Idle);
        }
    }

    private async Task CloseContextCoreAsync()
    {
        IBrowserContext? context;
        lock (_gate)
        {
            context = _context;
            _context = null;
            _visible = false;
        }

        if (context is not null)
        {
            try
            {
                await context.CloseAsync().ConfigureAwait(false);
            }
            catch (PlaywrightException)
            {
                // Edge is gone already.
            }
        }
    }

    private void ScheduleIdleClose()
    {
        var idle = TimeSpan.FromMinutes(_options.Settings().IdleCloseMinutes);
        lock (_gate)
        {
            _idleTimer ??= _options.Time.CreateTimer(_ => _ = CloseIfIdleAsync(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            _idleTimer.Change(idle, Timeout.InfiniteTimeSpan);
        }
    }

    private async Task CloseIfIdleAsync()
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            if (Volatile.Read(ref _active) != 0 || _visible || _context is null)
            {
                return;
            }

            await CloseContextCoreAsync().ConfigureAwait(false);
        }
        finally
        {
            _lifecycle.Release();
        }

        if (Status.State == BrowserState.Running)
        {
            SetStatus(BrowserState.Idle);
        }
    }

    private SemaphoreSlim TabGate(int maxTabs)
    {
        lock (_gate)
        {
            if (_tabsSize != maxTabs && Volatile.Read(ref _active) == 0 && _tabs.CurrentCount == _tabsSize)
            {
                _tabs.Dispose();
                _tabs = new SemaphoreSlim(maxTabs, maxTabs);
                _tabsSize = maxTabs;
            }

            return _tabs;
        }
    }

    private bool BeginHold(bool signIn)
    {
        lock (_gate)
        {
            if (_hold is not null)
            {
                return false;
            }

            _hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _holdIsSignIn = signIn;
        }

        if (signIn)
        {
            SetStatus(BrowserState.SigningIn);
        }

        return true;
    }

    private void EndHold(BrowserStatus status, bool onlySignIn = false)
    {
        TaskCompletionSource? hold;
        lock (_gate)
        {
            if (_hold is null || onlySignIn && !_holdIsSignIn)
            {
                return;
            }

            hold = _hold;
            _hold = null;
        }

        SetStatus(status.State, status.Detail);
        hold.TrySetResult();
    }

    private async Task WaitForHoldAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        TaskCompletionSource? hold;
        bool signIn;
        lock (_gate)
        {
            hold = _hold;
            signIn = _holdIsSignIn;
        }

        if (hold is null)
        {
            return;
        }

        try
        {
            await hold.Task.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            throw signIn
                ? new IntranetMcpException(ErrorCodes.SignInNeeded, "Sign-in is in progress. Finish it in the browser window and click Done in Intranet MCP Manager.")
                : new IntranetMcpException(ErrorCodes.BrowserUnavailable, "The browser is being reset. Try again.");
        }
    }

    private async Task DrainAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        while (Volatile.Read(ref _active) > 0 && Stopwatch.GetElapsedTime(started) < timeout)
        {
            await Task.Delay(100, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task DeleteDirectoryAsync(string path, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, recursive: true);
                }

                return;
            }
            catch (Exception e) when ((e is IOException or UnauthorizedAccessException) && attempt < 10)
            {
                await Task.Delay(300, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private void SetStatus(BrowserState state, string? detail = null)
    {
        var status = new BrowserStatus(state, detail);
        lock (_gate)
        {
            if (_status == status)
            {
                return;
            }

            _status = status;
        }

        StatusChanged?.Invoke(this, status);
    }

    private static async Task TryCloseAsync(IPage page)
    {
        try
        {
            await page.CloseAsync().ConfigureAwait(false);
        }
        catch (PlaywrightException)
        {
            // Closed already.
        }
    }

    private static string FirstLine(string message)
    {
        var line = message.Split('\n', 2)[0].Trim();
        return line.Length > 200 ? line[..200] : line;
    }

    [GeneratedRegex(@"net::ERR_[A-Z_]+")]
    private static partial Regex NetError();

    private sealed record Call(IPage Page, NavigationTab Tab, IResponse? Response, Uri FinalUrl, string MainType, Func<TimeSpan> Remaining, TimeSpan Timeout);
}
