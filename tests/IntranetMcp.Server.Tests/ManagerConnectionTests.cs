using System.Diagnostics;
using System.Text.Json.Nodes;
using IntranetMcp.Core.Tools;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;

namespace IntranetMcp.Server.Tests;

public class ManagerConnectionTests
{
    private sealed class FakeLauncher(Func<bool> onStart) : IManagerLauncher
    {
        public int Starts;

        public bool TryStart()
        {
            Interlocked.Increment(ref Starts);
            return onStart();
        }
    }

    private static ManagerConnection Connection(string pipe, IManagerLauncher launcher, TimeSpan startup) =>
        new(new AdapterOptions { PipeName = pipe, StartupTimeout = startup, ProbeTimeout = TimeSpan.FromMilliseconds(200) },
            launcher, NullLogger<ManagerConnection>.Instance);

    private static JsonObject Args(string url) => new() { ["url"] = url };

    private static string Text(CallToolResult r) => ((TextContentBlock)r.Content[0]).Text;

    [Fact]
    public async Task Running_manager_result_is_returned_unchanged()
    {
        string pipe = TestUtil.UniquePipeName();
        await using FakeManager manager = await FakeManager.StartAsync(pipe, "intranet.corp");
        var launcher = new FakeLauncher(() => true);
        await using ManagerConnection c = Connection(pipe, launcher, TimeSpan.FromSeconds(5));

        CallToolResult r = await c.CallAsync(ToolNames.FetchPage, Args("https://intranet.corp/a"), "client-x", TestUtil.Ct);

        Assert.NotEqual(true, r.IsError);
        Assert.Equal("fake:intranet_fetch_page:https://intranet.corp/a", Text(r));
        Assert.Equal("image/png", Assert.IsType<ImageContentBlock>(r.Content[1]).MimeType);
        Assert.Equal("https://intranet.corp/a", r.StructuredContent!.Value.GetProperty("url").GetString());
        Assert.Equal(0, launcher.Starts);
    }

    [Fact]
    public async Task Connection_is_lazy_and_reused()
    {
        string pipe = TestUtil.UniquePipeName();
        await using FakeManager manager = await FakeManager.StartAsync(pipe, "intranet.corp");
        await using ManagerConnection c = Connection(pipe, new FakeLauncher(() => true), TimeSpan.FromSeconds(5));
        Assert.Equal(0, manager.Connections);

        for (int i = 0; i < 3; i++)
        {
            await c.CallAsync(ToolNames.FetchPage, Args("https://intranet.corp/"), "client-x", TestUtil.Ct);
        }

        Assert.Equal(1, manager.Connections);
        Assert.Equal(("client-x", Environment.ProcessId), manager.LastHello);
    }

    [Fact]
    public async Task Reconnects_after_manager_restart()
    {
        string pipe = TestUtil.UniquePipeName();
        await using ManagerConnection c = Connection(pipe, new FakeLauncher(() => false), TimeSpan.FromSeconds(5));

        await using (await FakeManager.StartAsync(pipe, "intranet.corp"))
        {
            Assert.NotEqual(true, (await c.CallAsync(ToolNames.FetchPage, Args("https://intranet.corp/"), null, TestUtil.Ct)).IsError);
        }

        await Task.Delay(200, TestUtil.Ct);
        await using FakeManager again = await FakeManager.StartAsync(pipe, "intranet.corp");
        Assert.NotEqual(true, (await c.CallAsync(ToolNames.FetchPage, Args("https://intranet.corp/"), null, TestUtil.Ct)).IsError);
    }

    [Fact]
    public async Task Missing_pipe_starts_manager_and_waits_for_it()
    {
        string pipe = TestUtil.UniquePipeName();
        var manager = new FakeManager(pipe, ["intranet.corp"]);
        try
        {
            var launcher = new FakeLauncher(() =>
            {
                // Manager comes up 1 s after being started, like a real process would.
                _ = Task.Delay(1000, TestUtil.Ct).ContinueWith(_ => manager.Start(), TaskScheduler.Default);
                return true;
            });
            await using ManagerConnection c = Connection(pipe, launcher, TimeSpan.FromSeconds(10));

            CallToolResult r = await c.CallAsync(ToolNames.ExtractText, Args("https://intranet.corp/"), null, TestUtil.Ct);

            Assert.NotEqual(true, r.IsError);
            Assert.Equal(1, launcher.Starts);
        }
        finally
        {
            await manager.DisposeAsync();
        }
    }

    [Fact]
    public async Task Manager_that_never_appears_gives_not_reachable_after_timeout()
    {
        var launcher = new FakeLauncher(() => true);
        await using ManagerConnection c = Connection(TestUtil.UniquePipeName(), launcher, TimeSpan.FromSeconds(2));

        var sw = Stopwatch.StartNew();
        CallToolResult r = await c.CallAsync(ToolNames.FetchPage, Args("https://intranet.corp/"), null, TestUtil.Ct);
        sw.Stop();

        Assert.True(r.IsError);
        Assert.Equal("Manager not reachable", Text(r));
        Assert.InRange(sw.Elapsed, TimeSpan.FromSeconds(1.8), TimeSpan.FromSeconds(6));
        Assert.Equal(1, launcher.Starts);
    }

    [Fact]
    public void Default_startup_wait_is_30_seconds() =>
        Assert.Equal(TimeSpan.FromSeconds(30), new AdapterOptions { PipeName = "IntranetMcp-x" }.StartupTimeout);

    [Fact]
    public async Task Manager_executable_missing_fails_fast()
    {
        await using ManagerConnection c = Connection(TestUtil.UniquePipeName(), new FakeLauncher(() => false), TimeSpan.FromSeconds(30));

        var sw = Stopwatch.StartNew();
        CallToolResult r = await c.CallAsync(ToolNames.FetchPage, Args("https://intranet.corp/"), null, TestUtil.Ct);

        Assert.Equal("Manager not reachable", Text(r));
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Parallel_calls_start_the_manager_only_once()
    {
        var launcher = new FakeLauncher(() => true);
        await using ManagerConnection c = Connection(TestUtil.UniquePipeName(), launcher, TimeSpan.FromSeconds(1));

        var sw = Stopwatch.StartNew();
        CallToolResult[] results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => c.CallAsync(ToolNames.FetchPage, Args("https://intranet.corp/"), null, TestUtil.Ct)));

        Assert.All(results, r => Assert.Equal("Manager not reachable", Text(r)));
        Assert.Equal(1, launcher.Starts);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(4), $"Parallel calls waited one after another: {sw.Elapsed}");
    }
}
