using System.Text;

namespace IntranetMcp.Core.Ipc;

/// <summary>
/// Pipe name: <c>IntranetMcp-&lt;user id&gt;</c>. On Windows the user id is the SID of the
/// current user, so each user has a distinct pipe.
/// </summary>
public static class PipeNames
{
    public const string Prefix = "IntranetMcp-";

    public static string ForUser(string userId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        var sb = new StringBuilder(Prefix.Length + userId.Length);
        sb.Append(Prefix);
        foreach (char c in userId)
        {
            sb.Append(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '_');
        }

        return sb.ToString();
    }

    /// <summary>True if <paramref name="name"/> is a pipe name this product may use.</summary>
    public static bool IsValid(string? name) =>
        !string.IsNullOrEmpty(name)
        && name.Length <= 80
        && name.StartsWith(Prefix, StringComparison.Ordinal)
        && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');
}
