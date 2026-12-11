using IntranetMcp.Core.Sites;

namespace IntranetMcp.Tests;

/// <summary>site-access spec: site rules (pattern form, matching, invalid patterns).</summary>
public class SitePatternTests
{
    private static Uri U(string url) => new(url);

    [Fact]
    public void Exact_host_matches_any_scheme_and_path_but_not_subdomains()
    {
        var p = SitePattern.Parse("wiki.example.local");

        Assert.True(p.Matches(U("https://wiki.example.local/display/LAB/Home")));
        Assert.True(p.Matches(U("http://wiki.example.local/")));
        Assert.False(p.Matches(U("https://dev.wiki.example.local/")));
    }

    [Fact]
    public void Wildcard_host_matches_subdomains_but_not_the_domain_itself()
    {
        var p = SitePattern.Parse("*.example.local");

        Assert.True(p.Matches(U("https://jira.example.local/browse/LAB-1")));
        Assert.True(p.Matches(U("https://a.b.example.local/")));
        Assert.False(p.Matches(U("https://example.local/")));
        Assert.False(p.Matches(U("https://badexample.local/")));
    }

    [Fact]
    public void Path_matches_on_segment_boundaries()
    {
        var p = SitePattern.Parse("contoso.sharepoint.com/sites/Lab");

        Assert.True(p.Matches(U("https://contoso.sharepoint.com/sites/Lab/Shared%20Documents/a.docx")));
        Assert.True(p.Matches(U("https://contoso.sharepoint.com/sites/Lab")));
        Assert.False(p.Matches(U("https://contoso.sharepoint.com/sites/Laboratory")));
        Assert.False(p.Matches(U("https://contoso.sharepoint.com/")));
    }

    [Fact]
    public void Host_and_path_compare_case_insensitively_and_escapes_are_decoded()
    {
        var p = SitePattern.Parse("Wiki.Example.Local/Display/Team Space/");

        Assert.Equal("wiki.example.local/Display/Team Space", p.ToString());
        Assert.True(p.Matches(U("https://WIKI.example.local/display/team%20space/page")));
    }

    [Fact]
    public void Port_restricts_the_match()
    {
        var p = SitePattern.Parse("wiki.example.local:8443");

        Assert.True(p.Matches(U("https://wiki.example.local:8443/x")));
        Assert.False(p.Matches(U("https://wiki.example.local/x")));
        Assert.Equal(8443, p.Port);
    }

    [Theory]
    [InlineData("*.com")]
    [InlineData("*")]
    [InlineData("https://")]
    [InlineData("https://wiki.example.local")]
    [InlineData("wiki.example.local/page?x=1")]
    [InlineData("wiki.example.local/page#top")]
    [InlineData("wiki.*.local")]
    [InlineData("w*ki.example.local")]
    [InlineData("*.co.uk")]
    [InlineData("*.sharepoint.com")]
    [InlineData("*.de")]
    [InlineData("")]
    [InlineData("user@wiki.example.local")]
    [InlineData("wiki.example.local:99999")]
    [InlineData("wiki example.local")]
    [InlineData("-bad.example.local")]
    [InlineData("/only/path")]
    [InlineData("wiki.example.local/a*b")]
    [InlineData("*.10.0.0.1")]
    public void Invalid_patterns_are_rejected_with_a_reason(string text)
    {
        Assert.False(SitePattern.TryParse(text, out var pattern, out var error));
        Assert.Null(pattern);
        Assert.False(string.IsNullOrWhiteSpace(error));
        Assert.Throws<FormatException>(() => SitePattern.Parse(text));
    }

    [Theory]
    [InlineData("wiki.example.local", "wiki.example.local")]
    [InlineData("*.Example.Local.", "*.example.local")]
    [InlineData("10.0.0.5:8080/app", "10.0.0.5:8080/app")]
    [InlineData("[fd00::1]/x", "[fd00::1]/x")]
    [InlineData("intranet", "intranet")]
    [InlineData("bücher.example.local", "xn--bcher-kva.example.local")]
    [InlineData("wiki.example.local//a//b/", "wiki.example.local/a/b")]
    public void Valid_patterns_are_stored_in_canonical_form(string text, string canonical)
    {
        Assert.True(SitePattern.TryParse(text, out var pattern, out var error), error);
        Assert.Equal(canonical, pattern.ToString());
    }

    [Fact]
    public void IPv6_pattern_matches_its_address()
    {
        var p = SitePattern.Parse("[fd00::1]");

        Assert.True(p.Matches(U("http://[fd00::1]/x")));
    }

    [Fact]
    public void Equality_ignores_case()
    {
        Assert.Equal(SitePattern.Parse("wiki.example.local/A"), SitePattern.Parse("WIKI.example.local/a"));
        Assert.Equal(SitePattern.Parse("wiki.example.local/A").GetHashCode(), SitePattern.Parse("WIKI.example.local/a").GetHashCode());
        Assert.NotEqual(SitePattern.Parse("wiki.example.local"), SitePattern.Parse("*.wiki.example.local"));
        Assert.False(SitePattern.Parse("wiki.example.local").Equals((object?)null));
    }

    [Theory]
    [InlineData("wiki.example.local/a/b", "wiki.example.local/a", true)]
    [InlineData("wiki.example.local/a", "wiki.example.local/a/b", false)]
    [InlineData("wiki.example.local", "*.example.local", true)]
    [InlineData("*.wiki.example.local", "*.example.local", true)]
    [InlineData("*.example.local", "wiki.example.local", false)]
    [InlineData("wiki.example.local:81", "wiki.example.local", true)]
    [InlineData("wiki.example.local", "wiki.example.local:81", false)]
    public void Covered_by(string inner, string outer, bool covered) =>
        Assert.Equal(covered, SitePattern.Parse(inner).IsCoveredBy(SitePattern.Parse(outer)));

    [Fact]
    public void Relative_urls_never_match() =>
        Assert.False(SitePattern.Parse("wiki.example.local").Matches(new Uri("/x", UriKind.Relative)));
}
