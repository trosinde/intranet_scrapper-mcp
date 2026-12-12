using IntranetMcp.Core.Access;
using IntranetMcp.Core.Audit;
using IntranetMcp.Core.Sites;

namespace IntranetMcp.Tests;

/// <summary>browser-session spec, "Sign in" per site: where the window opens.</summary>
public class SignInStartTests
{
    [Theory]
    [InlineData("partner.example.com", AccessMode.Allowed, "https://partner.example.com/")]
    [InlineData("partner.example.com", AccessMode.Ask, "https://partner.example.com/")]
    [InlineData("wiki.example.local:8443/display/LAB", AccessMode.Allowed, "https://wiki.example.local:8443/display/LAB/")]
    [InlineData("[fd00::1]", AccessMode.Allowed, "https://[fd00::1]/")]
    [InlineData("*.example.local", AccessMode.Allowed, null)]
    [InlineData("hr.example.local", AccessMode.Blocked, null)]
    [InlineData("localhost", AccessMode.Allowed, null)]
    public void Start_of_a_rule(string pattern, AccessMode mode, string? expected) =>
        Assert.Equal(expected, SignInStart.For(new SiteRule(SitePattern.Parse(pattern), mode))?.AbsoluteUri);

    [Theory]
    [InlineData("https", "wiki.example.local", "/display/LAB", "https://wiki.example.local/display/LAB")]
    [InlineData("http", "wiki.example.local:8080", "/a?…", "http://wiki.example.local:8080/a")]
    [InlineData("https", "wiki.example.local", "/a?token=1", "https://wiki.example.local/a")]
    [InlineData("https", "localhost", "/a", null)]
    [InlineData("", "", "", null)]
    public void Start_of_a_log_row(string scheme, string site, string path, string? expected)
    {
        var record = new AuditRecord(DateTimeOffset.UnixEpoch, "client", "tool", scheme, site, path, CallResult.Error, null, 1, 0);

        Assert.Equal(expected, SignInStart.For(record)?.AbsoluteUri);
    }
}
