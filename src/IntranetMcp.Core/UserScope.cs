using System.Text.RegularExpressions;

namespace IntranetMcp.Core;

/// <summary>
/// Names of the per-user objects. The SID makes them unique on a shared machine;
/// access is restricted to that user (decision 0003).
/// </summary>
public static partial class UserScope
{
    public static string PipeName(string userSid, string? instance = null) =>
        $"IntranetMcp.{Checked(userSid)}{Suffix(instance)}";

    /// <summary>Session-local mutex that keeps one manager per user (spec section 3).</summary>
    public static string ManagerMutexName(string userSid, string? instance = null) =>
        $@"Local\IntranetMcpManager.{Checked(userSid)}{Suffix(instance)}";

    private static string Suffix(string? instance) =>
        InstanceName.Parse(instance) is { } name ? "." + name : string.Empty;

    private static string Checked(string userSid) =>
        SidPattern().IsMatch(userSid)
            ? userSid
            : throw new ArgumentException("Not a Windows SID.", nameof(userSid));

    [GeneratedRegex(@"^S-1(-\d+){1,15}$")]
    private static partial Regex SidPattern();
}
