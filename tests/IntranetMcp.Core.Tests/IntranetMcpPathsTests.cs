namespace IntranetMcp.Core.Tests;

public class IntranetMcpPathsTests
{
    [Fact]
    public void Data_lives_outside_the_install_root()
    {
        IntranetMcpPaths p = IntranetMcpPaths.ForCurrentUser();
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        string installRoot = Path.Combine(localAppData, "IntranetMcp") + Path.DirectorySeparatorChar;

        Assert.Equal(Path.Combine(localAppData, "IntranetMcpData"), p.Root);
        Assert.All(new[] { p.ConfigFile, p.Downloads, p.EdgeProfile, p.Logs },
            path => Assert.False(path.StartsWith(installRoot, StringComparison.OrdinalIgnoreCase), path));
    }

    [Fact]
    public void Layout_below_the_data_root()
    {
        var p = new IntranetMcpPaths(Path.Combine(Path.GetTempPath(), "imcp"));
        Assert.Equal(Path.Combine(p.Root, "config.json"), p.ConfigFile);
        Assert.Equal(Path.Combine(p.Root, "downloads"), p.Downloads);
        Assert.Equal(Path.Combine(p.Root, "edge-profile"), p.EdgeProfile);
        Assert.Equal(Path.Combine(p.Root, "logs"), p.Logs);
    }
}
