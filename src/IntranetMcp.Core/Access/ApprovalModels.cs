using IntranetMcp.Core.Sites;

namespace IntranetMcp.Core.Access;

/// <summary>The answers the dialog and the toast offer (approval-flow spec).</summary>
public enum ApprovalChoice
{
    AllowOnce,
    Deny,
    AllowForSession,
    AlwaysAllow,
    AlwaysBlock,
}

/// <summary>How a waiting call was settled.</summary>
public enum ApprovalOutcome
{
    Allowed,
    AllowedForSession,
    AllowedByRule,
    Denied,
    BlockedByRule,
    TimedOut,
}

/// <summary>One waiting call.</summary>
/// <param name="RedirectFrom">The URL that redirected here, if the hop came from a redirect.</param>
/// <param name="Reason">Deciding rule or default, for example "No rule for wiki.example.local – default: Ask".</param>
/// <param name="Write">Set for a call that changes a site: it never joins another prompt and only "Allow once" or "Deny" apply.</param>
public sealed record ApprovalRequest(string Client, string Tool, Uri Url, Uri? RedirectFrom, string Reason, WriteApproval? Write = null);

/// <summary>What a write approval shows: the action and the files or targets it touches.</summary>
public sealed record WriteApproval(string Summary, IReadOnlyList<string> Details);

/// <summary>
/// What the dialog shows: one prompt per site with every call waiting for it (coalescing, design D7).
/// <see cref="Scopes"/> are the "Remember" choices for the first URL.
/// </summary>
public sealed record ApprovalPrompt(
    Guid Id,
    string Site,
    IReadOnlyList<ApprovalRequest> Requests,
    IReadOnlyList<RuleScope> Scopes,
    DateTimeOffset Expires)
{
    public ApprovalRequest First => Requests[0];

    public int Count => Requests.Count;

    /// <summary>The write details if this prompt asks to change a site (never coalesced).</summary>
    public WriteApproval? Write => Requests[0].Write;

    /// <summary>"1 page" or "3 pages".</summary>
    public string CountText => Count == 1 ? "1 page" : $"{Count} pages";
}
