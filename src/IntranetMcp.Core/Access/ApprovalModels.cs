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
public sealed record ApprovalRequest(string Client, string Tool, Uri Url, Uri? RedirectFrom, string Reason);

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

    /// <summary>"1 page" or "3 pages".</summary>
    public string CountText => Count == 1 ? "1 page" : $"{Count} pages";
}
