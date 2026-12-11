using System.Text.Json.Nodes;
using IntranetMcp.Core.Clients;

namespace IntranetMcp.Tests;

/// <summary>Registering in MCP clients (client-setup spec).</summary>
public sealed class ClientSetupTests : IDisposable
{
    private readonly TempDir _root = new();
    private readonly ManualTime _time = new();

    private string Exe => Path.Combine(_root.Path, "Local", "IntranetMcp", "current", "IntranetMcp.exe");

    private ClientSetupService Setup(string? exe = null) =>
        new(new ClientEnvironment(Path.Combine(_root.Path, "Roaming"), _root.Path, exe ?? Exe), _time);

    [Fact]
    public void Register_in_claude_code_keeps_the_rest_and_backs_up()
    {
        var setup = Setup();
        File.WriteAllText(setup.ClaudeCodeConfig, "{ \"numStartups\": 3, \"mcpServers\": { \"other\": { \"command\": \"x\" } } }");

        var result = setup.Register(ClientKind.ClaudeCode);

        Assert.True(File.Exists(result.BackupPath));
        var json = JsonNode.Parse(File.ReadAllText(setup.ClaudeCodeConfig))!;
        Assert.Equal(3, (int)json["numStartups"]!);
        Assert.NotNull(json["mcpServers"]!["other"]);
        var entry = json["mcpServers"]!["intranet"]!;
        Assert.Equal("stdio", (string)entry["type"]!);
        Assert.Equal(Exe, (string)entry["command"]!);
        Assert.Equal("--stdio", (string)entry["args"]![0]!);
        Assert.Equal(Exe, setup.Detect(ClientKind.ClaudeCode).ConfiguredCommand);
    }

    [Fact]
    public void Vs_code_keeps_other_entries_and_comments_and_removes_cleanly()
    {
        var setup = Setup();
        Directory.CreateDirectory(Path.GetDirectoryName(setup.VsCodeUserConfig)!);
        File.WriteAllText(setup.VsCodeUserConfig, "{\n  // mine\n  \"servers\": {\n    \"other\": { \"type\": \"stdio\", \"command\": \"x\" }\n  }\n}\n");

        var result = setup.Register(ClientKind.VsCode);

        Assert.True(File.Exists(result.BackupPath));
        var text = File.ReadAllText(setup.VsCodeUserConfig);
        Assert.Contains("// mine", text, StringComparison.Ordinal);
        Assert.Contains("\"other\"", text, StringComparison.Ordinal);
        Assert.True(setup.Detect(ClientKind.VsCode).IsConfigured);

        Assert.NotNull(setup.RemoveEntry(ClientKind.VsCode));
        Assert.Contains("\"other\"", File.ReadAllText(setup.VsCodeUserConfig), StringComparison.Ordinal);
        Assert.False(setup.Detect(ClientKind.VsCode).IsConfigured);
        Assert.Null(setup.RemoveEntry(ClientKind.VsCode));
    }

    [Fact]
    public void Claude_desktop_from_scratch_has_no_backup()
    {
        var setup = Setup();

        var result = setup.Register(ClientKind.ClaudeDesktop);

        Assert.Null(result.BackupPath);
        Assert.True(setup.Detect(ClientKind.ClaudeDesktop).IsConfigured);
        Assert.Contains("\"intranet\"", File.ReadAllText(setup.ClaudeDesktopConfig), StringComparison.Ordinal);
    }

