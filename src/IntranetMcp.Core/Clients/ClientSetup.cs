using System.Globalization;
using System.Text.Json.Nodes;

namespace IntranetMcp.Core.Clients;

public enum ClientKind
{
    ClaudeCode,
    ClaudeDesktop,
    OpenCode,
    VsCode,
}

/// <summary>What the page shows per client.</summary>
/// <param name="ConfiguredCommand">Program the existing entry starts; null when there is none.</param>
/// <param name="Problem">Why the file could not be read; the file is then left alone.</param>
public sealed record ClientState(ClientKind Kind, string Name, bool IsConfigured, string? ConfigPath, string? ConfiguredCommand = null, string? Problem = null)
{
    /// <summary>The entry starts an IntranetMcp.exe that is not the current one (folder moved, ui spec).</summary>
    public bool PointsElsewhere(string currentExe) =>
        IsConfigured && ConfiguredCommand is { Length: > 0 } command
        && !string.Equals(Path.GetFullPath(command), Path.GetFullPath(currentExe), StringComparison.OrdinalIgnoreCase);
}

public sealed record ClientWriteResult(string Path, string? BackupPath);

/// <summary>Folders of the signed-in user and the bridge to register.</summary>
public sealed record ClientEnvironment(string AppData, string UserProfile, string BridgeExePath);

/// <summary>
/// Registers <c>IntranetMcp.exe --stdio</c> in MCP clients (client-setup spec). Changes only the entry "intranet",
/// keeps everything else, backs the file up first and refuses invalid JSON. Same rules as the other MCP servers.
/// </summary>
public sealed class ClientSetupService(ClientEnvironment env, TimeProvider? time = null)
{
    public const string ServerName = ProductInfo.McpServerName;

    private const string FileRules =
        "Make a backup copy of the file first, change nothing else (no other servers either) and keep the JSON valid.";

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public static string DisplayName(ClientKind kind) => kind switch
    {
        ClientKind.ClaudeCode => "Claude Code",
        ClientKind.ClaudeDesktop => "Claude Desktop",
        ClientKind.VsCode => "VS Code / Copilot",
        _ => "OpenCode",
    };

    /// <summary>Client names an MCP client reports in its handshake, matched case-insensitively.</summary>
    public static bool Matches(ClientKind kind, string clientName)
    {
        ArgumentNullException.ThrowIfNull(clientName);
        var n = clientName.ToUpperInvariant();
        return kind switch
        {
            ClientKind.ClaudeCode => n.Contains("CLAUDE-CODE", StringComparison.Ordinal) || n.Contains("CLAUDE CODE", StringComparison.Ordinal),
            ClientKind.ClaudeDesktop => n.Contains("CLAUDE-AI", StringComparison.Ordinal) || n.Contains("CLAUDE DESKTOP", StringComparison.Ordinal),
            ClientKind.VsCode => n.Contains("VISUAL STUDIO CODE", StringComparison.Ordinal) || n.Contains("VSCODE", StringComparison.Ordinal) || n.Contains("COPILOT", StringComparison.Ordinal),
            _ => n.Contains("OPENCODE", StringComparison.Ordinal),
        };
    }

    public string ExePath => env.BridgeExePath;

    /// <summary>Argument of the bridge for MCP clients.</summary>
    public const string StdioSwitch = ProductInfo.StdioSwitch;

    /// <summary>The same program seen from WSL: C:\Users\… becomes /mnt/c/Users/….</summary>
    public string WslExePath => ToWslPath(ExePath);

    public static string ToWslPath(string windowsPath)
    {
        ArgumentNullException.ThrowIfNull(windowsPath);
        if (windowsPath.Length >= 3 && windowsPath[1] == ':' && windowsPath[2] is '\\' or '/')
        {
            return "/mnt/" + char.ToLowerInvariant(windowsPath[0]) + windowsPath[2..].Replace('\\', '/');
        }

        return windowsPath.Replace('\\', '/');
    }

    public string ClaudeDesktopConfig => Path.Combine(env.AppData, "Claude", "claude_desktop_config.json");

    public string VsCodeUserConfig => Path.Combine(env.AppData, "Code", "User", "mcp.json");

    public string ClaudeCodeConfig => Path.Combine(env.UserProfile, ".claude.json");

