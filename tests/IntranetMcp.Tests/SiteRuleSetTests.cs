using IntranetMcp.Core.Sites;

namespace IntranetMcp.Tests;

/// <summary>site-access spec: most specific rule wins, default, built-in blocks, test a URL, scopes.</summary>
public class SiteRuleSetTests
{
    private static SiteRule R(string pattern, AccessMode mode) => new(SitePattern.Parse(pattern), mode);

    private static SiteRuleSet Set(AccessMode defaultMode, params SiteRule[] rules) => new(rules, defaultMode);

    private static AccessMode Mode(SiteRuleSet set, string url) => set.Decide(new Uri(url)).Mode;

    [Fact]
    public void Exception_inside_an_allowed_site()
    {
        var set = Set(AccessMode.Ask, R("wiki.example.local", AccessMode.Allowed), R("wiki.example.local/display/HR", AccessMode.Blocked));

        Assert.Equal(AccessMode.Blocked, Mode(set, "https://wiki.example.local/display/HR/Salaries"));
        Assert.Equal(AccessMode.Allowed, Mode(set, "https://wiki.example.local/display/LAB"));
    }

    [Fact]
    public void Exact_host_beats_wildcard()
    {
        var set = Set(AccessMode.Ask, R("*.example.local", AccessMode.Blocked), R("wiki.example.local", AccessMode.Allowed));

        Assert.Equal(AccessMode.Allowed, Mode(set, "https://wiki.example.local/"));
        Assert.Equal(AccessMode.Blocked, Mode(set, "https://hr.example.local/"));
    }

    [Fact]
    public void Exact_host_beats_wildcard_even_with_a_longer_path()
    {
        var set = Set(AccessMode.Ask, R("*.example.local/a/b", AccessMode.Blocked), R("wiki.example.local", AccessMode.Allowed));

        Assert.Equal(AccessMode.Allowed, Mode(set, "https://wiki.example.local/a/b/c"));
    }

    [Fact]
    public void Wildcard_with_more_labels_wins()
    {
        var set = Set(AccessMode.Ask, R("*.example.local", AccessMode.Allowed), R("*.hr.example.local", AccessMode.Blocked));

        Assert.Equal(AccessMode.Blocked, Mode(set, "https://pay.hr.example.local/"));
        Assert.Equal(AccessMode.Allowed, Mode(set, "https://wiki.example.local/"));
    }

    [Fact]
    public void On_a_tie_the_more_restrictive_mode_wins_and_order_does_not_matter()
    {
        var a = R("wiki.example.local:8080", AccessMode.Allowed);
        var b = new SiteRule(SitePattern.Parse("wiki.example.local:8080"), AccessMode.Ask);
        var c = R("wiki.example.local:8080", AccessMode.Blocked);

        Assert.Equal(AccessMode.Blocked, Mode(Set(AccessMode.Ask, a, b, c), "https://wiki.example.local:8080/"));
        Assert.Equal(AccessMode.Blocked, Mode(Set(AccessMode.Ask, c, b, a), "https://wiki.example.local:8080/"));
        Assert.Equal(AccessMode.Ask, Mode(Set(AccessMode.Ask, a, b), "https://wiki.example.local:8080/"));
    }

    [Fact]
    public void Rule_with_port_beats_rule_without_port()
    {
        var set = Set(AccessMode.Ask, R("wiki.example.local", AccessMode.Blocked), R("wiki.example.local:8443", AccessMode.Allowed));

        Assert.Equal(AccessMode.Allowed, Mode(set, "https://wiki.example.local:8443/"));
        Assert.Equal(AccessMode.Blocked, Mode(set, "https://wiki.example.local/"));
    }

    [Fact]
    public void Fresh_install_asks_with_the_default_reason()
    {
        var decision = SiteRuleSet.Empty.Decide(new Uri("https://wiki.example.local/"));

        Assert.Equal(AccessMode.Ask, decision.Mode);
        Assert.Equal(DecisionKind.Default, decision.Kind);
        Assert.Equal("No rule for wiki.example.local – default: Ask", decision.Reason);
        Assert.Equal("default", decision.RuleText);
    }

    [Fact]
    public void Default_blocked_rejects_with_reason()
    {
        var decision = Set(AccessMode.Blocked).Decide(new Uri("https://new.example.local/"));

        Assert.Equal(AccessMode.Blocked, decision.Mode);
        Assert.Equal("Blocked: no rule for new.example.local", decision.Reason);
    }

    [Fact]
    public void Allowed_is_not_a_default() =>
        Assert.Throws<ArgumentException>(() => new SiteRuleSet([], AccessMode.Allowed));

    [Theory]
    [InlineData("http://169.254.169.254/latest/meta-data", "Blocked: link-local address")]
    [InlineData("file:///C:/Users/max/secret.txt", "Blocked: only http and https")]
    [InlineData("ftp://files.example.local/", "Blocked: only http and https")]
    [InlineData("https://max:secret@wiki.example.local/", "Blocked: user name or password in the URL")]
    [InlineData("http://localhost:8080/", "Blocked: loopback address")]
    [InlineData("http://app.localhost/", "Blocked: loopback address")]
    [InlineData("http://127.0.0.1/", "Blocked: loopback address")]
    [InlineData("http://127.1.2.3/", "Blocked: loopback address")]
    [InlineData("http://0x7f.1/", "Blocked: loopback address")]
    [InlineData("http://[::1]/", "Blocked: loopback address")]
    [InlineData("http://[::ffff:127.0.0.1]/", "Blocked: loopback address")]
    [InlineData("http://[fe80::1]/", "Blocked: link-local address")]
    [InlineData("http://0.0.0.0/", "Blocked: unspecified address")]
    public void Built_in_blocks_apply_whatever_the_rules_say(string url, string reason)
    {
        var set = Set(AccessMode.Ask, R("localhost", AccessMode.Allowed), R("169.254.169.254", AccessMode.Allowed), R("127.0.0.1", AccessMode.Allowed));

        var decision = set.Decide(new Uri(url));

        Assert.Equal(AccessMode.Blocked, decision.Mode);
        Assert.Equal(DecisionKind.BuiltIn, decision.Kind);
        Assert.Equal(reason, decision.Reason);
        Assert.Equal("built-in", decision.RuleText);
    }

