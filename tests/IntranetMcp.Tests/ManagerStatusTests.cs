using IntranetMcp.Core.Browsing;
using IntranetMcp.Core.Hosting;

namespace IntranetMcp.Tests;

public sealed class ManagerStatusTests
{
    private static StatusFacts Facts(BrowserState state = BrowserState.Idle, string? detail = null, bool paused = false, int waiting = 0,
        bool signIn = false, int newSites = 0, string[]? clients = null, int tabs = 0, bool show = false) =>
        new(new BrowserStatus(state, detail), paused, waiting, signIn, newSites, clients ?? [], tabs, show);

    [Fact]
    public void Ready_is_green()
    {
        Assert.Equal(Tone.Ok, ManagerStatus.Overall(Facts()));
        Assert.Equal("Intranet MCP – Ready", ManagerStatus.ToolTip(Facts()));
    }

    [Fact]
    public void Waiting_approval_is_yellow_with_the_count()
    {
        Assert.Equal(Tone.Attention, ManagerStatus.Overall(Facts(waiting: 1)));
        Assert.Equal("Intranet MCP – 1 approval waiting", ManagerStatus.ToolTip(Facts(waiting: 1)));
        Assert.Equal("Intranet MCP – 2 approvals waiting", ManagerStatus.ToolTip(Facts(waiting: 2, paused: true)));
    }

    [Theory]
    [InlineData(true, false, BrowserState.Idle, "Intranet MCP – Access paused")]
    [InlineData(false, true, BrowserState.Idle, "Intranet MCP – Sign-in needed")]
    [InlineData(false, false, BrowserState.SigningIn, "Intranet MCP – Signing in")]
    public void Pause_and_sign_in_are_yellow(bool paused, bool signIn, BrowserState state, string tip)
    {
        Assert.Equal(Tone.Attention, ManagerStatus.Overall(Facts(state, paused: paused, signIn: signIn)));
        Assert.Equal(tip, ManagerStatus.ToolTip(Facts(state, paused: paused, signIn: signIn)));
    }

    [Fact]
    public void Missing_edge_is_red_and_wins()
    {
        var facts = Facts(BrowserState.Unavailable, "Microsoft Edge not found", waiting: 3);

        Assert.Equal(Tone.Error, ManagerStatus.Overall(facts));
        Assert.Equal("Intranet MCP – Microsoft Edge not found", ManagerStatus.ToolTip(facts));
        Assert.Equal(Tone.Error, ManagerStatus.Lines(facts)[0].Tone);
    }

    [Theory]
    [InlineData(BrowserState.Running, 2, false, false, "Running · invisible · 2 tabs open")]
    [InlineData(BrowserState.Running, 1, true, false, "Running · visible · 1 tab open")]
    [InlineData(BrowserState.Idle, 0, false, false, "Idle · starts with the next call")]
    [InlineData(BrowserState.Idle, 0, false, true, "Sign-in needed")]
    [InlineData(BrowserState.SigningIn, 0, false, false, "Sign-in window open")]
    public void Browser_text(BrowserState state, int tabs, bool show, bool signIn, string text) =>
        Assert.Equal(text, ManagerStatus.BrowserText(Facts(state, tabs: tabs, show: show, signIn: signIn)));

    [Fact]
    public void Lines_name_clients_approvals_and_new_sites()
    {
        var lines = ManagerStatus.Lines(Facts(waiting: 1, newSites: 3, clients: ["Claude Code", "VS Code"]));

        Assert.Equal(["Browser", "Clients", "Approvals", "New sites"], lines.Select(l => l.Label));
        Assert.Equal("Claude Code, VS Code", lines[1].Text);
        Assert.Equal("1 approval waiting", lines[2].Text);
        Assert.Equal("3 new sites", lines[3].Text);
        Assert.Equal(Tone.Attention, lines[3].Tone);
        Assert.Equal("None connected", ManagerStatus.Lines(Facts())[1].Text);
        Assert.Equal("1 new site", ManagerStatus.Lines(Facts(newSites: 1))[3].Text);
    }
}
