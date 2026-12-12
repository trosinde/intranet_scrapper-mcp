using System.Text.Json.Nodes;
using IntranetMcp.Core.Clients;
using IntranetMcp.Core.Hosting;

namespace IntranetMcp.Tests;

/// <summary>Change unify-client-setup: Copilot CLI, OpenCode 1.x/2.x and WSL, tool cards with CLI | Desktop toggle.</summary>
public sealed class ClientSetupFamilyTests : IDisposable
{
    private const string BothLevels = """
        { "mcp": { "intranet": { "type": "local", "command": ["IntranetMcp.exe", "--stdio"] },
          "servers": { "intranet": { "type": "local", "command": ["IntranetMcp.exe", "--stdio"] } } } }
        """;

    private readonly ClientFixture _fx = new();

    private ClientSetupService Setup => _fx.Setup;

    [Fact]
    public void Copilot_cli_entry_is_written_and_detected()
    {
        Assert.Equal(Path.Join(_fx.Root, ".copilot", "mcp-config.json"), Setup.CopilotCliConfig);
        Assert.False(Setup.Detect(ClientKind.CopilotCli).IsConfigured);
        ClientFixture.Write(Setup.CopilotCliConfig, """{ "mcpServers": { "other": { "type": "local", "command": "other.exe" } } }""");

        var result = Setup.WriteCopilotCli();

        var json = JsonNode.Parse(File.ReadAllText(Setup.CopilotCliConfig))!;
        var entry = json["mcpServers"]!["intranet"]!;
        Assert.Equal("local", (string)entry["type"]!);
        Assert.Equal(Setup.ExePath, (string)entry["command"]!);
        Assert.Equal("--stdio", (string)entry["args"]![0]!);
        Assert.Equal("*", (string)entry["tools"]![0]!);
        Assert.Equal("other.exe", (string)json["mcpServers"]!["other"]!["command"]!);
        Assert.NotNull(result.BackupPath);
        Assert.True(Setup.Detect(ClientKind.CopilotCli).IsConfigured);
    }

    [Fact]
    public void Copilot_cli_command_and_cli_detection()
    {
        Assert.Equal($"copilot mcp add intranet -- \"{Setup.ExePath}\" --stdio", Setup.CopilotCliCommand);
        Assert.Null(Setup.FindCopilotCli());
        _fx.AddCli("copilot.cmd");
        Assert.Equal(Path.Join(_fx.Bin, "copilot.cmd"), Setup.FindCopilotCli());
    }

    [Fact]
    public void Copilot_cli_missing_is_a_hint_and_writing_still_works()
    {
        var page = _fx.Page();
        var copilot = page.Tools[1].Cli;
        Assert.Equal("Copilot CLI (“copilot”) not found on PATH – copy the command or write the file.", copilot.Warning);

        copilot.Actions.Single(a => a.Text == "Write to config").Command.Execute(null);

        Assert.Equal(new ClientStatus("set up", Tone.Ok), copilot.Status);
        Assert.Equal(ClientSetupService.CopilotCliMissing, copilot.Warning);
        _fx.AddCli("copilot.exe");
        page.Refresh();
        Assert.Null(copilot.Warning);
    }

    [Fact]
    public void Opencode_new_file_gets_format_1x()
    {
        Assert.Equal(OpenCodeFormat.V1, Setup.DetectOpenCodeFormat());

        Setup.WriteOpenCode();

        var json = JsoncEditor.Parse(File.ReadAllText(Setup.OpenCodeConfig))!;
        Assert.NotNull(json["mcp"]!["intranet"]);
        Assert.Null(json["mcp"]!["servers"]);
        var state = Setup.Detect(ClientKind.OpenCode);
        Assert.True(state.IsConfigured);
        Assert.Equal("format 1.x", state.Detail);
    }

