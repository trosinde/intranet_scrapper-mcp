using System.Text.Json.Nodes;
using IntranetMcp.Core.Clients;

namespace IntranetMcp.Tests;

/// <summary>Adding the server to MCP clients (client-setup spec): files, backup, detection.</summary>
public sealed class ClientSetupTests : IDisposable
{
    private readonly ClientFixture _fx = new();

    private ClientSetupService Setup => _fx.Setup;

    [Fact]
    public void Claude_code_entry_is_detected_and_the_command_names_the_exe()
    {
        Assert.False(Setup.Detect(ClientKind.ClaudeCode).IsConfigured);
        Assert.Equal($"claude mcp add --scope user intranet -- \"{Setup.ExePath}\" --stdio", Setup.ClaudeCodeCommand);

        // What "claude mcp add --scope user" writes.
        File.WriteAllText(Setup.ClaudeCodeConfig, new JsonObject
        {
            ["numStartups"] = 3,
            ["mcpServers"] = new JsonObject { ["intranet"] = new JsonObject { ["type"] = "stdio", ["command"] = Setup.ExePath } },
        }.ToJsonString());

        Assert.True(Setup.Detect(ClientKind.ClaudeCode).IsConfigured);
    }

    [Fact]
    public void Claude_cli_is_found_on_path()
    {
        Assert.Null(Setup.FindClaudeCli());
        _fx.AddCli("claude.cmd");
        Assert.Equal(Path.Join(_fx.Bin, "claude.cmd"), Setup.FindClaudeCli());
    }

    [Fact]
    public async Task Run_without_the_claude_cli_says_so()
    {
        var (ok, output) = await Setup.RunClaudeCodeAsync(TestContext.Current.CancellationToken);

        Assert.False(ok);
        Assert.Equal("Claude Code CLI (“claude”) not found. Copy the command and run it in a terminal.", output);
    }

    [Fact]
    public async Task Run_calls_the_claude_cli_with_the_command()
    {
        // A stand-in for the CLI that prints its arguments.
        if (OperatingSystem.IsWindows())
        {
            File.WriteAllText(Path.Join(_fx.Bin, "claude.cmd"), "@echo %*\r\n");
        }
        else
        {
            var script = Path.Join(_fx.Bin, "claude.exe");
            File.WriteAllText(script, "#!/bin/sh\necho \"$@\"\n");
            File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }

        var (ok, output) = await Setup.RunClaudeCodeAsync(TestContext.Current.CancellationToken);

        Assert.True(ok, output);
        Assert.Equal($"mcp add --scope user intranet -- {Setup.ExePath} --stdio", output.Replace("\"", "", StringComparison.Ordinal));
    }

    [Fact]
    public void Vs_code_keeps_other_entries_and_comments_and_backs_up()
    {
        const string before = "{\n  // mine\n  \"servers\": {\n    \"other\": { \"type\": \"stdio\", \"command\": \"x\" }\n  }\n}\n";
        ClientFixture.Write(Setup.VsCodeUserConfig, before);

        var result = Setup.WriteVsCode();

        Assert.Equal(before, File.ReadAllText(result.BackupPath!));
        Assert.Matches(@"mcp\.json\.intranet-mcp-backup-\d{14}$", result.BackupPath!);
        var text = File.ReadAllText(Setup.VsCodeUserConfig);
        Assert.Contains("// mine", text, StringComparison.Ordinal);
        Assert.Contains("\"other\"", text, StringComparison.Ordinal);
        Assert.True(Setup.Detect(ClientKind.VsCode).IsConfigured);
    }

    [Fact]
    public void Vs_code_workspace_file()
    {
        var workspace = Path.Join(_fx.Root, "work");

        var result = Setup.WriteVsCode(workspace);

        Assert.Equal(Path.Join(workspace, ".vscode", "mcp.json"), result.Path);
        Assert.Equal(Setup.ExePath, (string)JsonNode.Parse(File.ReadAllText(result.Path))!["servers"]!["intranet"]!["command"]!);
        Assert.False(File.Exists(Setup.VsCodeUserConfig));
    }

    [Fact]
    public void Claude_desktop_from_scratch_has_no_backup()
    {
        var result = Setup.WriteClaudeDesktop();

        Assert.Null(result.BackupPath);
        Assert.True(Setup.Detect(ClientKind.ClaudeDesktop).IsConfigured);
        Assert.Contains("\"intranet\"", File.ReadAllText(Setup.ClaudeDesktopConfig), StringComparison.Ordinal);
    }

