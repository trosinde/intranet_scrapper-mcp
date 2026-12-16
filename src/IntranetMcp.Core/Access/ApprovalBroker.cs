using IntranetMcp.Core.Sites;

namespace IntranetMcp.Core.Access;

/// <summary>
/// Holds calls that need approval until the user answers (approval-flow spec, design D7). Calls for the same site
/// share one prompt; a remembered scope settles every waiting call it covers; no answer within the timeout denies.
/// The UI shows <see cref="Pending"/> and calls <see cref="Answer"/>.
/// </summary>
public sealed class ApprovalBroker : IDisposable
{
    private readonly TimeProvider _time;
    private readonly Func<TimeSpan> _timeout;
    private readonly Action<SitePattern, AccessMode> _saveRule;
    private readonly SessionAllowances _session;
    private readonly Lock _gate = new();
    private readonly List<Group> _groups = [];

    /// <param name="saveRule">Saves a rule with source "dialog" (Always allow / Always block).</param>
    public ApprovalBroker(TimeProvider time, Func<TimeSpan> timeout, Action<SitePattern, AccessMode> saveRule, SessionAllowances session)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(timeout);
        ArgumentNullException.ThrowIfNull(saveRule);
        ArgumentNullException.ThrowIfNull(session);
        _time = time;
        _timeout = timeout;
        _saveRule = saveRule;
        _session = session;
    }

    /// <summary>Raised (on any thread) when a prompt appears, changes its count or closes.</summary>
    public event EventHandler? Changed;

    public IReadOnlyList<ApprovalPrompt> Pending
    {
        get
        {
            lock (_gate)
            {
                return [.. _groups.Select(g => g.ToPrompt())];
            }
        }
    }

    /// <summary>Waits for the user's answer. The request joins the prompt of its site if one is open.</summary>
    public Task<ApprovalOutcome> RequestAsync(ApprovalRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        var waiter = new Waiter(request);
        lock (_gate)
        {
            var site = HostNames.Display(request.Url);
            var isWrite = request.Write is not null;
            var group = isWrite ? null : _groups.FirstOrDefault(g => !g.IsWrite && string.Equals(g.Site, site, StringComparison.OrdinalIgnoreCase));
            if (group is null)
            {
                var timeout = _timeout();
                group = new Group(Guid.NewGuid(), site, _time.GetUtcNow() + timeout, isWrite);
                var id = group.Id;
                group.Timer = _time.CreateTimer(_ => Expire(id), null, timeout, Timeout.InfiniteTimeSpan);
                _groups.Add(group);
            }

            group.Waiters.Add(waiter);
        }

        waiter.Registration = cancellationToken.Register(() => Cancel(waiter));
        Changed?.Invoke(this, EventArgs.Empty);
        return waiter.Completion.Task;
    }

    /// <summary>
    /// Answers prompt <paramref name="promptId"/>. "Allow once" and "Deny" settle every call of the prompt; the
    /// remembering choices save or keep <paramref name="scope"/> (default: the site) and settle every waiting call it
    /// covers, in any prompt. Returns false if the prompt is already closed.
    /// </summary>
    public bool Answer(Guid promptId, ApprovalChoice choice, SitePattern? scope = null)
    {
        List<Waiter> settled;
        lock (_gate)
        {
            var group = _groups.FirstOrDefault(g => g.Id == promptId);
            if (group is null)
            {
                return false;
            }

            if (group.IsWrite && choice is not (ApprovalChoice.AllowOnce or ApprovalChoice.Deny))
            {
                throw new ArgumentException("A write approval can only be allowed once or denied.", nameof(choice));
            }

            if (choice is ApprovalChoice.AllowOnce or ApprovalChoice.Deny)
            {
                settled = [.. group.Waiters];
                group.Waiters.Clear();
            }
            else
            {
                scope ??= SitePattern.Parse(group.Site);
                if (!scope.Matches(group.Waiters[0].Request.Url))
                {
                    throw new ArgumentException($"Scope {scope} does not cover {group.Waiters[0].Request.Url}.", nameof(scope));
                }

                settled = [];
                foreach (var g in _groups.Where(g => !g.IsWrite))
                {
                    settled.AddRange(g.Waiters.Where(w => scope.Matches(w.Request.Url)));
                    g.Waiters.RemoveAll(w => scope.Matches(w.Request.Url));
                }
            }

            RemoveEmptyGroups();
        }

        var outcome = choice switch
        {
            ApprovalChoice.AllowOnce => ApprovalOutcome.Allowed,
            ApprovalChoice.Deny => ApprovalOutcome.Denied,
            ApprovalChoice.AllowForSession => ApprovalOutcome.AllowedForSession,
            ApprovalChoice.AlwaysAllow => ApprovalOutcome.AllowedByRule,
            _ => ApprovalOutcome.BlockedByRule,
        };

        try
        {
            switch (choice)
            {
                case ApprovalChoice.AllowForSession:
                    _session.Add(scope!);
                    break;
                case ApprovalChoice.AlwaysAllow:
                    _saveRule(scope!, AccessMode.Allowed);
                    break;
                case ApprovalChoice.AlwaysBlock:
                    _saveRule(scope!, AccessMode.Blocked);
                    break;
            }
        }
        finally
        {
            foreach (var waiter in settled)
            {
                waiter.Settle(outcome);
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }

        return true;
    }

    /// <summary>Denies every waiting call, for example when the manager exits.</summary>
    public void DenyAll()
    {
        List<Waiter> settled;
        lock (_gate)
        {
            settled = [.. _groups.SelectMany(g => g.Waiters)];
            foreach (var g in _groups)
            {
                g.Waiters.Clear();
            }

            RemoveEmptyGroups();
        }

        foreach (var waiter in settled)
        {
            waiter.Settle(ApprovalOutcome.Denied);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose() => DenyAll();

    private void Expire(Guid id)
    {
        List<Waiter> settled;
        lock (_gate)
        {
            var group = _groups.FirstOrDefault(g => g.Id == id);
            if (group is null)
            {
                return;
            }

            settled = [.. group.Waiters];
            group.Waiters.Clear();
            RemoveEmptyGroups();
        }

        foreach (var waiter in settled)
        {
            waiter.Settle(ApprovalOutcome.TimedOut);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Cancel(Waiter waiter)
    {
        bool removed;
        lock (_gate)
        {
            removed = _groups.Any(g => g.Waiters.Remove(waiter));
            RemoveEmptyGroups();
        }

        waiter.Completion.TrySetCanceled();
        if (removed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private void RemoveEmptyGroups()
    {
        foreach (var empty in _groups.Where(g => g.Waiters.Count == 0).ToList())
        {
            empty.Timer?.Dispose();
            _groups.Remove(empty);
        }
    }

    private sealed class Group(Guid id, string site, DateTimeOffset expires, bool isWrite)
    {
        public Guid Id { get; } = id;

        public bool IsWrite { get; } = isWrite;

        public string Site { get; } = site;

        public DateTimeOffset Expires { get; } = expires;

        public List<Waiter> Waiters { get; } = [];

        public ITimer? Timer { get; set; }

        public ApprovalPrompt ToPrompt() =>
            new(Id, Site, [.. Waiters.Select(w => w.Request)], RuleScopes.For(Waiters[0].Request.Url), Expires);
    }

    private sealed class Waiter(ApprovalRequest request)
    {
        public ApprovalRequest Request { get; } = request;

        public TaskCompletionSource<ApprovalOutcome> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public CancellationTokenRegistration Registration { get; set; }

        public void Settle(ApprovalOutcome outcome)
        {
            Registration.Dispose();
            Completion.TrySetResult(outcome);
        }
    }
}

/// <summary>"Allow for this session": scopes allowed until the manager restarts, never written to sites.json.</summary>
public sealed class SessionAllowances
{
    private readonly Lock _gate = new();
    private readonly List<SitePattern> _patterns = [];

    /// <summary>Raised after a pattern was added or revoked (Tools page).</summary>
    public event EventHandler? Changed;

    public IReadOnlyList<SitePattern> Patterns
    {
        get
        {
            lock (_gate)
            {
                return [.. _patterns];
            }
        }
    }

    public void Add(SitePattern pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        lock (_gate)
        {
            if (_patterns.Contains(pattern))
            {
                return;
            }

            _patterns.Add(pattern);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>"Revoke" on the Tools page: the next call follows the site rules again.</summary>
    public bool Remove(SitePattern pattern)
    {
        bool removed;
        lock (_gate)
        {
            removed = _patterns.Remove(pattern);
        }

        if (removed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        return removed;
    }

    public bool Covers(Uri url)
    {
        lock (_gate)
        {
            return _patterns.Any(p => p.Matches(url));
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _patterns.Clear();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }
}
