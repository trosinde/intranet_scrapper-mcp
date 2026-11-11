using IntranetMcp.Core.Configuration;
using IntranetMcp.Core.Security;

namespace IntranetMcp.Core.Tests;

public class HostAllowlistTests
{
    private static HostAllowlist List(params string[] patterns) => new(patterns.Select(HostPattern.Parse));

    [Fact]
    public void Default_list_is_empty_and_blocks_everything()
    {
        HostAllowlist list = HostAllowlist.FromConfig(new IntranetMcpConfig());
        Assert.Empty(list.Patterns);
        HostCheckResult r = list.Check("https://intranet.corp/page");
        Assert.False(r.IsAllowed);
        Assert.Equal("Host not allowed: intranet.corp", r.Message);
    }

    [Fact]
    public void Unlisted_host_message_names_the_host()
    {
        HostCheckResult r = List("intranet.corp").Check("https://example.org/page");
        Assert.Equal(HostCheckOutcome.HostNotAllowed, r.Outcome);
        Assert.Equal("Host not allowed: example.org", r.Message);
        Assert.Equal("example.org", r.Host);
    }

    [Theory]
    [InlineData("https://intranet.corp/page")]
    [InlineData("http://intranet.corp/")]
    [InlineData("https://INTRANET.Corp/x")]
    [InlineData("https://intranet.corp./x")]
    [InlineData("https://intranet.corp:8443/x")]
    public void Exact_host_matches_case_insensitive_trailing_dot_any_port(string url) =>
        Assert.True(List("intranet.corp").Check(url).IsAllowed);

    [Theory]
    [InlineData("https://intranet.corp.evil.org/")]
    [InlineData("https://evilintranet.corp/")]
    [InlineData("https://sub.intranet.corp/")]
    public void Exact_host_does_not_match_lookalikes_or_subdomains(string url) =>
        Assert.False(List("intranet.corp").Check(url).IsAllowed);

    [Theory]
    [InlineData("https://wiki.corp.example/", true)]
    [InlineData("https://a.b.corp.example/", true)]
    [InlineData("https://corp.example/", false)]
    [InlineData("https://xcorp.example/", false)]
    [InlineData("https://corp.example.evil.org/", false)]
    public void Wildcard_matches_subdomains_only(string url, bool allowed) =>
        Assert.Equal(allowed, List("*.corp.example").Check(url).IsAllowed);

    [Theory]
    [InlineData("https://intranet.corp:8443/", true)]
    [InlineData("https://intranet.corp/", false)]
    [InlineData("http://intranet.corp:8080/", false)]
    public void Pattern_with_port_matches_only_that_port(string url, bool allowed) =>
        Assert.Equal(allowed, List("intranet.corp:8443").Check(url).IsAllowed);

    [Fact]
    public void Default_ports_are_compared_explicitly()
    {
        Assert.True(List("intranet.corp:443").Check("https://intranet.corp/").IsAllowed);
        Assert.False(List("intranet.corp:443").Check("http://intranet.corp/").IsAllowed);
    }

    [Theory]
    [InlineData("bücher.example", "https://xn--bcher-kva.example/")]
    [InlineData("xn--bcher-kva.example", "https://bücher.example/")]
    [InlineData("BÜCHER.example", "https://bücher.example/")]
    [InlineData("*.bücher.example", "https://wiki.xn--bcher-kva.example/")]
    public void Idn_hosts_match_in_unicode_and_punycode(string pattern, string url) =>
        Assert.True(List(pattern).Check(url).IsAllowed);

    [Fact]
    public void Idn_lookalike_is_not_matched() =>
        Assert.False(List("paypal.corp").Check("https://pаypal.corp/").IsAllowed); // Cyrillic 'а'

    [Fact]
    public void Ip_addresses_match_exactly()
    {
        Assert.True(List("10.1.2.3").Check("http://10.1.2.3/x").IsAllowed);
        Assert.False(List("10.1.2.3").Check("http://10.1.2.4/x").IsAllowed);
        Assert.True(List("[fd00::1]:8080").Check("http://[fd00:0::1]:8080/").IsAllowed);
        Assert.False(List("[fd00::1]:8080").Check("http://[fd00::1]:8081/").IsAllowed);
    }

    [Theory]
    [InlineData("file:///C:/Windows/win.ini", HostCheckOutcome.UnsupportedScheme)]
    [InlineData("ftp://intranet.corp/x", HostCheckOutcome.UnsupportedScheme)]
    [InlineData("javascript:alert(1)", HostCheckOutcome.UnsupportedScheme)]
    [InlineData("not a url", HostCheckOutcome.InvalidUrl)]
    [InlineData("", HostCheckOutcome.InvalidUrl)]
    [InlineData(null, HostCheckOutcome.InvalidUrl)]
    public void Non_http_or_invalid_urls_are_rejected(string? url, HostCheckOutcome expected) =>
        Assert.Equal(expected, List("intranet.corp").Check(url).Outcome);

    [Fact]
    public void Relative_url_is_rejected() =>
        Assert.False(List("intranet.corp").Check("/relative/path").IsAllowed); // file:// on Unix, invalid on Windows

    [Fact]
    public void Userinfo_does_not_fool_the_host_check()
    {
        Assert.False(List("intranet.corp").Check("https://intranet.corp@evil.org/").IsAllowed);
        Assert.True(List("intranet.corp").Check("https://user@intranet.corp/").IsAllowed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("*")]
    [InlineData("*.")]
    [InlineData("*.com")]
    [InlineData("*.*.corp")]
    [InlineData("intra*.corp")]
    [InlineData("https://intranet.corp")]
    [InlineData("intranet.corp/path")]
    [InlineData("user@intranet.corp")]
    [InlineData("intranet.corp:0")]
    [InlineData("intranet.corp:70000")]
    [InlineData("intranet.corp:abc")]
    [InlineData("fd00::1")]
    [InlineData("*.10.0.0.1")]
    [InlineData("intra net.corp")]
    [InlineData("a..b")]
    public void Invalid_patterns_are_rejected(string pattern)
    {
        Assert.False(HostPattern.TryParse(pattern, out _, out string? error));
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Theory]
    [InlineData("intranet.corp", "intranet.corp")]
    [InlineData(" Intranet.Corp. ", "intranet.corp")]
    [InlineData("*.Corp.Example:8443", "*.corp.example:8443")]
    [InlineData("bücher.example", "xn--bcher-kva.example")]
    [InlineData("localhost", "localhost")]
    public void Patterns_are_normalized(string pattern, string normalized) =>
        Assert.Equal(normalized, HostPattern.Parse(pattern).ToString());
}
