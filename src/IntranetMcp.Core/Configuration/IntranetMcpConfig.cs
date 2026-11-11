using System.ComponentModel;
using IntranetMcp.Core.Tools;

namespace IntranetMcp.Core.Configuration;

/// <summary>Content of data\config.json.</summary>
public sealed record IntranetMcpConfig
{
    public const int CurrentSchemaVersion = 1;

    [Description("Version of the config file format.")]
    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    [Description("Hosts that may be fetched and receive Windows credentials. Empty by default.")]
    public IReadOnlyList<AllowedHost> Hosts { get; init; } = [];

    [Description("Permission level per tool name: allow, ask or deny.")]
    public IReadOnlyDictionary<string, PermissionLevel> Permissions { get; init; } = DefaultPermissions;

    [Description("Size and time limits.")]
    public LimitsConfig Limits { get; init; } = new();

    public static IReadOnlyDictionary<string, PermissionLevel> DefaultPermissions { get; } =
        new Dictionary<string, PermissionLevel>(StringComparer.Ordinal)
        {
            [ToolNames.FetchPage] = PermissionLevel.Allow,
            [ToolNames.ExtractText] = PermissionLevel.Allow,
            [ToolNames.ExtractImages] = PermissionLevel.Allow,
            [ToolNames.Screenshot] = PermissionLevel.Allow,
            [ToolNames.DownloadPdf] = PermissionLevel.Allow,
            [ToolNames.ExtractPdfText] = PermissionLevel.Allow,
            [ToolNames.ExecuteJs] = PermissionLevel.Ask,
        };
}

public sealed record AllowedHost
{
    [Description("Exact host (intranet.corp, intranet.corp:8443) or wildcard for subdomains (*.corp.example).")]
    public required string Pattern { get; init; }

    [Description("Allow Kerberos delegation to this host (--auth-negotiate-delegate-allowlist). Off by default.")]
    public bool Delegation { get; init; }
}

public sealed record LimitsConfig
{
    [Description("Maximum characters of text returned by a tool.")]
    public int MaxTextChars { get; init; } = 200_000;

    [Description("Maximum bytes per image.")]
    public int MaxImageBytes { get; init; } = 2 * 1024 * 1024;

    [Description("Maximum bytes per screenshot.")]
    public int MaxScreenshotBytes { get; init; } = 5 * 1024 * 1024;

    [Description("Maximum PDF size in bytes that is returned as base64.")]
    public int MaxPdfBase64Bytes { get; init; } = 10 * 1024 * 1024;

    [Description("Default upper bound per tool call in seconds.")]
    public int DefaultCallTimeoutSeconds { get; init; } = 30;

    [Description("Highest timeout a caller may request in seconds.")]
    public int MaxCallTimeoutSeconds { get; init; } = 120;

    [Description("Seconds to wait for the user to approve a call with level ask.")]
    public int ApprovalTimeoutSeconds { get; init; } = 60;

    [Description("Downloads older than this many days are deleted on manager start.")]
    public int DownloadRetentionDays { get; init; } = 7;
}
