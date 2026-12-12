using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;

namespace IntranetMcp.Core.Clients;

public enum ClientKind
{
    ClaudeCode,
    ClaudeDesktop,
    OpenCode,
    VsCode,
    CopilotCli,
}

/// <summary>OpenCode 1.x keeps servers directly under "mcp", 2.x under "mcp" → "servers".</summary>
public enum OpenCodeFormat
{
    V1,
    V2,
}

/// <summary>What the client's configuration says about the entry "intranet".</summary>
/// <param name="Problem">Why the file could not be read; the file is then left alone.</param>
/// <param name="Warning">The entry works but needs a look (OpenCode: on both levels).</param>
/// <param name="Detail">OpenCode: the detected format.</param>
public sealed record ClientState(ClientKind Kind, string Name, bool IsConfigured, string? ConfigPath, string? Problem = null, string? Warning = null, string? Detail = null);

public sealed record ClientWriteResult(string Path, string? BackupPath);

/// <summary>Folders of the signed-in user and the bridge to add.</summary>
/// <param name="LocalAppData">Shown as %LOCALAPPDATA% in the program path; null shows the full path.</param>
/// <param name="SearchPath">Folders to look for the client CLIs in; null uses PATH.</param>
public sealed record ClientEnvironment(string AppData, string UserProfile, string BridgeExePath, string? LocalAppData = null, string? SearchPath = null);

/// <summary>
/// Adds <c>IntranetMcp.exe --stdio</c> to MCP clients (client-setup spec, same as AzDO MCP). Writes only the entry
/// "intranet", keeps everything else, backs the file up first and never writes sign-in data or an intranet URL.
/// </summary>
public sealed class ClientSetupService(ClientEnvironment env, TimeProvider? time = null)
{
    public const string ServerName = ProductInfo.McpServerName;

    public const string OpenCodeWslConfig = "~/.config/opencode/opencode.json";

    public const string OpenCodeDuplicateWarning = $"“{ServerName}” is under “mcp” and under “mcp” → “servers” – keep one";

    public const string CopilotCliMissing = "Copilot CLI (“copilot”) not found on PATH – copy the command or write the file.";

    /// <summary>Question to check the setup after restarting the client.</summary>
    public const string TestQuestion = "Test question after the restart: “Summarize https://wiki.example.local/display/LAB/Home.”";

    private const string FileRules =
        "Make a backup copy of the file first, change nothing else (no tokens, headers or other servers either) and keep the JSON valid.";

    private static readonly string[] CliExtensions = [".exe", ".cmd", ".bat"];

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public static string DisplayName(ClientKind kind) => kind switch
    {
        ClientKind.ClaudeCode => "Claude Code",
        ClientKind.ClaudeDesktop => "Claude Desktop",
        ClientKind.OpenCode => "OpenCode",
        ClientKind.VsCode => "VS Code / GitHub Copilot",
        ClientKind.CopilotCli => "GitHub Copilot CLI",
        _ => kind.ToString(),
    };

