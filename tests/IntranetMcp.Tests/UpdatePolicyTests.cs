using IntranetMcp.Core.Updates;

namespace IntranetMcp.Tests;

public class UpdatePolicyTests
{
    [Theory]
    [InlineData("0.3.0-rc.1", true)]
    [InlineData("0.3.0", false)]
    [InlineData("", false)]
    public void Prerelease_installation_follows_prereleases(string installed, bool expected)
    {
        Assert.Equal(expected, UpdatePolicy.IncludePrereleases(installed));
    }

    [Fact]
    public void Running_manager_checks_every_six_hours()
    {
        Assert.Equal(TimeSpan.FromHours(6), UpdatePolicy.CheckInterval);
    }
}
