using System.Globalization;
using System.IO;
using IntranetMcp.Core;
using Serilog;
using Serilog.Events;

namespace IntranetMcp.Manager.Hosting;

/// <summary>Technical log in <c>logs\</c>: daily files, 14 kept. Never page content, search terms, cookies or tokens.</summary>
internal static class ManagerLogging
{
    public const int RetainedFiles = 14;

    public static Serilog.ILogger Create(AppPaths paths) =>
        new LoggerConfiguration()
            .MinimumLevel.Information()
            // The SDK logs message payloads at debug level; payloads hold page content.
            .MinimumLevel.Override("ModelContextProtocol", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .WriteTo.File(
                Path.Combine(paths.LogDirectory, "manager-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: RetainedFiles,
                formatProvider: CultureInfo.InvariantCulture)
            .CreateLogger();
}
