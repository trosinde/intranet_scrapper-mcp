using IntranetMcp.Core.Ipc;

namespace IntranetMcp.Core.Tests;

public class PipeNamesTests
{
    [Fact]
    public void Name_contains_the_sid()
    {
        const string sid = "S-1-5-21-1004336348-1177238915-682003330-512";
        Assert.Equal("IntranetMcp-" + sid, PipeNames.ForUser(sid));
        Assert.True(PipeNames.IsValid(PipeNames.ForUser(sid)));
    }

    [Fact]
    public void Different_users_get_different_names() =>
        Assert.NotEqual(PipeNames.ForUser("S-1-5-21-1-2-3-1001"), PipeNames.ForUser("S-1-5-21-1-2-3-1002"));

    [Theory]
    [InlineData("eu\\rosin", "IntranetMcp-eu_rosin")]
    [InlineData("a/b c", "IntranetMcp-a_b_c")]
    public void Unsafe_characters_are_replaced(string user, string expected) =>
        Assert.Equal(expected, PipeNames.ForUser(user));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("OtherProduct-S-1-5")]
    [InlineData("IntranetMcp-..\\..\\x")]
    [InlineData("IntranetMcp-a b")]
    public void Invalid_names_are_rejected(string? name) => Assert.False(PipeNames.IsValid(name));
}
