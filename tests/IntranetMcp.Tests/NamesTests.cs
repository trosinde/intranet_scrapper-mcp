using IntranetMcp.Core;

namespace IntranetMcp.Tests;

public class NamesTests
{
    private const string Sid = "S-1-5-21-1004336348-1177238915-682003330-512";

    [Fact]
    public void Pipe_name_contains_the_user_sid()
    {
        Assert.Equal($"IntranetMcp.{Sid}", UserScope.PipeName(Sid));
    }

    [Fact]
    public void Test_instance_gets_its_own_pipe_and_mutex()
    {
        Assert.Equal($"IntranetMcp.{Sid}.it-1", UserScope.PipeName(Sid, "it-1"));
        Assert.Equal($@"Local\IntranetMcpManager.{Sid}.it-1", UserScope.ManagerMutexName(Sid, "it-1"));
    }

    [Fact]
    public void Mutex_is_session_local()
    {
        Assert.StartsWith(@"Local\", UserScope.ManagerMutexName(Sid), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Administrator")]
    [InlineData("S-1-5-21-1\\..\\x")]
    public void Rejects_values_that_are_not_a_sid(string sid)
    {
        Assert.Throws<ArgumentException>(() => UserScope.PipeName(sid));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("  ", null)]
    [InlineData(" it-7 ", "it-7")]
    public void Instance_name_is_optional_and_trimmed(string? raw, string? expected)
    {
        Assert.Equal(expected, InstanceName.Parse(raw));
    }

    [Theory]
    [InlineData("a b")]
    [InlineData("..\\evil")]
    [InlineData("name_with_underscore")]
    [InlineData("123456789012345678901234567890123")]
    public void Instance_name_rejects_unsafe_values(string raw)
    {
        Assert.Throws<ArgumentException>(() => InstanceName.Parse(raw));
    }

    [Fact]
    public void Instance_name_is_read_from_the_environment()
    {
        var before = Environment.GetEnvironmentVariable(InstanceName.EnvironmentVariable);
        try
        {
            Environment.SetEnvironmentVariable(InstanceName.EnvironmentVariable, "env-test");
            Assert.Equal("env-test", InstanceName.FromEnvironment());
        }
        finally
        {
            Environment.SetEnvironmentVariable(InstanceName.EnvironmentVariable, before);
        }
    }
}
