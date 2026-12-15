namespace IntranetMcp.Core.Updates;

/// <summary>Family update standard (OpenSpec change align-updates): schedule and release channel.</summary>
public static class UpdatePolicy
{
    /// <summary>How often the running Manager checks again after the check at start.</summary>
    public static readonly TimeSpan CheckInterval = TimeSpan.FromHours(6);

    /// <summary>A prerelease installation (version with '-') also follows prereleases; a regular one does not.</summary>
    public static bool IncludePrereleases(string installedVersion) =>
        !string.IsNullOrEmpty(installedVersion) && installedVersion.Contains('-', StringComparison.Ordinal);
}