    /// <summary>OpenCode reads ~/.config/opencode/opencode.jsonc if it exists, else opencode.json (also on Windows).</summary>
    public string OpenCodeConfig
    {
        get
        {
            var folder = Path.Combine(env.UserProfile, ".config", "opencode");
            var jsonc = Path.Combine(folder, "opencode.jsonc");
            return File.Exists(jsonc) ? jsonc : Path.Combine(folder, "opencode.json");
        }
    }

    /// <summary>Command for Claude Code (user scope), as in the manual.</summary>
    public string ClaudeCodeCommand => $"claude mcp add --scope user {ServerName} -- \"{ExePath}\" {StdioSwitch}";

    public IReadOnlyList<ClientState> DetectAll() =>
        [Detect(ClientKind.ClaudeCode), Detect(ClientKind.ClaudeDesktop), Detect(ClientKind.OpenCode), Detect(ClientKind.VsCode)];

    /// <summary>Reads the client's config file; a file that cannot be read is reported and never changed.</summary>
    public ClientState Detect(ClientKind kind)
    {
        var (path, entryPath) = Entry(kind);
        if (!File.Exists(path))
        {
            return new(kind, DisplayName(kind), false, path);
        }

        try
        {
            var node = JsoncEditor.Parse(File.ReadAllText(path));
            foreach (var key in entryPath)
            {
                node = node is JsonObject obj && obj.TryGetPropertyValue(key, out var child) ? child : null;
            }

            var command = node is JsonObject entry ? CommandOf(entry["command"]) : null;
            return new(kind, DisplayName(kind), node is not null, path, command);
        }
        catch (Exception ex) when (ex is ClientConfigException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return new(kind, DisplayName(kind), false, path, Problem: ex.Message);
        }
    }

    private (string Path, string[] EntryPath) Entry(ClientKind kind) => kind switch
    {
        ClientKind.ClaudeCode => (ClaudeCodeConfig, ["mcpServers", ServerName]),
        ClientKind.ClaudeDesktop => (ClaudeDesktopConfig, ["mcpServers", ServerName]),
        ClientKind.OpenCode => (OpenCodeConfig, ["mcp", ServerName]),
        _ => (VsCodeUserConfig, ["servers", ServerName]),
    };

    /// <summary>OpenCode writes the command as an array (program and arguments).</summary>
    private static string? CommandOf(JsonNode? command) => command switch
    {
        JsonValue value when value.TryGetValue<string>(out var text) => text,
        JsonArray { Count: > 0 } array when array[0] is JsonValue first && first.TryGetValue<string>(out var program) => program,
        _ => null,
    };

    public JsonObject ClaudeCodeEntry() => new() { ["type"] = "stdio", ["command"] = ExePath, ["args"] = new JsonArray(StdioSwitch), ["env"] = new JsonObject() };

    public JsonObject ClaudeDesktopEntry() => new() { ["command"] = ExePath, ["args"] = new JsonArray(StdioSwitch) };

    public JsonObject VsCodeEntry() => new() { ["type"] = "stdio", ["command"] = ExePath, ["args"] = new JsonArray(StdioSwitch) };

    public JsonObject OpenCodeEntry() => new() { ["type"] = "local", ["command"] = new JsonArray(ExePath, StdioSwitch), ["enabled"] = true };

    /// <summary>The same entry for OpenCode inside WSL, which starts the Windows program through /mnt/c.</summary>
    public JsonObject OpenCodeWslEntry() => new() { ["type"] = "local", ["command"] = new JsonArray(WslExePath, StdioSwitch), ["enabled"] = true };

    private static string Entry(JsonObject o) => $"\"{ServerName}\": {o.ToJsonString()}";

    /// <summary>Text for "Copy" on each card.</summary>
    public string Snippet(ClientKind kind) => kind switch
    {
        ClientKind.ClaudeCode => ClaudeCodeCommand,
        ClientKind.ClaudeDesktop => $"\"mcpServers\": {{ {Entry(ClaudeDesktopEntry())} }}",
        ClientKind.OpenCode => $"\"mcp\": {{ {Entry(OpenCodeEntry())} }}",
        _ => $"\"servers\": {{ {Entry(VsCodeEntry())} }}",
    };

