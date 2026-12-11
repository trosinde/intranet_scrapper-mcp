using System.Globalization;
using System.Text;
using IntranetMcp.Core.Access;
using IntranetMcp.Core.Sites;
using Microsoft.Data.Sqlite;

namespace IntranetMcp.Core.Audit;

/// <summary>
/// The log in %LOCALAPPDATA%\IntranetMcpData\audit.db (audit-log spec). One table; times stored as UTC ISO strings
/// so they sort and filter as text.
/// </summary>
public sealed class SqliteAuditLog : IAuditLog, IDisposable
{
    private const string Columns = "id, time_utc, client, tool, scheme, site, path, result, rule, duration_ms, size";

    private readonly string _connectionString;
    private readonly SemaphoreSlim _write = new(1, 1);

    public SqliteAuditLog(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(databasePath))!);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = false }.ToString();
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS calls (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                time_utc TEXT NOT NULL,
                client TEXT NOT NULL,
                tool TEXT NOT NULL,
                scheme TEXT NOT NULL,
                site TEXT NOT NULL,
                path TEXT NOT NULL,
                result TEXT NOT NULL,
                rule TEXT NULL,
                duration_ms INTEGER NOT NULL,
                size INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS calls_time ON calls (time_utc);
            CREATE INDEX IF NOT EXISTS calls_site ON calls (site);
            PRAGMA journal_mode = WAL;
            """;
        command.ExecuteNonQuery();
    }

    /// <summary>Raised after a record was written or records were deleted.</summary>
    public event EventHandler? Changed;

    public async Task<long> WriteAsync(AuditRecord record, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);
        long id;
        await _write.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var connection = Open();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO calls (time_utc, client, tool, scheme, site, path, result, rule, duration_ms, size)
                VALUES ($time, $client, $tool, $scheme, $site, $path, $result, $rule, $duration, $size);
                SELECT last_insert_rowid();
                """;
            command.Parameters.AddWithValue("$time", Utc(record.Time));
            command.Parameters.AddWithValue("$client", record.Client);
            command.Parameters.AddWithValue("$tool", record.Tool);
            command.Parameters.AddWithValue("$scheme", record.Scheme);
            command.Parameters.AddWithValue("$site", record.Site);
            command.Parameters.AddWithValue("$path", record.Path);
            command.Parameters.AddWithValue("$result", AuditRecord.ResultText(record.Result));
            command.Parameters.AddWithValue("$rule", (object?)record.Rule ?? DBNull.Value);
            command.Parameters.AddWithValue("$duration", record.DurationMs);
            command.Parameters.AddWithValue("$size", record.Size);
            id = (long)(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false))!;
        }
        finally
        {
            _write.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return id;
    }

    /// <summary>Newest first, at most <see cref="AuditFilter.Limit"/> rows.</summary>
    public async Task<IReadOnlyList<AuditRecord>> QueryAsync(AuditFilter filter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        await using var connection = Open();
        await using var command = connection.CreateCommand();
        var where = new List<string>();
        if (filter.From is { } from)
        {
            where.Add("time_utc >= $from");
            command.Parameters.AddWithValue("$from", Utc(from));
        }

        if (filter.To is { } to)
        {
            where.Add("time_utc < $to");
            command.Parameters.AddWithValue("$to", Utc(to));
        }

        if (!string.IsNullOrWhiteSpace(filter.Client))
        {
            where.Add("client = $client");
            command.Parameters.AddWithValue("$client", filter.Client);
        }

        if (!string.IsNullOrWhiteSpace(filter.Site))
        {
            where.Add("site = $site COLLATE NOCASE");
            command.Parameters.AddWithValue("$site", filter.Site);
        }

        if (filter.Result is { } result)
        {
            where.Add("result = $result");
            command.Parameters.AddWithValue("$result", AuditRecord.ResultText(result));
        }

        if (filter.WithoutRule)
        {
            where.Add("rule = 'default'");
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            where.Add("(instr(lower(site), $search) > 0 OR instr(lower(path), $search) > 0)");
            command.Parameters.AddWithValue("$search", filter.Search.Trim().ToLowerInvariant());
        }

        command.CommandText = $"SELECT {Columns} FROM calls"
            + (where.Count > 0 ? " WHERE " + string.Join(" AND ", where) : string.Empty)
            + " ORDER BY time_utc DESC, id DESC LIMIT $limit";
        command.Parameters.AddWithValue("$limit", Math.Clamp(filter.Limit, 1, 100_000));
        return await ReadAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Clients that appear in the log, for the filter list.</summary>
    public async Task<IReadOnlyList<string>> ClientsAsync(CancellationToken cancellationToken)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT DISTINCT client FROM calls ORDER BY client COLLATE NOCASE";
        var clients = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            clients.Add(reader.GetString(0));
        }

        return clients;
    }

    /// <summary>
    /// Sites decided only by the default that no rule covers now and that were not dismissed after their last call
    /// (audit-log spec: new sites). Most recent first.
    /// </summary>
    public async Task<IReadOnlyList<NewSite>> NewSitesAsync(SiteRuleSet rules, IReadOnlyDictionary<string, DateTimeOffset> dismissed, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(dismissed);
        await using var connection = Open();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT site, scheme, COUNT(*), MAX(time_utc) FROM calls
            WHERE rule = 'default' AND site <> ''
            GROUP BY site ORDER BY MAX(time_utc) DESC
            """;
        var sites = new List<NewSite>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var site = reader.GetString(0);
            var last = ParseUtc(reader.GetString(3));
            if (dismissed.TryGetValue(site, out var when) && when >= last)
            {
                continue;
            }

            if (Uri.TryCreate($"{reader.GetString(1)}://{site}/", UriKind.Absolute, out var url) && rules.HasRuleFor(HostNames.Of(url)))
            {
                continue;
            }

            sites.Add(new NewSite(site, reader.GetInt32(2), last));
        }

        return sites;
    }

    /// <summary>Retention (audit-log spec); returns the number of deleted records.</summary>
    public Task<int> DeleteOlderThanAsync(DateTimeOffset cutoff, CancellationToken cancellationToken) =>
        DeleteAsync("DELETE FROM calls WHERE time_utc < $cutoff", Utc(cutoff), cancellationToken);

    /// <summary>"Clear log" after confirmation.</summary>
    public Task<int> ClearAsync(CancellationToken cancellationToken) =>
        DeleteAsync("DELETE FROM calls", null, cancellationToken);

    /// <summary>The rows as CSV (RFC 4180, UTF-8); cells that a spreadsheet would run as a formula are prefixed with '.</summary>
    public static string ToCsv(IEnumerable<AuditRecord> records, SiteRuleSet rules, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(zone);
        var csv = new StringBuilder("time,client,tool,site,path,result,rule,now,duration_ms,size\r\n");
        foreach (var r in records)
        {
            var now = r.ModeNow(rules)?.ToString() ?? string.Empty;
            string[] cells =
            [
                TimeZoneInfo.ConvertTime(r.Time, zone).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                r.Client, r.Tool, r.Site, r.Path, AuditRecord.ResultText(r.Result), r.Rule ?? string.Empty, now,
                r.DurationMs.ToString(CultureInfo.InvariantCulture), r.Size.ToString(CultureInfo.InvariantCulture),
            ];
            csv.AppendJoin(',', cells.Select(Cell)).Append("\r\n");
        }

        return csv.ToString();
    }

    public void Dispose() => _write.Dispose();

    private async Task<int> DeleteAsync(string sql, string? cutoff, CancellationToken cancellationToken)
    {
        int deleted;
        await _write.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var connection = Open();
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            if (cutoff is not null)
            {
                command.Parameters.AddWithValue("$cutoff", cutoff);
            }

            deleted = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _write.Release();
        }

        if (deleted > 0)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        return deleted;
    }

    private static async Task<IReadOnlyList<AuditRecord>> ReadAsync(SqliteCommand command, CancellationToken cancellationToken)
    {
        var result = new List<AuditRecord>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            result.Add(new AuditRecord(
                ParseUtc(reader.GetString(1)),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetString(6),
                Enum.TryParse<CallResult>(reader.GetString(7), ignoreCase: true, out var r) ? r : CallResult.Error,
                reader.IsDBNull(8) ? null : reader.GetString(8),
                reader.GetInt64(9),
                reader.GetInt64(10),
                reader.GetInt64(0)));
        }

        return result;
    }

    private static string Cell(string value)
    {
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            value = "'" + value;
        }

        return value.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : value;
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    private static string Utc(DateTimeOffset value) => value.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

    private static DateTimeOffset ParseUtc(string value) =>
        DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
