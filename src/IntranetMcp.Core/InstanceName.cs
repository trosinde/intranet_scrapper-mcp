using System.Text.RegularExpressions;

namespace IntranetMcp.Core;

/// <summary>
/// Optional suffix that separates a test instance from the real one (pipe, mutex, data folders).
/// Read from the environment variable <c>INTRANETMCP_INSTANCE</c>; normal use leaves it unset.
/// </summary>
public static partial class InstanceName
{
    public const string EnvironmentVariable = "INTRANETMCP_INSTANCE";

    /// <summary>Returns the validated instance name, or <see langword="null"/> for the normal instance.</summary>
    public static string? FromEnvironment() => Parse(Environment.GetEnvironmentVariable(EnvironmentVariable));

    public static string? Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return ValidName().IsMatch(trimmed)
            ? trimmed
            : throw new ArgumentException(
                $"{EnvironmentVariable} may only contain letters, digits and '-' (1 to 32 characters).", nameof(value));
    }

    [GeneratedRegex("^[A-Za-z0-9-]{1,32}$")]
    private static partial Regex ValidName();
}
