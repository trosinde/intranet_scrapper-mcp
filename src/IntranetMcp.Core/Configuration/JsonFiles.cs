using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IntranetMcp.Core.Configuration;

/// <summary>JSON options and the atomic write shared by settings.json and sites.json.</summary>
public static class JsonFiles
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DictionaryKeyPolicy = null,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Temp file in the same folder, then replace: a crash leaves the old or the new file, never half of one.</summary>
    public static void WriteAtomic(string path, string content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + "." + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture) + ".tmp";
        File.WriteAllText(temp, content);
        try
        {
            if (File.Exists(path))
            {
                File.Replace(temp, path, destinationBackupFileName: null, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(temp, path);
            }
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }

    /// <summary>Moves an unreadable file aside so the app can start with defaults; returns the backup path.</summary>
    public static string KeepBroken(string path, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        var backup = $"{path}.broken-{time.GetUtcNow().ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)}";
        File.Move(path, backup, overwrite: true);
        return backup;
    }
}
