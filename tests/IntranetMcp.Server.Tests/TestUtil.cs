using IntranetMcp.Core.Ipc;

namespace IntranetMcp.Server.Tests;

internal static class TestUtil
{
    public static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static string UniquePipeName() => PipeNames.ForUser("test-" + Guid.NewGuid().ToString("N")[..12]);

    public static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "IntranetMcp.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