    [Fact]
    public void OpenCode_uses_a_command_array_and_prefers_jsonc()
    {
        var setup = Setup();
        Assert.EndsWith("opencode.json", setup.OpenCodeConfig, StringComparison.Ordinal);
        Directory.CreateDirectory(Path.GetDirectoryName(setup.OpenCodeConfig)!);
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(setup.OpenCodeConfig)!, "opencode.jsonc"), "{ // comment\n}");

        setup.Register(ClientKind.OpenCode);

        Assert.EndsWith("opencode.jsonc", setup.OpenCodeConfig, StringComparison.Ordinal);
        var state = setup.Detect(ClientKind.OpenCode);
        Assert.True(state.IsConfigured);
        Assert.Equal(Exe, state.ConfiguredCommand);
        Assert.Contains("--stdio", File.ReadAllText(setup.OpenCodeConfig), StringComparison.Ordinal);
    }

    [Fact]
    public void Broken_config_is_reported_and_not_changed()
    {
        var setup = Setup();
        Directory.CreateDirectory(Path.GetDirectoryName(setup.ClaudeDesktopConfig)!);
        File.WriteAllText(setup.ClaudeDesktopConfig, "{ \"mcpServers\": ");

        Assert.NotNull(setup.Detect(ClientKind.ClaudeDesktop).Problem);
        Assert.Throws<ClientConfigException>(() => setup.Register(ClientKind.ClaudeDesktop));
        Assert.Equal("{ \"mcpServers\": ", File.ReadAllText(setup.ClaudeDesktopConfig));
    }

    [Fact]
    public void Moved_folder_is_detected_and_register_again_fixes_it()
    {
        Setup(Path.Combine(_root.Path, "Old zip", "IntranetMcp.exe")).Register(ClientKind.ClaudeDesktop);

        Assert.True(Setup().Detect(ClientKind.ClaudeDesktop).PointsElsewhere(Exe));
        Assert.False(Setup().Detect(ClientKind.VsCode).PointsElsewhere(Exe));
        Setup().Register(ClientKind.ClaudeDesktop);
        Assert.False(Setup().Detect(ClientKind.ClaudeDesktop).PointsElsewhere(Exe));
    }

    [Fact]
    public void All_four_clients_are_detected()
    {
        Assert.Equal([ClientKind.ClaudeCode, ClientKind.ClaudeDesktop, ClientKind.OpenCode, ClientKind.VsCode], Setup().DetectAll().Select(s => s.Kind));
        Assert.All(Setup().DetectAll(), s => Assert.False(s.IsConfigured));
    }

    [Fact]
    public void Snippets_and_prompts_name_the_server_and_the_actual_exe()
    {
        var setup = Setup();
        foreach (var kind in Enum.GetValues<ClientKind>())
        {
            Assert.Contains("intranet", setup.Snippet(kind), StringComparison.Ordinal);
            Assert.Contains("--stdio", setup.Snippet(kind), StringComparison.Ordinal);
            Assert.Contains("intranet", setup.Prompt(kind), StringComparison.Ordinal);
            Assert.StartsWith("Paste into ", ClientSetupService.PromptTarget(kind), StringComparison.Ordinal);
        }

        Assert.Equal($"claude mcp add --scope user intranet -- \"{Exe}\" --stdio", setup.ClaudeCodeCommand);
        Assert.Contains(setup.WslExePath, setup.Prompt(ClientKind.OpenCode), StringComparison.Ordinal);
        Assert.Equal(3, ClientSetupService.TryIt.Count);
    }

    [Theory]
    [InlineData(@"C:\Users\max\AppData\Local\IntranetMcp\current\IntranetMcp.exe", "/mnt/c/Users/max/AppData/Local/IntranetMcp/current/IntranetMcp.exe")]
    [InlineData(@"D:\tools\IntranetMcp.exe", "/mnt/d/tools/IntranetMcp.exe")]
    [InlineData("/opt/x", "/opt/x")]
    public void Wsl_path(string windows, string wsl) => Assert.Equal(wsl, ClientSetupService.ToWslPath(windows));

    [Theory]
    [InlineData(ClientKind.ClaudeCode, "claude-code")]
    [InlineData(ClientKind.OpenCode, "opencode")]
    [InlineData(ClientKind.ClaudeDesktop, "claude-ai")]
    [InlineData(ClientKind.VsCode, "Visual Studio Code")]
    public void Handshake_names_match_their_client(ClientKind kind, string name)
    {
        Assert.True(ClientSetupService.Matches(kind, name));
        Assert.Equal(1, Enum.GetValues<ClientKind>().Count(k => ClientSetupService.Matches(k, name)));
    }

    [Fact]
    public void Remove_from_jsonc_keeps_the_rest_valid()
    {
        const string text = "{\n  \"a\": 1,\n  \"b\": { \"c\": 2, \"d\": 3 }\n}";
        Assert.Equal("{\n  \"b\": { \"c\": 2, \"d\": 3 }\n}", JsoncEditor.RemoveProperty(text, ["a"]));
        Assert.Equal("{\n  \"a\": 1,\n  \"b\": { \"c\": 2 }\n}", JsoncEditor.RemoveProperty(text, ["b", "d"]));
        Assert.Equal(text, JsoncEditor.RemoveProperty(text, ["x", "y"]));
    }

    public void Dispose() => _root.Dispose();
}