    [Fact]
    public void OpenCode_uses_a_command_array_and_prefers_jsonc()
    {
        Assert.EndsWith("opencode.jsonc", Setup.OpenCodeConfig, StringComparison.Ordinal);
        var folder = Path.GetDirectoryName(Setup.OpenCodeConfig)!;
        ClientFixture.Write(Path.Join(folder, "opencode.json"), "{}");
        Assert.EndsWith("opencode.json", Setup.OpenCodeConfig, StringComparison.Ordinal);
        ClientFixture.Write(Path.Join(folder, "opencode.jsonc"), "{ // comment\n}");
        Assert.EndsWith("opencode.jsonc", Setup.OpenCodeConfig, StringComparison.Ordinal);

        Setup.WriteOpenCode();

        var entry = JsoncEditor.Parse(File.ReadAllText(Setup.OpenCodeConfig))!["mcp"]!["intranet"]!;
        Assert.Equal([Setup.ExePath, "--stdio"], entry["command"]!.AsArray().Select(n => (string)n!));
        Assert.Contains("// comment", File.ReadAllText(Setup.OpenCodeConfig), StringComparison.Ordinal);
        Assert.True(Setup.Detect(ClientKind.OpenCode).IsConfigured);
    }

    [Fact]
    public void Broken_config_is_reported_and_not_changed()
    {
        ClientFixture.Write(Setup.ClaudeDesktopConfig, "{ \"mcpServers\": ");

        Assert.NotNull(Setup.Detect(ClientKind.ClaudeDesktop).Problem);
        Assert.Throws<ClientConfigException>(() => Setup.WriteClaudeDesktop());
        Assert.Equal("{ \"mcpServers\": ", File.ReadAllText(Setup.ClaudeDesktopConfig));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(Setup.ClaudeDesktopConfig)!));
    }

    /// <summary>The page has no "moved" state (decision 0011): adding again writes the new path.</summary>
    [Fact]
    public void Entry_of_a_moved_folder_stays_set_up_and_adding_again_fixes_the_path()
    {
        _fx.SetupFor(Path.Join(_fx.Root, "Old zip", "IntranetMcp.exe")).WriteClaudeDesktop();
        Assert.True(Setup.Detect(ClientKind.ClaudeDesktop).IsConfigured);

        Setup.WriteClaudeDesktop();

        Assert.Equal(Setup.ExePath, (string)JsonNode.Parse(File.ReadAllText(Setup.ClaudeDesktopConfig))!["mcpServers"]!["intranet"]!["command"]!);
    }

    [Fact]
    public void An_entry_for_another_program_is_not_ours()
    {
        ClientFixture.Write(Setup.ClaudeDesktopConfig, """{ "mcpServers": { "intranet": { "command": "other.exe" } } }""");
        Assert.False(Setup.Detect(ClientKind.ClaudeDesktop).IsConfigured);
    }

    [Fact]
    public void All_clients_are_detected()
    {
        Assert.Equal([ClientKind.ClaudeCode, ClientKind.ClaudeDesktop, ClientKind.CopilotCli, ClientKind.VsCode, ClientKind.OpenCode],
            Setup.DetectAll().Select(s => s.Kind));
        Assert.All(Setup.DetectAll(), s => Assert.False(s.IsConfigured));
    }

    [Fact]
    public void Client_files_contain_no_address_or_secret()
    {
        string[] files = [Setup.WriteClaudeDesktop().Path, Setup.WriteCopilotCli().Path, Setup.WriteVsCode().Path, Setup.WriteOpenCode().Path];
        Assert.All(files, f =>
        {
            var text = File.ReadAllText(f);
            Assert.DoesNotContain("http", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("example.local", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("\"env\"", text, StringComparison.Ordinal);
            Assert.DoesNotContain("headers", text, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public void Program_path_is_shown_with_localappdata()
    {
        Assert.Equal("%LOCALAPPDATA%" + Path.Join(Path.DirectorySeparatorChar.ToString(), "IntranetMcp", "current", "IntranetMcp.exe"), Setup.ExeDisplayPath);
        var portable = Path.Join(_fx.Root, "LocalTools", "IntranetMcp.exe");
        Assert.Equal(portable, _fx.SetupFor(portable).ExeDisplayPath);
    }

    [Theory]
    [InlineData(ClientKind.ClaudeCode, "claude-code")]
    [InlineData(ClientKind.ClaudeCode, "Claude Code")]
    [InlineData(ClientKind.OpenCode, "opencode")]
    [InlineData(ClientKind.ClaudeDesktop, "claude-ai")]
    [InlineData(ClientKind.ClaudeDesktop, "Claude Desktop")]
    [InlineData(ClientKind.VsCode, "Visual Studio Code")]
    [InlineData(ClientKind.VsCode, "VS Code")]
    [InlineData(ClientKind.CopilotCli, "github-copilot-cli")]
    public void Handshake_names_match_their_client(ClientKind kind, string name)
    {
        Assert.True(ClientSetupService.Matches(kind, name));
        Assert.Equal(1, Enum.GetValues<ClientKind>().Count(k => ClientSetupService.Matches(k, name)));
    }

    public void Dispose() => _fx.Dispose();
}