    [Fact]
    public void Opencode_1x_file_keeps_other_servers()
    {
        ClientFixture.Write(Setup.OpenCodeConfig, """{ "mcp": { "other": { "type": "local", "command": ["other"] } } }""");

        Setup.WriteOpenCode();

        var mcp = JsoncEditor.Parse(File.ReadAllText(Setup.OpenCodeConfig))!["mcp"]!;
        Assert.NotNull(mcp["intranet"]);
        Assert.NotNull(mcp["other"]);
        Assert.Null(mcp["servers"]);
    }

    [Fact]
    public void Opencode_2x_file_gets_entry_under_servers_and_keeps_others()
    {
        ClientFixture.Write(Setup.OpenCodeConfig, """
            {
              // comment stays
              "mcp": {
                "servers": {
                  "other": { "type": "local", "command": ["other"] }
                }
              }
            }
            """);
        Assert.Equal(OpenCodeFormat.V2, Setup.DetectOpenCodeFormat());

        Setup.WriteOpenCode();

        var text = File.ReadAllText(Setup.OpenCodeConfig);
        Assert.Contains("// comment stays", text, StringComparison.Ordinal);
        var json = JsoncEditor.Parse(text)!;
        Assert.Equal(Setup.ExePath, (string)json["mcp"]!["servers"]!["intranet"]!["command"]![0]!);
        Assert.NotNull(json["mcp"]!["servers"]!["other"]);
        Assert.Null(json["mcp"]!["intranet"]);
        var state = Setup.Detect(ClientKind.OpenCode);
        Assert.True(state.IsConfigured);
        Assert.Null(state.Warning);
        Assert.Equal("format 2.x", state.Detail);
        Assert.Equal(new ClientStatus("set up · format 2.x", Tone.Ok), _fx.Page().Tools[2].Cli.Status);
    }

    [Fact]
    public void Opencode_entry_on_both_levels_is_check()
    {
        ClientFixture.Write(Setup.OpenCodeConfig, BothLevels);

        var state = Setup.Detect(ClientKind.OpenCode);
        Assert.Equal("“intranet” is under “mcp” and under “mcp” → “servers” – keep one", state.Warning);
        var page = _fx.Page();
        Assert.Equal(new ClientStatus("check", Tone.Attention), page.Tools[2].Cli.Status);
        Assert.Equal(state.Warning, page.Tools[2].Cli.Warning);
        Assert.Equal(new ClientStatus("uses OpenCode config", Tone.Attention), page.Tools[2].Desktop.Status);
    }

    [Theory]
    [InlineData(@"C:\Users\max.muster\AppData\Local\IntranetMcp\current\IntranetMcp.exe", "/mnt/c/Users/max.muster/AppData/Local/IntranetMcp/current/IntranetMcp.exe")]
    [InlineData(@"D:\tools\IntranetMcp.exe", "/mnt/d/tools/IntranetMcp.exe")]
    [InlineData(@"relative\IntranetMcp.exe", "relative/IntranetMcp.exe")]
    [InlineData("/opt/x", "/opt/x")]
    public void Wsl_path_conversion(string windows, string wsl) => Assert.Equal(wsl, ClientSetupService.ToWslPath(windows));

    [Fact]
    public void Wsl_entry_uses_mnt_path()
    {
        var setup = _fx.SetupFor(@"C:\Users\max.muster\AppData\Local\IntranetMcp\current\IntranetMcp.exe");
        var entry = setup.OpenCodeWslEntry();
        Assert.Equal("/mnt/c/Users/max.muster/AppData/Local/IntranetMcp/current/IntranetMcp.exe", (string)entry["command"]![0]!);
        Assert.Equal("--stdio", (string)entry["command"]![1]!);
        Assert.True((bool)entry["enabled"]!);
    }

