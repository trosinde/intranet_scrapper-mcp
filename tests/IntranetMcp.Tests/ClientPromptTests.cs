using IntranetMcp.Core.Clients;

namespace IntranetMcp.Tests;

/// <summary>Setup prompts and test question (client-setup spec); same pattern as AzDO MCP.</summary>
public sealed class ClientPromptTests : IDisposable
{
    private static readonly ClientKind[] All = [ClientKind.ClaudeCode, ClientKind.ClaudeDesktop, ClientKind.CopilotCli, ClientKind.VsCode, ClientKind.OpenCode];

    private readonly ClientFixture _fx = new();

    private ClientSetupService Setup => _fx.Setup;

    [Fact]
    public void Claude_code_prompt_runs_add_and_checks_list()
    {
        var p = Setup.Prompt(ClientKind.ClaudeCode);
        Assert.Contains(Setup.ClaudeCodeCommand, p, StringComparison.Ordinal);
        Assert.Contains("claude mcp remove --scope user intranet", p, StringComparison.Ordinal);
        Assert.Contains("claude mcp list", p, StringComparison.Ordinal);
        Assert.Equal("Paste into Claude Code", ClientSetupService.PromptTarget(ClientKind.ClaudeCode));
    }

    [Fact]
    public void Opencode_prompt_checks_version_and_keeps_both_formats()
    {
        var p = Setup.Prompt(ClientKind.OpenCode);
        Assert.StartsWith("First run opencode --version.", p, StringComparison.Ordinal);
        Assert.Contains(Setup.OpenCodeConfig, p, StringComparison.Ordinal);
        Assert.Contains("\"intranet\": " + Setup.OpenCodeEntry().ToJsonString(), p, StringComparison.Ordinal);
        Assert.Contains("\"type\":\"local\"", p, StringComparison.Ordinal);
        Assert.Contains("with OpenCode 1.x the entry belongs directly under “mcp”", p, StringComparison.Ordinal);
        Assert.Contains("with OpenCode 2.x under “mcp” → “servers”", p, StringComparison.Ordinal);
        Assert.Contains("Do not move other servers between the two levels.", p, StringComparison.Ordinal);
        Assert.Contains("backup copy", p, StringComparison.Ordinal);
        Assert.Equal("Paste into OpenCode", ClientSetupService.PromptTarget(ClientKind.OpenCode));
    }

    [Fact]
    public void Opencode_wsl_prompt_uses_mnt_path()
    {
        var p = Setup.OpenCodeWslPrompt();
        Assert.Contains("~/.config/opencode/opencode.json in WSL", p, StringComparison.Ordinal);
        Assert.Contains(Setup.OpenCodeWslExePath, p, StringComparison.Ordinal);
        Assert.Contains("opencode --version", p, StringComparison.Ordinal);
    }

    [Fact]
    public void Copilot_cli_prompt_runs_add_and_checks_list()
    {
        var p = Setup.Prompt(ClientKind.CopilotCli);
        Assert.Contains(Setup.CopilotCliCommand, p, StringComparison.Ordinal);
        Assert.Contains("~/.copilot/mcp-config.json", p, StringComparison.Ordinal);
        Assert.Contains("copilot mcp list", p, StringComparison.Ordinal);
        Assert.Contains("tokens", p, StringComparison.Ordinal);
        Assert.Equal("Paste into Copilot CLI", ClientSetupService.PromptTarget(ClientKind.CopilotCli));
        Assert.Equal("Paste into Copilot Chat in agent mode", ClientSetupService.PromptTarget(ClientKind.VsCode));
    }

    [Fact]
    public void Desktop_prompt_is_for_an_assistant_with_file_access()
    {
        Assert.Equal("for an assistant with file access (e.g. Claude Code)", ClientSetupService.PromptTarget(ClientKind.ClaudeDesktop));
        var p = Setup.Prompt(ClientKind.ClaudeDesktop);
        Assert.Contains("claude_desktop_config.json", p, StringComparison.Ordinal);
        Assert.Contains("“mcpServers”", p, StringComparison.Ordinal);
    }

    [Fact]
    public void Vscode_prompt_uses_user_mcp_json()
    {
        var p = Setup.Prompt(ClientKind.VsCode);
        Assert.Contains(Setup.VsCodeUserConfig, p, StringComparison.Ordinal);
        Assert.Contains("\"type\":\"stdio\"", p, StringComparison.Ordinal);
        Assert.Contains("MCP: List Servers", p, StringComparison.Ordinal);
    }

    [Fact]
    public void Prompts_contain_no_addresses_or_secrets()
    {
        foreach (var prompt in _fx.Page().Cards.Select(c => c.Prompt).Append(Setup.OpenCodeWslPrompt()))
        {
            Assert.DoesNotContain("http", prompt, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("example.local", prompt, StringComparison.OrdinalIgnoreCase);
            Assert.Matches("(Do not add any|no) tokens", prompt);
        }
    }

    [Fact]
    public void Every_client_has_a_prompt()
    {
        Assert.All(All, k => Assert.Contains("intranet", Setup.Prompt(k), StringComparison.Ordinal));
        Assert.All(All, k => Assert.Contains("IntranetMcp.exe", Setup.Prompt(k), StringComparison.Ordinal));
        Assert.Equal(All, _fx.Page().Cards.Select(c => c.Kind!.Value));
    }

    [Fact]
    public void Every_side_with_a_prompt_has_the_test_question() =>
        Assert.All(_fx.Page().Cards, c => Assert.Equal(
            "Test question after the restart: “Summarize https://wiki.example.local/display/LAB/Home.”", c.TestQuestion));

    [Fact]
    public void Copy_prompt_puts_it_on_the_clipboard()
    {
        foreach (var card in _fx.Page().Cards)
        {
            card.CopyPromptCommand!.Execute(null);
            Assert.Equal(card.Prompt, _fx.Dialogs.Clipboard);
        }
    }

    public void Dispose() => _fx.Dispose();
}