    [Theory]
    [InlineData("http://10.0.0.5/")]
    [InlineData("http://[fd00::1]/")]
    [InlineData("https://wiki.example.local/")]
    public void Ordinary_hosts_are_not_built_in_blocks(string url) =>
        Assert.Null(BuiltInBlocks.Check(new Uri(url)));

    [Fact]
    public void Test_a_URL_shows_the_deciding_rule()
    {
        var set = Set(AccessMode.Ask, R("wiki.example.local", AccessMode.Allowed), R("wiki.example.local/display/HR", AccessMode.Blocked));

        Assert.Equal("Blocked – rule wiki.example.local/display/HR", set.Decide(new Uri("https://wiki.example.local/display/HR/x")).Summary);
        Assert.Equal("Allowed – rule wiki.example.local", set.Decide(new Uri("https://wiki.example.local/x")).Summary);
        Assert.Equal("Ask – default (no rule for jira.example.local)", set.Decide(new Uri("https://jira.example.local/")).Summary);
        Assert.Equal("Blocked – built-in: loopback address", set.Decide(new Uri("http://localhost/")).Summary);
        Assert.Equal("Rule wiki.example.local – Allowed", set.Decide(new Uri("https://wiki.example.local/x")).Reason);
        Assert.Equal("Blocked: rule wiki.example.local/display/HR", set.Decide(new Uri("https://wiki.example.local/display/HR")).Reason);
    }

    [Fact]
    public void Host_with_port_is_shown_with_port() =>
        Assert.Equal("No rule for wiki.example.local:8080 – default: Ask", SiteRuleSet.Empty.Decide(new Uri("http://wiki.example.local:8080/")).Reason);

    [Fact]
    public void Has_rule_for_host()
    {
        var set = Set(AccessMode.Ask, R("wiki.example.local/display", AccessMode.Allowed), R("*.corp.example.local", AccessMode.Ask));

        Assert.True(set.HasRuleFor("wiki.example.local"));
        Assert.True(set.HasRuleFor("a.corp.example.local"));
        Assert.False(set.HasRuleFor("jira.example.local"));
        Assert.Equal(AccessMode.Allowed, set.Find(SitePattern.Parse("WIKI.example.local/display"))!.Mode);
        Assert.Null(set.Find(SitePattern.Parse("wiki.example.local")));
    }

    [Fact]
    public void Scopes_offer_page_parent_paths_site_and_domain()
    {
        var scopes = RuleScopes.For(new Uri("https://wiki.example.local/display/HR/Salaries?x=1"));

        Assert.Equal(
            ["wiki.example.local/display/HR/Salaries", "wiki.example.local/display/HR", "wiki.example.local/display", "wiki.example.local", "*.example.local"],
            scopes.Select(s => s.ToString()));
        Assert.Equal([ScopeKind.Page, ScopeKind.Path, ScopeKind.Path, ScopeKind.Site, ScopeKind.Domain], scopes.Select(s => s.Kind));
    }

    [Theory]
    [InlineData("https://contoso.sharepoint.com/", "contoso.sharepoint.com")]
    [InlineData("https://wiki.example.co.uk/", "wiki.example.co.uk|*.example.co.uk")]
    [InlineData("https://example.co.uk/", "example.co.uk")]
    [InlineData("http://10.0.0.5:8080/", "10.0.0.5:8080")]
    [InlineData("http://intranet/", "intranet")]
    [InlineData("http://wiki.corp/", "wiki.corp")]
    public void Scopes_never_offer_a_public_suffix(string url, string expected) =>
        Assert.Equal(expected.Split('|'), RuleScopes.For(new Uri(url)).Select(s => s.ToString()));

    [Fact]
    public void Blocked_urls_have_no_scopes() =>
        Assert.Empty(RuleScopes.For(new Uri("http://localhost/x")));

    [Fact]
    public void Search_url_template_is_validated()
    {
        Assert.Null(SiteRule.ValidateSearchUrl(null));
        Assert.Null(SiteRule.ValidateSearchUrl("https://wiki.example.local/dosearchsite.action?queryString={query}"));
        Assert.NotNull(SiteRule.ValidateSearchUrl("https://wiki.example.local/search"));
        Assert.NotNull(SiteRule.ValidateSearchUrl("ftp://wiki.example.local/{query}"));
        Assert.NotNull(SiteRule.ValidateSearchUrl("/search?q={query}"));
    }

    [Fact]
    public void Wire_names_and_most_restrictive()
    {
        Assert.Equal("allowed", AccessMode.Allowed.ToWire());
        Assert.Equal("ask", AccessMode.Ask.ToWire());
        Assert.Equal("blocked", AccessMode.Blocked.ToWire());
        Assert.Equal(AccessMode.Blocked, AccessModes.MostRestrictive(AccessMode.Ask, AccessMode.Blocked));
        Assert.Equal(AccessMode.Ask, AccessModes.MostRestrictive(AccessMode.Ask, AccessMode.Allowed));
    }
}
