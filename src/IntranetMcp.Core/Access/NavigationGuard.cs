using IntranetMcp.Core.Browsing;
using IntranetMcp.Core.Sites;

namespace IntranetMcp.Core.Access;

/// <summary>
/// Checks every hop of one tool call (site-access spec: every hop is checked, design D5). Sign-in hosts pass as
/// redirect hops without a rule; built-in blocks always apply. Remembers what decided, for the log.
/// </summary>
public sealed class NavigationGuard(AccessController access, string client, string tool, IReadOnlyCollection<string> signInHosts) : INavigationGuard
{
    private readonly Lock _gate = new();
    private readonly List<Uri> _hops = [];

    /// <summary>The verdict of the first hop (the requested URL): its rule is the deciding rule in the log.</summary>
    public AccessVerdict? First { get; private set; }

    /// <summary>The verdict that stopped the call, if one did.</summary>
    public AccessVerdict? Refused { get; private set; }

    /// <summary>True if any hop was allowed through the dialog or a session allowance.</summary>
    public bool Approved { get; private set; }

    public IReadOnlyList<Uri> Hops
    {
        get
        {
            lock (_gate)
            {
                return [.. _hops];
            }
        }
    }

    public bool IsSignInHost(Uri url) => signInHosts.Contains(HostNames.Of(url), StringComparer.OrdinalIgnoreCase);

    public async Task<HopVerdict> CheckHopAsync(Uri url, Uri? redirectFrom, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(url);
        lock (_gate)
        {
            _hops.Add(url);
        }

        if (redirectFrom is not null && BuiltInBlocks.Check(url) is null && IsSignInHost(url) && !access.Paused)
        {
            return HopVerdict.Continue;
        }

        var verdict = await access.AuthorizeAsync(new AccessRequest(client, tool, url, redirectFrom), cancellationToken).ConfigureAwait(false);
        lock (_gate)
        {
            First ??= verdict;
            if (verdict.Result == CallResult.Approved)
            {
                Approved = true;
            }

            if (!verdict.Allowed)
            {
                Refused ??= verdict;
            }
        }

        return verdict.Allowed ? HopVerdict.Continue : new HopVerdict(false, verdict.Code, verdict.Message);
    }
}