    /// <summary>Prompt to paste into an AI assistant that sets up the server itself. Built from the same entry the one-click write uses.</summary>
    public string Prompt(ClientKind kind) => kind switch
    {
        ClientKind.ClaudeCode =>
            $"Set up the MCP server “{ServerName}” for me: run {ClaudeCodeCommand}. If the entry already exists, " +
            $"remove it first with claude mcp remove --scope user {ServerName}. Then check with claude mcp list that “{ServerName}” is connected. " +
            "Intranet MCP Manager starts by itself when the server is used.",
        ClientKind.ClaudeDesktop =>
            $"Edit the file {ClaudeDesktopConfig}: under “mcpServers”, add or replace the entry {Entry(ClaudeDesktopEntry())}. " +
            FileRules + " Then quit and restart Claude Desktop.",
        ClientKind.OpenCode =>
            $"Edit my OpenCode config {OpenCodeConfig}: the entry {Entry(OpenCodeEntry())} must be directly under “mcp” – " +
            "add or replace it. If OpenCode runs inside WSL, use ~/.config/opencode/opencode.json there and the entry " +
            $"{Entry(OpenCodeWslEntry())} instead. " + FileRules + " Then restart OpenCode.",
        _ =>
            $"Edit my VS Code user file {VsCodeUserConfig}: under “servers”, add or replace the entry {Entry(VsCodeEntry())}. " +
            FileRules + $" Then open “MCP: List Servers” in VS Code and start “{ServerName}”.",
    };

    /// <summary>Where the setup prompt goes: the client itself, or an assistant that can edit the file.</summary>
    public static string PromptTarget(ClientKind kind) => kind switch
    {
        ClientKind.ClaudeCode => "Paste into Claude Code",
        ClientKind.ClaudeDesktop => "Paste into Claude Code (Claude Desktop cannot edit its own config)",
        ClientKind.OpenCode => "Paste into OpenCode",
        _ => "Paste into Copilot Chat in agent mode",
    };

    /// <summary>Example questions after setup ("Try it"); no real names.</summary>
    public static IReadOnlyList<string> TryIt { get; } =
    [
        "“Summarize https://wiki.example.local/display/LAB/Home.”",
        "“Search the wiki for the travel policy and list the approval steps.”",
        "“Read the newest PDF linked on the team page and give me the key dates.”",
    ];

    /// <summary>"Register": adds or replaces the entry "intranet" in the client's user configuration.</summary>
    public ClientWriteResult Register(ClientKind kind)
    {
        var (path, entryPath) = Entry(kind);
        JsonNode entry = kind switch
        {
            ClientKind.ClaudeCode => ClaudeCodeEntry(),
            ClientKind.ClaudeDesktop => ClaudeDesktopEntry(),
            ClientKind.OpenCode => OpenCodeEntry(),
            _ => VsCodeEntry(),
        };
        return WriteEntry(path, entryPath, entry);
    }

    /// <summary>"Remove": deletes the entry "intranet"; backs the file up first. Null if there was none.</summary>
    public ClientWriteResult? RemoveEntry(ClientKind kind)
    {
        var (path, entryPath) = Entry(kind);
        if (!File.Exists(path))
        {
            return null;
        }

        var original = File.ReadAllText(path);
        var updated = JsoncEditor.RemoveProperty(original, entryPath);
        return string.Equals(updated, original, StringComparison.Ordinal) ? null : Replace(path, original, updated);
    }

    /// <summary>Adds or replaces the entry; backs up an existing file; refuses invalid JSON.</summary>
    public ClientWriteResult WriteEntry(string path, IReadOnlyList<string> entryPath, JsonNode entry)
    {
        var original = File.Exists(path) ? File.ReadAllText(path) : null;
        return Replace(path, original, JsoncEditor.SetProperty(original ?? "", entryPath, entry));
    }

    private ClientWriteResult Replace(string path, string? original, string updated)
    {
        string? backup = null;
        if (original is not null)
        {
            backup = $"{path}.intranet-mcp-backup-{_time.GetLocalNow().ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)}";
            File.Copy(path, backup, overwrite: true);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".intranet-mcp-tmp";
        File.WriteAllText(tmp, updated);
        File.Move(tmp, path, overwrite: true);
        return new ClientWriteResult(path, backup);
    }
}
