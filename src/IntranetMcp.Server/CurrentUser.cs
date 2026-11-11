using System.Security.Principal;

namespace IntranetMcp.Server;

/// <summary>Id of the current user for the pipe name: the SID on Windows, the user name elsewhere (tests).</summary>
internal static class CurrentUser
{
    public static string Id()
    {
        if (OperatingSystem.IsWindows())
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            return identity.User?.Value ?? throw new InvalidOperationException("Current user has no SID.");
        }

        return Environment.UserName;
    }
}
