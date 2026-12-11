using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using IntranetMcp.Core.Audit;
using IntranetMcp.Core.Configuration;

namespace IntranetMcp.Manager.Hosting;

/// <summary>Hourly housekeeping: log entries older than "Keep log for" are deleted (audit-log spec).</summary>
internal sealed partial class Maintenance(SettingsStore settings, SqliteAuditLog audit, TimeProvider time, ILogger<Maintenance> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var days = settings.Current.LogRetentionDays;
                var removed = await audit.DeleteOlderThanAsync(time.GetUtcNow().AddDays(-days), stoppingToken).ConfigureAwait(false);
                LogRetention(logger, removed, days);
            }
            catch (Microsoft.Data.Sqlite.SqliteException ex)
            {
                LogRetentionFailed(logger, ex);
            }

            try
            {
                await Task.Delay(TimeSpan.FromHours(1), time, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Log retention: {Removed} entries older than {Days} days removed")]
    private static partial void LogRetention(ILogger logger, int removed, int days);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Log retention failed")]
    private static partial void LogRetentionFailed(ILogger logger, Exception exception);
}
