using IntranetMcp.Browser;
using IntranetMcp.Core;

namespace IntranetMcp.Tests;

public class AppPathsTests
{
    private static readonly string Local = Path.Combine(Path.GetTempPath(), "local");

    [Fact]
    public void Files_live_in_the_data_folder()
    {
        var paths = AppPaths.FromRoot(Local);
        var data = Path.Combine(Local, "IntranetMcpData");

        Assert.Equal(data, paths.DataDirectory);
        Assert.Equal(Path.Combine(data, "settings.json"), paths.SettingsFile);
        Assert.Equal(Path.Combine(data, "sites.json"), paths.SitesFile);
        Assert.Equal(Path.Combine(data, "audit.db"), paths.AuditDatabase);
        Assert.Equal(Path.Combine(data, "logs"), paths.LogDirectory);
        Assert.Equal(Path.Combine(data, "browser-profile"), paths.BrowserProfileDirectory);
    }

    [Fact]
    public void Data_folder_is_not_the_installer_folder()
    {
        // Velopack installs into %LOCALAPPDATA%\IntranetMcp and deletes it on uninstall; rules and log must survive.
        var paths = AppPaths.FromRoot(Local);

        Assert.NotEqual(Path.Combine(Local, ProductInfo.InstallFolderName), paths.DataDirectory);
    }

    [Fact]
    public void Override_wins_over_the_profile()
    {
        var temp = Path.Combine(Path.GetTempPath(), "intranetmcp-test");

        var paths = AppPaths.FromRoot(Local, temp);

        Assert.Equal(Path.GetFullPath(temp), paths.DataDirectory);
    }

    [Fact]
    public void Current_user_paths_end_in_the_data_folder_unless_overridden()
    {
        var paths = AppPaths.ForCurrentUser();
        var expected = Environment.GetEnvironmentVariable(ProductInfo.DataEnvironmentVariable) is { Length: > 0 } dir
            ? Path.GetFileName(Path.GetFullPath(dir))
            : ProductInfo.DataFolderName;

        Assert.Equal(expected, Path.GetFileName(paths.DataDirectory));
    }

    [Fact]
    public void Empty_root_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => AppPaths.FromRoot(" "));
    }

    [Fact]
    public void Edge_is_used_through_its_playwright_channel()
    {
        Assert.Equal("msedge", EdgeBrowser.Channel);
    }
}