    /// <summary>Client names an MCP client reports in its handshake or the log shows, matched case-insensitively.</summary>
    public static bool Matches(ClientKind kind, string clientName)
    {
        ArgumentNullException.ThrowIfNull(clientName);
        bool Has(params ReadOnlySpan<string> parts)
        {
            foreach (var part in parts)
            {
                if (clientName.Contains(part, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        var vsCode = Has("visual studio code", "vscode", "vs code");
        return kind switch
        {
            ClientKind.ClaudeCode => Has("claude-code", "claude code"),
            ClientKind.ClaudeDesktop => Has("claude-ai", "claude desktop"),
            ClientKind.VsCode => vsCode,
            ClientKind.CopilotCli => !vsCode && Has("copilot"),
            _ => Has("opencode"),
        };
    }

    public string ExePath => env.BridgeExePath;

    /// <summary>The program path as shown on the page, with %LOCALAPPDATA% when it lies there.</summary>
    public string ExeDisplayPath =>
        env.LocalAppData is { Length: > 0 } local && ExePath.Length > local.Length
        && ExePath.StartsWith(local, StringComparison.OrdinalIgnoreCase) && ExePath[local.Length] is '\\' or '/'
            ? "%LOCALAPPDATA%" + ExePath[local.Length..]
            : ExePath;

    /// <summary>The same program seen from WSL: C:\Users\… becomes /mnt/c/Users/….</summary>
    public string OpenCodeWslExePath => ToWslPath(ExePath);

    public static string ToWslPath(string windowsPath)
    {
        ArgumentNullException.ThrowIfNull(windowsPath);
        if (windowsPath.Length >= 3 && char.IsAsciiLetter(windowsPath[0]) && windowsPath[1] == ':' && windowsPath[2] is '\\' or '/')
        {
            return "/mnt/" + char.ToLowerInvariant(windowsPath[0]) + windowsPath[2..].Replace('\\', '/');
        }

        return windowsPath.Replace('\\', '/');
    }

    public string ClaudeCodeConfig => Path.Join(env.UserProfile, ".claude.json");

    public string ClaudeDesktopConfig => Path.Join(env.AppData, "Claude", "claude_desktop_config.json");

    public string CopilotCliConfig => Path.Join(env.UserProfile, ".copilot", "mcp-config.json");

    public string VsCodeUserConfig => Path.Join(env.AppData, "Code", "User", "mcp.json");

    public static string VsCodeWorkspaceConfig(string folder) => Path.Join(folder, ".vscode", "mcp.json");

    /// <summary>~/.config/opencode (also on Windows): opencode.json if only that file exists, else opencode.jsonc.</summary>
    public string OpenCodeConfig
    {
        get
        {
            var folder = Path.Join(env.UserProfile, ".config", "opencode");
            var json = Path.Join(folder, "opencode.json");
            var jsonc = Path.Join(folder, "opencode.jsonc");
            return File.Exists(json) && !File.Exists(jsonc) ? json : jsonc;
        }
    }

    /// <summary>Command for Claude Code (user scope).</summary>
    public string ClaudeCodeCommand => $"claude mcp add --scope user {ServerName} -- \"{ExePath}\" {ProductInfo.StdioSwitch}";

    /// <summary>Command for GitHub Copilot CLI (user configuration).</summary>
    public string CopilotCliCommand => $"copilot mcp add {ServerName} -- \"{ExePath}\" {ProductInfo.StdioSwitch}";

    public IReadOnlyList<ClientState> DetectAll() =>
        [Detect(ClientKind.ClaudeCode), Detect(ClientKind.ClaudeDesktop), Detect(ClientKind.CopilotCli), Detect(ClientKind.VsCode), Detect(ClientKind.OpenCode)];

    /// <summary>Reads the client's config file; a file that cannot be read is reported and never changed.</summary>
    public ClientState Detect(ClientKind kind)
    {
        var path = kind switch
        {
            ClientKind.ClaudeCode => ClaudeCodeConfig,
            ClientKind.ClaudeDesktop => ClaudeDesktopConfig,
            ClientKind.CopilotCli => CopilotCliConfig,
            ClientKind.OpenCode => OpenCodeConfig,
            _ => VsCodeUserConfig,
        };
        if (!File.Exists(path))
        {
            return new(kind, DisplayName(kind), false, path);
        }

        try
        {
            var root = JsoncEditor.Parse(File.ReadAllText(path));
            if (kind == ClientKind.OpenCode)
            {
                return DetectOpenCode(root, path);
            }

            var entry = root?[kind == ClientKind.VsCode ? "servers" : "mcpServers"]?[ServerName];
            return new(kind, DisplayName(kind), PointsToServer(entry), path);
        }
        catch (Exception ex) when (IsUnreadable(ex))
        {
            return new(kind, DisplayName(kind), false, path, ex.Message);
        }
    }

    private static bool IsUnreadable(Exception ex) =>
        ex is ClientConfigException or IOException or UnauthorizedAccessException or InvalidOperationException;

    private static bool PointsToServer(JsonNode? entry) =>
        entry is not null && entry.ToJsonString().Contains(ProductInfo.BridgeExeName, StringComparison.OrdinalIgnoreCase);

    private static ClientState DetectOpenCode(JsonNode? root, string path)
    {
        var direct = PointsToServer(root?["mcp"]?[ServerName]);
        var nested = PointsToServer(root?["mcp"]?["servers"]?[ServerName]);
        return new(ClientKind.OpenCode, DisplayName(ClientKind.OpenCode), direct || nested, path,
            Warning: direct && nested ? OpenCodeDuplicateWarning : null,
            Detail: OpenCodeFormatOf(root) == OpenCodeFormat.V2 ? "format 2.x" : "format 1.x");
    }

    /// <summary>2.x when "mcp" holds an object "servers", otherwise 1.x (also for a missing file).</summary>
    public static OpenCodeFormat OpenCodeFormatOf(JsonNode? root) =>
        root?["mcp"]?["servers"] is JsonObject ? OpenCodeFormat.V2 : OpenCodeFormat.V1;

    /// <summary>Format of the OpenCode config on disk; 1.x when the file is missing or cannot be read.</summary>
    public OpenCodeFormat DetectOpenCodeFormat()
    {
        try
        {
            return File.Exists(OpenCodeConfig) ? OpenCodeFormatOf(JsoncEditor.Parse(File.ReadAllText(OpenCodeConfig))) : OpenCodeFormat.V1;
        }
        catch (Exception ex) when (IsUnreadable(ex))
        {
            return OpenCodeFormat.V1;
        }
    }

    public static IReadOnlyList<string> OpenCodeEntryPath(OpenCodeFormat format) =>
        format == OpenCodeFormat.V2 ? ["mcp", "servers", ServerName] : ["mcp", ServerName];

    public JsonObject ClaudeDesktopEntry() => new() { ["command"] = ExePath, ["args"] = new JsonArray(ProductInfo.StdioSwitch) };

    public JsonObject CopilotCliEntry() => new()
    {
        ["type"] = "local",
        ["command"] = ExePath,
        ["args"] = new JsonArray(ProductInfo.StdioSwitch),
        ["tools"] = new JsonArray("*"),
    };

    public JsonObject VsCodeEntry() => new() { ["type"] = "stdio", ["command"] = ExePath, ["args"] = new JsonArray(ProductInfo.StdioSwitch) };

    public JsonObject OpenCodeEntry() => OpenCodeEntry(ExePath);

    /// <summary>The same entry for OpenCode inside WSL, which starts the Windows program through /mnt/c.</summary>
    public JsonObject OpenCodeWslEntry() => OpenCodeEntry(OpenCodeWslExePath);

    private static JsonObject OpenCodeEntry(string exe) =>
        new() { ["type"] = "local", ["command"] = new JsonArray(exe, ProductInfo.StdioSwitch), ["enabled"] = true };

    public ClientWriteResult WriteClaudeDesktop() => WriteEntry(ClaudeDesktopConfig, ["mcpServers", ServerName], ClaudeDesktopEntry());

    public ClientWriteResult WriteCopilotCli() => WriteEntry(CopilotCliConfig, ["mcpServers", ServerName], CopilotCliEntry());

    /// <summary>Writes the user file, or .vscode/mcp.json of a workspace folder.</summary>
    public ClientWriteResult WriteVsCode(string? workspaceFolder = null) =>
        WriteEntry(workspaceFolder is null ? VsCodeUserConfig : VsCodeWorkspaceConfig(workspaceFolder), ["servers", ServerName], VsCodeEntry());

    /// <summary>Writes into the level of the format the existing file uses; other servers stay where they are.</summary>
    public ClientWriteResult WriteOpenCode() => WriteEntry(OpenCodeConfig, OpenCodeEntryPath(DetectOpenCodeFormat()), OpenCodeEntry());

    /// <summary>
    /// Prompt to paste into an AI assistant that sets up the server itself. Built from the same entry the one-click
    /// write uses; contains no sign-in data, intranet URL or site name.
    /// </summary>
    public string Prompt(ClientKind kind) => kind switch
    {
        ClientKind.ClaudeCode =>
            $"Set up the MCP server “{ServerName}” for me: run {ClaudeCodeCommand}. If the entry already exists, " +
            $"remove it first with claude mcp remove --scope user {ServerName}. Then check with claude mcp list that “{ServerName}” is connected. " +
            $"Do not add any tokens or sign-in data – {ProductInfo.DisplayName} manages them.",
        ClientKind.ClaudeDesktop =>
            $"Edit the file {ClaudeDesktopConfig}: under “mcpServers”, add or replace the entry {Entry(ClaudeDesktopEntry())}. " +
            FileRules + " Then quit and restart Claude Desktop.",
        ClientKind.OpenCode => OpenCodePrompt(OpenCodeConfig, OpenCodeEntry()),
        ClientKind.CopilotCli =>
            $"Set up the MCP server “{ServerName}” for me: run {CopilotCliCommand}. If an entry with this name already exists in " +
            $"~/.copilot/mcp-config.json, replace it. Then check with copilot mcp list that “{ServerName}” is listed. " +
            $"Do not add any tokens, sign-in data or headers – {ProductInfo.DisplayName} manages them.",
        _ =>
            $"Edit my VS Code user file {VsCodeUserConfig}: under “servers”, add or replace the entry {Entry(VsCodeEntry())}. " +
            FileRules + $" Then open “MCP: List Servers” in VS Code and start “{ServerName}”.",
    };

    /// <summary>Prompt for OpenCode running in WSL; the program path is the /mnt/… path.</summary>
    public string OpenCodeWslPrompt() => OpenCodePrompt(OpenCodeWslConfig + " in WSL", OpenCodeWslEntry());

    private static string OpenCodePrompt(string file, JsonObject entry) =>
        $"First run opencode --version. Then edit the file {file} (or opencode.jsonc next to it if that exists): with OpenCode 1.x the entry " +
        "belongs directly under “mcp”, with OpenCode 2.x under “mcp” → “servers”. " +
        $"Add or replace the entry {Entry(entry)} there. Do not move other servers between the two levels. " +
        FileRules + " Then restart OpenCode.";

    private static string Entry(JsonObject o) => $"\"{ServerName}\": {o.ToJsonString()}";

    /// <summary>Who the prompt is for.</summary>
    public static string PromptTarget(ClientKind kind) => kind switch
    {
        ClientKind.ClaudeCode => "Paste into Claude Code",
        ClientKind.ClaudeDesktop => "for an assistant with file access (e.g. Claude Code)",
        ClientKind.OpenCode => "Paste into OpenCode",
        ClientKind.CopilotCli => "Paste into Copilot CLI",
        _ => "Paste into Copilot Chat in agent mode",
    };

    /// <summary>Adds or replaces the entry; backs up an existing file; refuses invalid JSON.</summary>
    public ClientWriteResult WriteEntry(string path, IReadOnlyList<string> entryPath, JsonNode entry)
    {
        var exists = File.Exists(path);
        var updated = JsoncEditor.SetProperty(exists ? File.ReadAllText(path) : "", entryPath, entry);

        string? backup = null;
        if (exists)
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

    /// <summary>Finds the Claude Code CLI on PATH (claude.exe or claude.cmd).</summary>
    public string? FindClaudeCli() => FindCli("claude");

    /// <summary>Finds the GitHub Copilot CLI on PATH (copilot.exe or copilot.cmd).</summary>
    public string? FindCopilotCli() => FindCli("copilot");

    private string? FindCli(string command)
    {
        var path = env.SearchPath ?? Environment.GetEnvironmentVariable("PATH") ?? "";
        return (from folder in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                from extension in CliExtensions
                select Path.Join(folder.Trim('"'), command + extension)).FirstOrDefault(File.Exists);
    }

    /// <summary>Runs "claude mcp add …". Returns (success, output).</summary>
    public async Task<(bool Ok, string Output)> RunClaudeCodeAsync(CancellationToken cancellationToken = default)
    {
        if (FindClaudeCli() is not { } cli)
        {
            return (false, "Claude Code CLI (“claude”) not found. Copy the command and run it in a terminal.");
        }

        var start = new ProcessStartInfo(cli)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in new[] { "mcp", "add", "--scope", "user", ServerName, "--", ExePath, ProductInfo.StdioSwitch })
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException("claude could not be started.");
        var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var error = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        var text = (await output.ConfigureAwait(false) + await error.ConfigureAwait(false)).Trim();
        return (process.ExitCode == 0, text);
    }
}
