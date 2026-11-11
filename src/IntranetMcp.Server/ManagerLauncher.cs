using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace IntranetMcp.Server;

internal interface IManagerLauncher
{
    /// <summary>Starts the manager in the background. Returns false if it cannot be started.</summary>
    bool TryStart();
}

/// <summary>Starts <c>IntranetMcp.Manager.exe --background</c> from the adapter's own folder.</summary>
internal sealed partial class ManagerLauncher(ILogger<ManagerLauncher> logger) : IManagerLauncher
{
    public const string ExecutableName = "IntranetMcp.Manager.exe";

    public bool TryStart()
    {
        string path = Path.Combine(AppContext.BaseDirectory, ExecutableName);
        if (!OperatingSystem.IsWindows() || !File.Exists(path))
        {
            LogNotFound(logger, path);
            return false;
        }

        try
        {
            using Process? process = Process.Start(new ProcessStartInfo(path, "--background")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = AppContext.BaseDirectory,
            });
            LogStarted(logger, path);
            return process is not null;
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            LogStartFailed(logger, path, ex);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Manager executable not found at {Path}")]
    private static partial void LogNotFound(ILogger logger, string path);

    [LoggerMessage(Level = LogLevel.Information, Message = "Started manager {Path} --background")]
    private static partial void LogStarted(ILogger logger, string path);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not start manager {Path}")]
    private static partial void LogStartFailed(ILogger logger, string path, Exception ex);
}
