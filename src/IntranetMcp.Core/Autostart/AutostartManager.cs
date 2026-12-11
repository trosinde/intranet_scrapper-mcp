namespace IntranetMcp.Core.Autostart;

/// <summary>Reads and writes one string value of the per-user autostart list (HKCU\...\Run on Windows).</summary>
public interface IAutostartStore
{
    string? Read(string name);

    void Write(string name, string value);

    void Delete(string name);
}

public enum AutostartState
{
    /// <summary>No autostart entry.</summary>
    Off,

    /// <summary>The entry starts this executable.</summary>
    On,

    /// <summary>The entry starts an executable in another folder, for example after the ZIP folder was moved.</summary>
    OtherLocation,
}

/// <summary>
/// Autostart of the manager (tray spec). The registry is the only source of truth:
/// nothing about autostart is stored in settings.json.
/// </summary>
public sealed class AutostartManager(IAutostartStore store, string valueName = ProductInfo.AutostartValueName)
{
    public static string CommandFor(string executablePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        if (!Path.IsPathFullyQualified(executablePath) || !executablePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Expected the full path of an .exe file.", nameof(executablePath));
        }

        return $"\"{executablePath}\" {ProductInfo.AutostartSwitch}";
    }

    public AutostartState GetState(string executablePath)
    {
        var current = store.Read(valueName);
        if (string.IsNullOrWhiteSpace(current))
        {
            return AutostartState.Off;
        }

        return string.Equals(current, CommandFor(executablePath), StringComparison.OrdinalIgnoreCase)
            ? AutostartState.On
            : AutostartState.OtherLocation;
    }

    /// <summary>Points the entry at <paramref name="executablePath"/>, replacing an entry for another folder.</summary>
    public void Enable(string executablePath) => store.Write(valueName, CommandFor(executablePath));

    public void Disable() => store.Delete(valueName);

    /// <summary>
    /// Removes the entry only if it starts <paramref name="executablePath"/> (uninstall of the Velopack setup);
    /// an entry of a portable copy in another folder stays. Returns whether an entry was removed.
    /// </summary>
    public bool DisableIfPointsTo(string executablePath)
    {
        if (GetState(executablePath) != AutostartState.On)
        {
            return false;
        }

        Disable();
        return true;
    }
}
