using System.Security.Principal;

namespace IntranetMcp.Manager.Platform;

internal static class CurrentUser
{
    public static string Sid() =>
        WindowsIdentity.GetCurrent().User?.Value
        ?? throw new InvalidOperationException("The current Windows user has no SID.");
}
