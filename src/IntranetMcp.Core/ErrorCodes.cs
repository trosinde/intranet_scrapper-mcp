namespace IntranetMcp.Core;

/// <summary>Error codes returned to MCP clients (intranet-tools spec: errors as tool results).</summary>
public static class ErrorCodes
{
    public const string Blocked = "BLOCKED";
    public const string DeniedByUser = "DENIED_BY_USER";
    public const string TimeoutApproval = "TIMEOUT_APPROVAL";
    public const string Paused = "PAUSED";
    public const string SignInNeeded = "SIGN_IN_NEEDED";
    public const string NavigationFailed = "NAVIGATION_FAILED";
    public const string PageTimeout = "PAGE_TIMEOUT";
    public const string BrowserUnavailable = "BROWSER_UNAVAILABLE";
    public const string UnsupportedContent = "UNSUPPORTED_CONTENT";
    public const string InvalidArgument = "INVALID_ARGUMENT";

    public static IReadOnlyList<string> All { get; } =
    [
        Blocked,
        DeniedByUser,
        TimeoutApproval,
        Paused,
        SignInNeeded,
        NavigationFailed,
        PageTimeout,
        BrowserUnavailable,
        UnsupportedContent,
        InvalidArgument,
    ];
}

/// <summary>A failure that becomes a tool result with <c>isError: true</c>, a code and an English message.</summary>
public sealed class IntranetMcpException : Exception
{
    public IntranetMcpException(string code, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        Code = code;
    }

    public IntranetMcpException()
        : this(ErrorCodes.InvalidArgument, "Invalid argument.")
    {
    }

    public IntranetMcpException(string message)
        : this(ErrorCodes.InvalidArgument, message)
    {
    }

    public IntranetMcpException(string message, Exception innerException)
        : this(ErrorCodes.InvalidArgument, message, innerException)
    {
    }

    public string Code { get; }

    public static IntranetMcpException InvalidArgument(string message) => new(ErrorCodes.InvalidArgument, message);
}
