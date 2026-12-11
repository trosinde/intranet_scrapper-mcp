using IntranetMcp.Core.Browsing;

namespace IntranetMcp.Core.Hosting;

/// <summary>Colour of the tray dot and of the status pills (tray spec).</summary>
public enum Tone
{
    Neutral,
    Ok,
    Attention,
    Error,
}

/// <summary>One status line of the tray menu and the Overview.</summary>
public sealed record StatusLine(string Label, string Text, Tone Tone);

/// <summary>The facts the tray and the Overview show.</summary>
public sealed record StatusFacts(
    BrowserStatus Browser,
    bool Paused,
    int WaitingApprovals,
    bool SignInNeeded,
    int NewSites,
    IReadOnlyList<string> Clients,
    int OpenTabs = 0,
    bool ShowBrowser = false);

/// <summary>
/// Turns <see cref="StatusFacts"/> into the tray colour, tooltip and status lines (tray spec): red when Edge is
/// missing or broken, yellow for a waiting approval, a needed sign-in or pause, else green.
/// </summary>
public static class ManagerStatus
{
    public const string Name = "Intranet MCP";

    public static Tone Overall(StatusFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        if (facts.Browser.State == BrowserState.Unavailable)
        {
            return Tone.Error;
        }

        return facts.WaitingApprovals > 0 || facts.SignInNeeded || facts.Paused || facts.Browser.State == BrowserState.SigningIn
            ? Tone.Attention
            : Tone.Ok;
    }

    /// <summary>"Intranet MCP – 1 approval waiting" and similar; the most urgent fact wins.</summary>
    public static string ToolTip(StatusFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        var state = facts.Browser.State == BrowserState.Unavailable ? facts.Browser.Detail ?? "Microsoft Edge not found"
            : facts.WaitingApprovals > 0 ? Approvals(facts.WaitingApprovals)
            : facts.Paused ? "Access paused"
            : facts.Browser.State == BrowserState.SigningIn ? "Signing in"
            : facts.SignInNeeded ? "Sign-in needed"
            : "Ready";
        return $"{Name} – {state}";
    }

    public static IReadOnlyList<StatusLine> Lines(StatusFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        return
        [
            new("Browser", BrowserText(facts), BrowserTone(facts)),
            new("Clients", facts.Clients.Count == 0 ? "None connected" : string.Join(", ", facts.Clients), facts.Clients.Count == 0 ? Tone.Neutral : Tone.Ok),
            new("Approvals", facts.WaitingApprovals == 0 ? "None waiting" : Approvals(facts.WaitingApprovals), facts.WaitingApprovals == 0 ? Tone.Ok : Tone.Attention),
            new("New sites", facts.NewSites == 0 ? "None" : facts.NewSites == 1 ? "1 new site" : $"{facts.NewSites} new sites", facts.NewSites == 0 ? Tone.Ok : Tone.Attention),
        ];
    }

    /// <summary>"Running · invisible · 2 tabs open" (manager-ui spec: Browser page).</summary>
    public static string BrowserText(StatusFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        return facts.Browser.State switch
        {
            BrowserState.Unavailable => facts.Browser.Detail ?? "Microsoft Edge not found",
            BrowserState.SigningIn => "Sign-in window open",
            BrowserState.Running => $"Running · {(facts.ShowBrowser ? "visible" : "invisible")} · {(facts.OpenTabs == 1 ? "1 tab" : $"{facts.OpenTabs} tabs")} open",
            _ => facts.SignInNeeded ? "Sign-in needed" : "Idle · starts with the next call",
        };
    }

    private static Tone BrowserTone(StatusFacts facts) => facts.Browser.State switch
    {
        BrowserState.Unavailable => Tone.Error,
        BrowserState.SigningIn => Tone.Attention,
        _ => facts.SignInNeeded ? Tone.Attention : Tone.Ok,
    };

    private static string Approvals(int count) => count == 1 ? "1 approval waiting" : $"{count} approvals waiting";
}
