using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json;
using IntranetMcp.Core;
using IntranetMcp.Core.Browsing;
using Microsoft.Playwright;

namespace IntranetMcp.Browser;

/// <summary>
/// One tab of one call. Pauses every request for a document of the main frame (DevTools <c>Fetch</c> domain, request
/// stage) and asks the <see cref="INavigationGuard"/> before it leaves the browser (design D5). Unlike Playwright
/// routes, the Fetch domain also pauses the requests of HTTP redirects, so every hop is checked. Sub-resources and
/// frames other than the main frame are not paused. With <c>capture</c> the main document response is also paused,
/// read into memory up to a limit and then aborted, so nothing is downloaded to disk.
/// </summary>
internal sealed class NavigationTab
{
    private const int ReadChunk = 1024 * 1024;

    private readonly ICDPSession _cdp;
    private readonly string _mainFrameId;
    private readonly INavigationGuard _guard;
    private readonly long _captureLimit;
    private readonly CancellationToken _cancellationToken;
    private readonly Lock _gate = new();
    private Uri? _lastHop;
    private int _hops;
    private int _pendingChecks;
    private TimeSpan _waited;
    private long _waitStarted;

    private NavigationTab(ICDPSession cdp, string mainFrameId, INavigationGuard guard, long captureLimit, CancellationToken cancellationToken)
    {
        _cdp = cdp;
        _mainFrameId = mainFrameId;
        _guard = guard;
        _captureLimit = captureLimit;
        _cancellationToken = cancellationToken;
    }

    /// <summary>The first refused hop; the navigation failed because of it.</summary>
    public IntranetMcpException? Refusal { get; private set; }

    /// <summary>The captured main document (capture mode only).</summary>
    public CapturedResponse? Captured { get; private set; }

    /// <summary>The last hop that was allowed.</summary>
    public Uri? LastHop => _lastHop;

    /// <summary>Time spent waiting for the guard (an approval may take minutes); not counted as page load time.</summary>
    public TimeSpan GuardTime
    {
        get
        {
            lock (_gate)
            {
                return _pendingChecks > 0 ? _waited + Stopwatch.GetElapsedTime(_waitStarted) : _waited;
            }
        }
    }

    /// <param name="captureLimit">0 = pages; else download the main document up to this many bytes.</param>
    public static async Task<NavigationTab> AttachAsync(IBrowserContext context, IPage page, INavigationGuard guard, long captureLimit, CancellationToken cancellationToken)
    {
        var cdp = await context.NewCDPSessionAsync(page).ConfigureAwait(false);
        var tree = await cdp.SendAsync("Page.getFrameTree").ConfigureAwait(false);
        var mainFrameId = tree!.Value.GetProperty("frameTree").GetProperty("frame").GetProperty("id").GetString()!;
        var tab = new NavigationTab(cdp, mainFrameId, guard, captureLimit, cancellationToken);
        cdp.Event("Fetch.requestPaused").OnEvent += (_, e) =>
        {
            if (e is { } paused)
            {
                _ = tab.OnPausedAsync(paused.Clone());
            }
        };

        var patterns = new List<Dictionary<string, object>>
        {
            new() { ["urlPattern"] = "*", ["resourceType"] = "Document", ["requestStage"] = "Request" },
        };
        if (captureLimit > 0)
        {
            patterns.Add(new() { ["urlPattern"] = "*", ["resourceType"] = "Document", ["requestStage"] = "Response" });
        }

        await cdp.SendAsync("Fetch.enable", new() { ["patterns"] = patterns }).ConfigureAwait(false);
        return tab;
    }

    private async Task OnPausedAsync(JsonElement paused)
    {
        var id = paused.GetProperty("requestId").GetString()!;
        try
        {
            var frameId = paused.TryGetProperty("frameId", out var f) ? f.GetString() : null;
            if (frameId != _mainFrameId)
            {
                await SendAsync("Fetch.continueRequest", id).ConfigureAwait(false);
                return;
            }

            var isResponse = paused.TryGetProperty("responseStatusCode", out var status) || paused.TryGetProperty("responseErrorReason", out _);
            if (isResponse)
            {
                await OnResponseAsync(id, status.ValueKind == JsonValueKind.Number ? status.GetInt32() : 0, paused).ConfigureAwait(false);
            }
            else
            {
                await OnRequestAsync(id, new Uri(paused.GetProperty("request").GetProperty("url").GetString()!)).ConfigureAwait(false);
            }
        }
#pragma warning disable CA1031 // The tab may close at any time (timeout, cancel); the call reports its own error.
        catch (Exception)
#pragma warning restore CA1031
        {
            await TrySendAsync("Fetch.failRequest", id, ("errorReason", "Aborted")).ConfigureAwait(false);
        }
    }

