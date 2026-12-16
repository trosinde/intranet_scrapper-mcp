using IntranetMcp.Core.SharePoint;

namespace IntranetMcp.Core.Browsing;

/// <summary>
/// The browser behind the tools (architecture spec: browser behind an interface). Implemented with Playwright in
/// <c>IntranetMcp.Browser</c> and in memory in <c>IntranetMcp.Fake</c>. Read only: nothing is clicked, typed or
/// submitted, and no client-provided script runs.
/// </summary>
/// <remarks>
/// Contract (checked by the contract tests): every top-level navigation hop – the requested URL and each redirect –
/// is passed to <see cref="INavigationGuard.CheckHopAsync"/> before its request leaves the browser; a refused hop
/// aborts the call with the guard's error and nothing is sent to that host. Sub-resources are not checked.
/// Failures are <see cref="IntranetMcpException"/> with the codes of <see cref="ErrorCodes"/>.
/// </remarks>
public interface IBrowser
{
    BrowserStatus Status { get; }

    /// <summary>Opens a page in a new tab and returns its main content; the tab is closed afterwards.</summary>
    Task<PageSnapshot> OpenAsync(Uri url, OpenOptions options, INavigationGuard guard, CancellationToken cancellationToken);

    /// <summary>Downloads a file with the browser session (same cookies) into memory, at most <paramref name="maxBytes"/>.</summary>
    Task<DownloadedFile> DownloadAsync(Uri url, long maxBytes, INavigationGuard guard, CancellationToken cancellationToken);

    /// <summary>PNG of the page, at most <paramref name="maxHeight"/> pixels high.</summary>
    Task<PageScreenshot> ScreenshotAsync(Uri url, bool fullPage, int maxHeight, INavigationGuard guard, CancellationToken cancellationToken);

    /// <summary>
    /// The files and folders directly in a SharePoint folder (fixed REST request through the browser session; the
    /// client never supplies a request). <paramref name="folderPath"/> is server-relative.
    /// </summary>
    Task<IReadOnlyList<SharePointItem>> ListSharePointFolderAsync(Uri siteUrl, string folderPath, INavigationGuard guard, CancellationToken cancellationToken);

    /// <summary>Moves one file to the recycle bin; returns the recycle bin id.</summary>
    Task<string> RecycleSharePointFileAsync(Uri siteUrl, string filePath, INavigationGuard guard, CancellationToken cancellationToken);

    /// <summary>
    /// Creates a small text file in a folder. Without <paramref name="overwrite"/> an existing name fails with
    /// <see cref="BrowserErrors.FileExists"/>.
    /// </summary>
    Task<SharePointItem> UploadSharePointTextAsync(
        Uri siteUrl, string folderPath, string name, string content, bool overwrite, INavigationGuard guard, CancellationToken cancellationToken);
}

/// <summary>Decides each top-level navigation hop before its request is sent.</summary>
public interface INavigationGuard
{
    /// <param name="redirectFrom">The previous hop if this one is a redirect, else null.</param>
    Task<HopVerdict> CheckHopAsync(Uri url, Uri? redirectFrom, CancellationToken cancellationToken);
}

public sealed record HopVerdict(bool Proceed, string? Code = null, string? Message = null)
{
    public static HopVerdict Continue { get; } = new(true);

    public IntranetMcpException ToException() => new(Code ?? ErrorCodes.Blocked, Message ?? "Blocked.");
}

public enum BrowserState
{
    /// <summary>Not started yet or closed after the idle time; starts on the next call.</summary>
    Idle,
    Running,

    /// <summary>The visible sign-in window is open; calls wait.</summary>
    SigningIn,
    Unavailable,
}

/// <param name="Detail">For example "Microsoft Edge not found".</param>
public sealed record BrowserStatus(BrowserState State, string? Detail = null)
{
    public bool IsAvailable => State != BrowserState.Unavailable;
}

/// <param name="Selector">CSS selector of the main content (call, else rule); null = built-in heuristics.</param>
/// <param name="WaitForSelector">Wait until this element exists before reading.</param>
public sealed record OpenOptions(string? Selector = null, string? WaitForSelector = null);

/// <summary>A loaded page.</summary>
/// <param name="ContentHtml">HTML of the main content; links may be relative to <paramref name="FinalUrl"/>.</param>
/// <param name="Status">HTTP status of the final document response, 0 if unknown.</param>
public sealed record PageSnapshot(Uri FinalUrl, int Status, string? StatusText, string Title, string ContentHtml);

/// <param name="ContentType">Media type from the response, without parameters, lower-case; may be empty.</param>
public sealed record DownloadedFile(Uri FinalUrl, int Status, string ContentType, string? FileName, ReadOnlyMemory<byte> Content);

/// <param name="PageHeight">Full height of the page in CSS pixels.</param>
/// <param name="Height">Height of the image.</param>
public sealed record PageScreenshot(Uri FinalUrl, int Status, string Title, ReadOnlyMemory<byte> Png, int PageHeight, int Height);

/// <summary>Messages shared by the browser implementations, so both say the same.</summary>
public static class BrowserErrors
{
    public const long MaxDocumentBytes = 50L * 1024 * 1024;

    public static IntranetMcpException SelectorNotFound(string selector) =>
        IntranetMcpException.InvalidArgument($"Selector '{selector}' not found on the page");

    public static IntranetMcpException PageTimeout(Uri url, TimeSpan timeout) =>
        new(ErrorCodes.PageTimeout, $"{Sites.HostNames.Display(url)} did not finish loading within {timeout.TotalSeconds:0} s.");

    public static IntranetMcpException TooLarge(long maxBytes) =>
        new(ErrorCodes.UnsupportedContent, $"The file is larger than {maxBytes / (1024 * 1024)} MB.");

    public static IntranetMcpException Unavailable(string detail) =>
        new(ErrorCodes.BrowserUnavailable, $"{detail}. Open Intranet MCP Manager, page Browser.");

    /// <summary>
    /// The site asks for the Windows sign-in and Edge holds it back. A visible sign-in does not help here: Edge forgets
    /// what is typed into its sign-in prompt when it closes.
    /// </summary>
    public static IntranetMcpException WindowsSignInNotSent(Uri url) =>
        new(ErrorCodes.SignInNeeded,
            $"{Sites.HostNames.Display(url)} asks for your Windows sign-in, but Edge does not send it to this site. "
            + "Check \"Windows sign-in for\" on the page Browser of Intranet MCP Manager.");

    public static IntranetMcpException FileExists(string name) =>
        IntranetMcpException.InvalidArgument($"File already exists: {name}. Pass overwrite=true to replace it.");

    public static IntranetMcpException TooManyRedirects(Uri url) =>
        new(ErrorCodes.NavigationFailed, $"Too many redirects for {Sites.HostNames.Display(url)}.");
}