    [Fact]
    public void Page_has_three_tools_with_cli_first()
    {
        var page = _fx.Page();
        Assert.Equal(["Claude", "GitHub Copilot", "OpenCode"], page.Tools.Select(t => t.Name));
        Assert.Equal(
            [("Claude Code", "Claude Desktop"), ("Copilot CLI", "VS Code"), ("OpenCode", "OpenCode Desktop")],
            page.Tools.Select(t => (t.Cli.Name, t.Desktop.Name)));
        Assert.All(page.Tools, t => Assert.Same(t.Cli, t.Active));
        Assert.All(page.Tools, t => Assert.Equal(("CLI", "Desktop"), (t.Cli.Badge, t.Desktop.Badge)));

        var claude = page.Tools[0];
        var changed = new List<string?>();
        claude.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        claude.ShowDesktopCommand.Execute(null);
        Assert.True(claude.IsDesktop);
        Assert.Same(claude.Desktop, claude.Active);
        Assert.Contains(nameof(ToolCard.Active), changed);
        claude.ShowCliCommand.Execute(null);
        Assert.Same(claude.Cli, claude.Active);
    }

    [Fact]
    public void Page_actions_per_side() =>
        Assert.Equal(
            ["Run|Copy command", "Write to config", "Write to config|Copy command", "User mcp.json|Workspace .vscode/mcp.json …", "Write to config|Copy JSON"],
            _fx.Page().Cards.Select(c => string.Join('|', c.Actions.Select(a => a.Text))));

    [Fact]
    public void Page_prompt_is_folded_and_copy_works_folded()
    {
        var copilot = _fx.Page().Tools[1].Cli;
        Assert.False(copilot.IsPromptOpen);
        Assert.Equal("Show prompt", copilot.PromptToggleText);

        copilot.CopyPromptCommand!.Execute(null);
        Assert.Equal(Setup.Prompt(ClientKind.CopilotCli), _fx.Dialogs.Clipboard);
        Assert.False(copilot.IsPromptOpen);

        copilot.TogglePromptCommand.Execute(null);
        Assert.True(copilot.IsPromptOpen);
        Assert.Equal("Hide prompt", copilot.PromptToggleText);
    }

    [Fact]
    public void Page_opencode_wsl_switch()
    {
        var page = _fx.Page();
        var openCode = page.Tools[2].Cli;
        Assert.True(openCode.HasPlatformSwitch);
        Assert.True(openCode.IsWindows);
        Assert.Contains(Setup.ExePath.Replace("\\", "\\\\", StringComparison.Ordinal), openCode.Snippet, StringComparison.Ordinal);

        openCode.ShowWslCommand.Execute(null);
        Assert.True(openCode.IsWsl);
        Assert.Contains(Setup.OpenCodeWslExePath, openCode.Snippet, StringComparison.Ordinal);
        Assert.Equal("~/.config/opencode/opencode.json (in WSL) · the Manager cannot write into WSL", openCode.Location);
        Assert.Equal(Setup.OpenCodeWslPrompt(), openCode.Prompt);
        Assert.Equal(["Copy JSON"], openCode.Actions.Select(a => a.Text));
        Assert.Equal(new ClientStatus("copy to set up", Tone.Neutral), openCode.Status);

        openCode.CopyPromptCommand!.Execute(null);
        Assert.Equal(Setup.OpenCodeWslPrompt(), _fx.Dialogs.Clipboard);
        openCode.Actions[0].Command.Execute(null);
        Assert.Equal(openCode.Snippet, _fx.Dialogs.Clipboard);

        openCode.ShowWindowsCommand.Execute(null);
        Assert.Equal("not set up", openCode.Status.Text);
    }

    [Fact]
    public void Page_opencode_desktop_has_no_prompt_and_mirrors_status()
    {
        var page = _fx.Page();
        var desktop = page.Tools[2].Desktop;
        Assert.True(desktop.IsInfoOnly);
        Assert.False(desktop.HasPrompt);
        Assert.Null(desktop.Snippet);
        Assert.Equal("No config of its own: uses the configuration of the OpenCode server it connects to (Windows or WSL).", desktop.Location);
        Assert.DoesNotContain(desktop, page.Cards);
        Assert.Equal(new ClientStatus("uses OpenCode config", Tone.Neutral), desktop.Status);

        Setup.WriteOpenCode();
        page.Refresh();
        Assert.Equal(new ClientStatus("uses OpenCode config", Tone.Ok), desktop.Status);
    }

