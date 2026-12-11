using System.Text.Json;

namespace IntranetMcp.Core.Configuration;

/// <summary>
/// Loads and atomically saves settings.json. Thread-safe; raises <see cref="Changed"/> after every save so the
/// manager can re-publish tools and apply browser settings.
/// </summary>
public sealed class SettingsStore
{
    private readonly string _path;
    private readonly TimeProvider _time;
    private readonly Lock _gate = new();
    private AppSettings _current = Fresh();

    public SettingsStore(string path, TimeProvider time)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(time);
        _path = path;
        _time = time;
    }

    public event EventHandler? Changed;

    public string Path => _path;

    /// <summary>Set when the file could not be read at start-up and was kept as a backup.</summary>
    public string? BrokenBackup { get; private set; }

    /// <summary>A copy; change settings only through <see cref="Update"/>.</summary>
    public AppSettings Current
    {
        get
        {
            lock (_gate)
            {
                return Clone(_current);
            }
        }
    }

    public AppSettings Load()
    {
        lock (_gate)
        {
            if (!File.Exists(_path))
            {
                _current = Fresh();
                return Clone(_current);
            }

            try
            {
                var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path), JsonFiles.Options)
                    ?? throw new JsonException("settings.json is empty.");
                loaded.Normalize();
                _current = loaded;
            }
            catch (JsonException)
            {
                BrokenBackup = JsonFiles.KeepBroken(_path, _time);
                _current = Fresh();
            }

            return Clone(_current);
        }
    }

    /// <summary>Applies <paramref name="change"/> to a copy, normalizes and saves it, then raises <see cref="Changed"/>.</summary>
    public AppSettings Update(Action<AppSettings> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        AppSettings saved;
        lock (_gate)
        {
            var next = Clone(_current);
            change(next);
            next.SchemaVersion = Math.Max(next.SchemaVersion, AppSettings.CurrentSchemaVersion);
            next.Normalize();
            JsonFiles.WriteAtomic(_path, JsonSerializer.Serialize(next, JsonFiles.Options));
            _current = next;
            saved = Clone(next);
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return saved;
    }

    private static AppSettings Fresh()
    {
        var settings = new AppSettings();
        settings.Normalize();
        return settings;
    }

    private static AppSettings Clone(AppSettings settings) =>
        JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings, JsonFiles.Options), JsonFiles.Options)!;
}
