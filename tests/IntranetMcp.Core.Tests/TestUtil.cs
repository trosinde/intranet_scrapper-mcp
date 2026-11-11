using System.Collections.Concurrent;
using IntranetMcp.Core.Ipc;
using Microsoft.Extensions.Logging;

namespace IntranetMcp.Core.Tests;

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

internal sealed class ListLogger<T> : ILogger<T>
{
    public ConcurrentQueue<string> Messages { get; } = new();

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        Messages.Enqueue(formatter(state, exception));
}
