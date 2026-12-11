namespace IntranetMcp.Core.Sites;

/// <summary>Mode of a site rule, a tool group or a tool. The numeric order is the restrictiveness.</summary>
public enum AccessMode
{
    Allowed = 0,
    Ask = 1,
    Blocked = 2,
}

public static class AccessModes
{
    /// <summary>The more restrictive of two modes (Blocked &gt; Ask &gt; Allowed).</summary>
    public static AccessMode MostRestrictive(AccessMode a, AccessMode b) => a >= b ? a : b;

    /// <summary>Lower-case name as returned to clients in <c>access</c>.</summary>
    public static string ToWire(this AccessMode mode) => mode switch
    {
        AccessMode.Allowed => "allowed",
        AccessMode.Ask => "ask",
        _ => "blocked",
    };
}
