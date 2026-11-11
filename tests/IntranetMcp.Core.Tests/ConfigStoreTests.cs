using IntranetMcp.Core.Configuration;
using IntranetMcp.Core.Tools;

namespace IntranetMcp.Core.Tests;

public sealed class ConfigStoreTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("intranetmcp-config-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void Missing_file_gives_safe_defaults()
    {
        IntranetMcpConfig config = ConfigStore.Load(Path.Combine(_dir, "config.json"));
        Assert.Empty(config.Hosts);
        Assert.Equal(PermissionLevel.Ask, config.Permissions[ToolNames.ExecuteJs]);
        Assert.Equal(PermissionLevel.Allow, config.Permissions[ToolNames.DownloadPdf]);
        Assert.All(ToolNames.All.Where(t => t != ToolNames.ExecuteJs), t => Assert.Equal(PermissionLevel.Allow, config.Permissions[t]));
        Assert.Equal(200_000, config.Limits.MaxTextChars);
        Assert.Equal(2 * 1024 * 1024, config.Limits.MaxImageBytes);
        Assert.Equal(5 * 1024 * 1024, config.Limits.MaxScreenshotBytes);
        Assert.Equal(10 * 1024 * 1024, config.Limits.MaxPdfBase64Bytes);
        Assert.Equal(30, config.Limits.DefaultCallTimeoutSeconds);
        Assert.Equal(120, config.Limits.MaxCallTimeoutSeconds);
        Assert.Equal(60, config.Limits.ApprovalTimeoutSeconds);
        Assert.Equal(7, config.Limits.DownloadRetentionDays);
    }

    [Fact]
    public void Save_and_load_roundtrip()
    {
        string path = Path.Combine(_dir, "data", "config.json");
        var config = new IntranetMcpConfig
        {
            Hosts = [new AllowedHost { Pattern = "*.corp.example" }, new AllowedHost { Pattern = "wiki.corp", Delegation = true }],
            Permissions = new Dictionary<string, PermissionLevel> { [ToolNames.Screenshot] = PermissionLevel.Deny },
            Limits = new LimitsConfig { MaxTextChars = 1000 },
        };

        ConfigStore.Save(path, config);
        IntranetMcpConfig loaded = ConfigStore.Load(path);

        Assert.Equal(2, loaded.Hosts.Count);
        Assert.True(loaded.Hosts[1].Delegation);
        Assert.Equal(PermissionLevel.Deny, loaded.Permissions[ToolNames.Screenshot]);
        Assert.Equal(PermissionLevel.Ask, loaded.Permissions[ToolNames.ExecuteJs]);
        Assert.Equal(1000, loaded.Limits.MaxTextChars);
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void Json_uses_camel_case_and_lowercase_levels()
    {
        IntranetMcpConfig c = ConfigStore.Parse("""
            {
              // comments are allowed
              "schemaVersion": 1,
              "hosts": [ { "pattern": "intranet.corp" } ],
              "permissions": { "intranet_execute_js": "deny" },
              "limits": { "maxTextChars": 5 }
            }
            """);
        Assert.Equal("intranet.corp", c.Hosts[0].Pattern);
        Assert.False(c.Hosts[0].Delegation);
        Assert.Equal(PermissionLevel.Deny, c.Permissions[ToolNames.ExecuteJs]);
        Assert.Equal(5, c.Limits.MaxTextChars);
        Assert.Equal(2 * 1024 * 1024, c.Limits.MaxImageBytes);
    }

    [Theory]
    [InlineData("""{ "hosts": [ { "pattern": "*.com" } ] }""", "*.com")]
    [InlineData("""{ "hosts": [ { "pattern": "https://x.corp" } ] }""", "https://x.corp")]
    [InlineData("""{ "permissions": { "intranet_rm_rf": "allow" } }""", "unknown tool")]
    [InlineData("""{ "permissions": { "intranet_execute_js": "yes" } }""", "invalid JSON")]
    [InlineData("""{ "limits": { "maxTextChars": 0 } }""", "maxTextChars")]
    [InlineData("""{ "limits": { "defaultCallTimeoutSeconds": 200 } }""", "must not exceed")]
    [InlineData("""{ "schemaVersion": 2 }""", "schemaVersion")]
    [InlineData("""{ "limits": { "maxTextChars": "5" } }""", "invalid JSON")]
    [InlineData("""{ "hostz": [] }""", "invalid JSON")]
    [InlineData("""{ "hosts": [ { } ] }""", "invalid JSON")]
    [InlineData("""{ "hosts": null }""", "invalid JSON")]
    [InlineData("""null""", "null")]
    [InlineData("""{ broken""", "invalid JSON")]
    public void Invalid_config_is_rejected_with_reason(string json, string expected)
    {
        ConfigException ex = Assert.Throws<ConfigException>(() => ConfigStore.Parse(json));
        Assert.Contains(expected, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Checked_in_json_schema_matches_the_model()
    {
        string path = Path.Combine(TestUtil.RepoRoot(), "src", "IntranetMcp.Core", "Configuration", "config.schema.json");
        string generated = ConfigStore.GenerateSchema();
        if (Environment.GetEnvironmentVariable("UPDATE_SCHEMA") == "1")
        {
            File.WriteAllText(path, generated);
        }

        Assert.True(File.Exists(path), "config.schema.json missing; run tests with UPDATE_SCHEMA=1");
        Assert.Equal(generated, File.ReadAllText(path).ReplaceLineEndings("\n"));
        Assert.Contains("\"ask\"", generated, StringComparison.Ordinal);
    }
}
