using IntranetMcp.Core.Permissions;
using IntranetMcp.Core.Sites;

namespace IntranetMcp.Core.Access;

/// <summary>One URL to decide for one call.</summary>
/// <param name="RedirectFrom">Set for redirect hops; the tool mode was already decided at the first hop.</param>
public sealed record AccessRequest(string Client, string Tool, Uri Url, Uri? RedirectFrom = null);

/// <summary>Result values of the log (audit-log spec).</summary>
public enum CallResult
{
    Ok,
    Approved,
    Denied,
    Timeout,
    Blocked,
    Paused,
    Error,
}

/// <summary>The answer for one URL: go on, or the error the call fails with.</summary>
public sealed record AccessVerdict(bool Allowed, CallResult Result, SiteDecision? Decision, string? Code = null, string? Message = null)
{
    public IntranetMcpException ToException() =>
        new(Code ?? ErrorCodes.Blocked, Message ?? "Blocked.");
}

/// <summary>
/// Decides whether a call may open a URL: pause, built-in blocks, site rule, tool mode (most restrictive wins,
/// tool-permissions spec), session allowances, then the approval dialog. Nothing is sent to a site before this
/// returns an allowed verdict.
/// </summary>
public sealed class AccessController(
    Func<SiteRuleSet> rules,
    Func<ToolPermissions> permissions,
    ApprovalBroker approvals,
    SessionAllowances session)
{
    private volatile bool _paused;

    /// <summary>Raised when access is paused or resumed.</summary>
    public event EventHandler? PausedChanged;

    public bool Paused => _paused;

    public SiteRuleSet Rules => rules();

    public void Pause() => SetPaused(true);

    public void Resume() => SetPaused(false);

    public AccessMode ToolMode(string tool) => permissions().ModeFor(tool);

    /// <summary>The verdict for calls of a tool before any URL is known: pause and blocked tools.</summary>
    public AccessVerdict CheckCall(string tool)
    {
        if (_paused)
        {
            return PausedVerdict();
        }

        return ToolMode(tool) == AccessMode.Blocked
            ? new AccessVerdict(false, CallResult.Blocked, null, ErrorCodes.Blocked, $"Tool blocked: {tool} is blocked in Intranet MCP Manager.")
            : new AccessVerdict(true, CallResult.Ok, null);
    }

    public async Task<AccessVerdict> AuthorizeAsync(AccessRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (_paused)
        {
            return PausedVerdict();
        }

        var decision = rules().Decide(request.Url);
        var redirect = request.RedirectFrom is not null;
        if (decision.Mode == AccessMode.Blocked)
        {
            var message = redirect ? $"Blocked: redirect to {decision.Host}" : decision.Reason;
            if (redirect && decision.Kind == DecisionKind.BuiltIn)
            {
                message += $" ({decision.BuiltInReason})";
            }

            return new AccessVerdict(false, CallResult.Blocked, decision, ErrorCodes.Blocked, message);
        }

        // The write group asks in its own write dialog (Mutates tools); its listing tool only reads, so Ask adds no second question.
        var toolMode = redirect || ToolInfos.Find(request.Tool) is { Group: ToolGroup.SharePointWrite } && ToolMode(request.Tool) != AccessMode.Blocked
            ? AccessMode.Allowed : ToolMode(request.Tool);
        var effective = AccessModes.MostRestrictive(toolMode, decision.Mode);
        if (effective == AccessMode.Blocked)
        {
            return new AccessVerdict(false, CallResult.Blocked, decision, ErrorCodes.Blocked, $"Tool blocked: {request.Tool} is blocked in Intranet MCP Manager.");
        }

        if (effective == AccessMode.Allowed)
        {
            return new AccessVerdict(true, CallResult.Ok, decision);
        }

        if (session.Covers(request.Url))
        {
            return new AccessVerdict(true, CallResult.Approved, decision);
        }

        var reason = decision.Mode == AccessMode.Ask
            ? decision.Reason
            : $"Tool {request.Tool} needs approval ({decision.Reason})";
        var outcome = await approvals.RequestAsync(
            new ApprovalRequest(request.Client, request.Tool, request.Url, request.RedirectFrom, reason), cancellationToken).ConfigureAwait(false);

        // A rule saved from the dialog decides from now on; the log shows it as the deciding rule.
        var after = outcome is ApprovalOutcome.AllowedByRule or ApprovalOutcome.BlockedByRule ? rules().Decide(request.Url) : decision;
        return outcome switch
        {
            ApprovalOutcome.Allowed or ApprovalOutcome.AllowedForSession or ApprovalOutcome.AllowedByRule =>
                new AccessVerdict(true, CallResult.Approved, after),
            ApprovalOutcome.TimedOut =>
                new AccessVerdict(false, CallResult.Timeout, after, ErrorCodes.TimeoutApproval, "No answer – denied. Nothing was opened."),
            _ => new AccessVerdict(false, CallResult.Denied, after, ErrorCodes.DeniedByUser, "Denied by the user. Nothing was opened."),
        };
    }

    /// <summary>
    /// The user's approval for a call that changes a site (sharepoint-write spec): always asks, only "Allow once" or
    /// "Deny", never joined with another prompt, whatever the site rule says; a Blocked site stays blocked.
    /// </summary>
    public async Task<AccessVerdict> AuthorizeWriteAsync(string client, string tool, Uri site, WriteApproval write, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(write);
        if (_paused)
        {
            return PausedVerdict();
        }

        var decision = rules().Decide(site);
        if (decision.Mode == AccessMode.Blocked)
        {
            return new AccessVerdict(false, CallResult.Blocked, decision, ErrorCodes.Blocked, decision.Reason);
        }

        var outcome = await approvals.RequestAsync(
            new ApprovalRequest(client, tool, site, null, $"{tool} changes the site", write), cancellationToken).ConfigureAwait(false);
        return outcome switch
        {
            ApprovalOutcome.Allowed => new AccessVerdict(true, CallResult.Approved, decision),
            ApprovalOutcome.TimedOut =>
                new AccessVerdict(false, CallResult.Timeout, decision, ErrorCodes.TimeoutApproval, "No answer – denied. Nothing was changed."),
            _ => new AccessVerdict(false, CallResult.Denied, decision, ErrorCodes.DeniedByUser, "Denied by the user. Nothing was changed."),
        };
    }

    private static AccessVerdict PausedVerdict() =>
        new(false, CallResult.Paused, null, ErrorCodes.Paused, "Paused by the user. Resume access in Intranet MCP Manager.");

    private void SetPaused(bool value)
    {
        if (_paused == value)
        {
            return;
        }

        _paused = value;
        PausedChanged?.Invoke(this, EventArgs.Empty);
    }
}