    private async Task OnRequestAsync(string id, Uri url)
    {
        if (Refusal is not null)
        {
            await SendAsync("Fetch.failRequest", id, ("errorReason", "BlockedByClient")).ConfigureAwait(false);
            return;
        }

        if (Interlocked.Increment(ref _hops) > EdgeBrowser.MaxHops)
        {
            Refusal = BrowserErrors.TooManyRedirects(url);
            await SendAsync("Fetch.failRequest", id, ("errorReason", "BlockedByClient")).ConfigureAwait(false);
            return;
        }

        HopVerdict verdict;
        StartWait();
        try
        {
            verdict = await _guard.CheckHopAsync(url, _lastHop, _cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            EndWait();
        }

        if (!verdict.Proceed)
        {
            Refusal = verdict.ToException();
            await SendAsync("Fetch.failRequest", id, ("errorReason", "BlockedByClient")).ConfigureAwait(false);
            return;
        }

        _lastHop = url;
        await SendAsync("Fetch.continueRequest", id).ConfigureAwait(false);
    }

    private async Task OnResponseAsync(string id, int status, JsonElement paused)
    {
        var headers = Headers(paused);
        // Redirects lead to a new request that is checked as a hop; authentication challenges are answered by Edge
        // (Kerberos/NTLM) and come back with the real response.
        if (status is >= 300 and < 400 && headers.ContainsKey("location")
            || status is 401 or 407 && headers.Keys.Any(k => k.EndsWith("-authenticate", StringComparison.Ordinal))
            || status == 0)
        {
            await SendAsync("Fetch.continueRequest", id).ConfigureAwait(false);
            return;
        }

        var url = new Uri(paused.GetProperty("request").GetProperty("url").GetString()!);
        if (headers.TryGetValue("content-length", out var length) && long.TryParse(length, out var size) && size > _captureLimit)
        {
            Refusal = BrowserErrors.TooLarge(_captureLimit);
            await SendAsync("Fetch.failRequest", id, ("errorReason", "Aborted")).ConfigureAwait(false);
            return;
        }

        var stream = await _cdp.SendAsync("Fetch.takeResponseBodyAsStream", new() { ["requestId"] = id }).ConfigureAwait(false);
        var handle = stream!.Value.GetProperty("stream").GetString()!;
        try
        {
            var body = await ReadAsync(handle).ConfigureAwait(false);
            if (body is null)
            {
                Refusal = BrowserErrors.TooLarge(_captureLimit);
            }
            else
            {
                Captured = new CapturedResponse(url, status, MediaType(headers.GetValueOrDefault("content-type")),
                    FileName(headers.GetValueOrDefault("content-disposition"), url), body);
            }
        }
        finally
        {
            await TrySendAsync("IO.close", null, ("handle", handle)).ConfigureAwait(false);
            await TrySendAsync("Fetch.failRequest", id, ("errorReason", "Aborted")).ConfigureAwait(false);
        }
    }

    /// <returns>The bytes, or null if they exceed the limit.</returns>
    private async Task<byte[]?> ReadAsync(string handle)
    {
        using var buffer = new MemoryStream();
        while (true)
        {
            var chunk = (await _cdp.SendAsync("IO.read", new() { ["handle"] = handle, ["size"] = ReadChunk }).ConfigureAwait(false))!.Value;
            var data = chunk.GetProperty("data").GetString() ?? string.Empty;
            var bytes = chunk.TryGetProperty("base64Encoded", out var b64) && b64.GetBoolean()
                ? Convert.FromBase64String(data)
                : System.Text.Encoding.UTF8.GetBytes(data);
            if (buffer.Length + bytes.Length > _captureLimit)
            {
                return null;
            }

            buffer.Write(bytes);
            if (chunk.TryGetProperty("eof", out var eof) && eof.GetBoolean())
            {
                return buffer.ToArray();
            }
        }
    }

    private static Dictionary<string, string> Headers(JsonElement paused)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (paused.TryGetProperty("responseHeaders", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var h in list.EnumerateArray())
            {
                headers[h.GetProperty("name").GetString()!.ToLowerInvariant()] = h.GetProperty("value").GetString() ?? string.Empty;
            }
        }

        return headers;
    }

    internal static string MediaType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
        {
            return string.Empty;
        }

        var semicolon = contentType.IndexOf(';', StringComparison.Ordinal);
        return (semicolon < 0 ? contentType : contentType[..semicolon]).Trim().ToLowerInvariant();
    }

    internal static string? FileName(string? contentDisposition, Uri url)
    {
        if (contentDisposition is not null && ContentDispositionHeaderValue.TryParse(contentDisposition, out var value))
        {
            var name = value.FileNameStar ?? value.FileName?.Trim('"');
            if (!string.IsNullOrWhiteSpace(name))
            {
                return Path.GetFileName(name);
            }
        }

        var last = Uri.UnescapeDataString(url.Segments[^1]).TrimEnd('/');
        return last.Length > 0 ? last : null;
    }

    private void StartWait()
    {
        lock (_gate)
        {
            if (_pendingChecks++ == 0)
            {
                _waitStarted = Stopwatch.GetTimestamp();
            }
        }
    }

    private void EndWait()
    {
        lock (_gate)
        {
            if (--_pendingChecks == 0)
            {
                _waited += Stopwatch.GetElapsedTime(_waitStarted);
            }
        }
    }

    private Task<JsonElement?> SendAsync(string method, string? requestId, params (string Name, object Value)[] args)
    {
        var parameters = new Dictionary<string, object>();
        if (requestId is not null)
        {
            parameters["requestId"] = requestId;
        }

        foreach (var (name, value) in args)
        {
            parameters[name] = value;
        }

        return _cdp.SendAsync(method, parameters);
    }

    private async Task TrySendAsync(string method, string? requestId, params (string Name, object Value)[] args)
    {
        try
        {
            await SendAsync(method, requestId, args).ConfigureAwait(false);
        }
        catch (PlaywrightException)
        {
            // The tab is closed already.
        }
    }
}

/// <summary>A main document read into memory by <see cref="NavigationTab"/>.</summary>
internal sealed record CapturedResponse(Uri Url, int Status, string ContentType, string? FileName, byte[] Content);