    [Fact]
    public void Page_write_reports_file_and_backup()
    {
        ClientFixture.Write(Setup.ClaudeDesktopConfig, "{}");
        var desktop = _fx.Page().Tools[0].Desktop;

        desktop.Actions[0].Command.Execute(null);

        var (kind, title, message) = Assert.Single(_fx.Dialogs.Shown);
        Assert.Equal(("info", "Added"), (kind, title));
        Assert.Contains(Setup.ClaudeDesktopConfig, message, StringComparison.Ordinal);
        Assert.Contains("Backup: claude_desktop_config.json.intranet-mcp-backup-", message, StringComparison.Ordinal);
        Assert.Equal(new ClientStatus("set up", Tone.Ok), desktop.Status);
    }

    [Fact]
    public void Page_faulty_file_is_not_changed()
    {
        ClientFixture.Write(Setup.ClaudeDesktopConfig, "{ oops");
        var desktop = _fx.Page().Tools[0].Desktop;
        Assert.Equal(new ClientStatus("File faulty", Tone.Error), desktop.Status);
        Assert.NotNull(desktop.Warning);

        desktop.Actions[0].Command.Execute(null);

        var (kind, title, message) = Assert.Single(_fx.Dialogs.Shown);
        Assert.Equal(("error", "Not added"), (kind, title));
        Assert.StartsWith("The file was not changed.", message, StringComparison.Ordinal);
        Assert.Equal("{ oops", File.ReadAllText(Setup.ClaudeDesktopConfig));
    }

    [Fact]
    public void Page_vs_code_workspace_asks_for_a_folder()
    {
        var workspace = _fx.Page().Tools[1].Desktop.Actions[1].Command;
        workspace.Execute(null);
        Assert.Empty(_fx.Dialogs.Shown);

        _fx.Dialogs.Folder = Path.Join(_fx.Root, "work");
        workspace.Execute(null);
        Assert.True(File.Exists(Path.Join(_fx.Root, "work", ".vscode", "mcp.json")));
    }

    [Fact]
    public async Task Page_run_without_the_claude_cli_reports_it()
    {
        var run = Assert.IsType<CommunityToolkit.Mvvm.Input.IAsyncRelayCommand>(_fx.Page().Tools[0].Cli.Actions[0].Command, exactMatch: false);

        await run.ExecuteAsync(null);

        Assert.Equal(("error", "Claude Code", "Claude Code CLI (“claude”) not found. Copy the command and run it in a terminal."), Assert.Single(_fx.Dialogs.Shown));
    }

    [Fact]
    public void Page_path_note_depends_on_installation()
    {
        var page = _fx.Page();
        Assert.Equal("The path stays the same after updates. Every change makes a backup of the client file first.", page.PathNoteText);
        Assert.StartsWith("Portable: the path changes when the folder is moved", _fx.Page(installed: false).PathNoteText, StringComparison.Ordinal);
        page.CopyPathCommand.Execute(null);
        Assert.Equal(Setup.ExePath, _fx.Dialogs.Clipboard);
        Assert.Equal("IntranetMcp.exe --stdio", ClientsPage.ServerCommand);
    }

    [Fact]
    public void Overview_lists_all_clients()
    {
        Setup.WriteVsCode();

        var rows = ClientRow.List(Setup.DetectAll(), ["Claude Code", "some other client"]);

        Assert.Equal(["Claude Code", "Claude Desktop", "GitHub Copilot CLI", "VS Code / Copilot", "OpenCode"], rows.Select(r => r.Name));
        Assert.Equal(["active", "not set up", "not set up", "set up", "not set up"], rows.Select(r => r.Status.Text));
        Assert.Equal([Tone.Ok, Tone.Neutral, Tone.Neutral, Tone.Ok, Tone.Neutral], rows.Select(r => r.Status.Tone));
        Assert.Equal(["stdio · connected", "not set up", "not set up", "set up · not connected", "not set up"], rows.Select(r => r.Detail));
    }

    public void Dispose() => _fx.Dispose();
}
