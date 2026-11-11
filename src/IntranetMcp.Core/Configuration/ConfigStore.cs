using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using IntranetMcp.Core.Security;
using IntranetMcp.Core.Tools;

namespace IntranetMcp.Core.Configuration;

/// <summary>Loads, validates and saves config.json.</summary>
public static class ConfigStore
{
    public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        NumberHandling = JsonNumberHandling.Strict,
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    /// <summary>Loads the config. A missing file yields the defaults (empty allowlist).</summary>
    public static IntranetMcpConfig Load(string path)
    {
        if (!File.Exists(path))
        {
            return new IntranetMcpConfig();
        }

        string json = File.ReadAllText(path);
        return Parse(json, path);
    }

    public static IntranetMcpConfig Parse(string json, string source = "config.json")
    {
        IntranetMcpConfig? config;
        try
        {
            config = JsonSerializer.Deserialize<IntranetMcpConfig>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new ConfigException($"{source}: invalid JSON: {ex.Message}", ex);
        }

        if (config is null)
        {
            throw new ConfigException($"{source}: file is empty or null.");
        }

        return Normalize(config, source);
    }

    public static void Save(string path, IntranetMcpConfig config)
    {
        IntranetMcpConfig normalized = Normalize(config, path);
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(normalized, JsonOptions));
        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>JSON schema of config.json, generated from the model.</summary>
    public static string GenerateSchema()
    {
        JsonNode schema = JsonOptions.GetJsonSchemaAsNode(
            typeof(IntranetMcpConfig),
            new JsonSchemaExporterOptions
            {
                TreatNullObliviousAsNonNullable = true,
                TransformSchemaNode = static (ctx, node) =>
                {
                    if (node is JsonObject obj)
                    {
                        string? description = ctx.PropertyInfo?.AttributeProvider?
                            .GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), inherit: false)
                            .OfType<System.ComponentModel.DescriptionAttribute>()
                            .FirstOrDefault()?.Description;
                        if (description is not null)
                        {
                            obj.Insert(0, "description", description);
                        }
                    }

                    return node;
                },
            });

        if (schema is JsonObject root)
        {
            root.Insert(0, "$schema", "https://json-schema.org/draft/2020-12/schema");
            root.Insert(1, "title", "IntranetMcp config.json");
        }

        return schema.ToJsonString(new JsonSerializerOptions { WriteIndented = true }).ReplaceLineEndings("\n") + "\n";
    }

    private static IntranetMcpConfig Normalize(IntranetMcpConfig config, string source)
    {
        var errors = new List<string>();

        if (config.SchemaVersion != IntranetMcpConfig.CurrentSchemaVersion)
        {
            errors.Add($"schemaVersion {config.SchemaVersion} is not supported (expected {IntranetMcpConfig.CurrentSchemaVersion}).");
        }

        foreach (AllowedHost host in config.Hosts)
        {
            if (!HostPattern.TryParse(host.Pattern, out _, out string? error))
            {
                errors.Add($"hosts: '{host.Pattern}': {error}");
            }
        }

        var permissions = new Dictionary<string, PermissionLevel>(IntranetMcpConfig.DefaultPermissions, StringComparer.Ordinal);
        foreach ((string tool, PermissionLevel level) in config.Permissions)
        {
            if (ToolCatalog.Find(tool) is null)
            {
                errors.Add($"permissions: unknown tool '{tool}'.");
                continue;
            }

            if (!Enum.IsDefined(level))
            {
                errors.Add($"permissions: invalid level for '{tool}'.");
                continue;
            }

            permissions[tool] = level;
        }

        LimitsConfig l = config.Limits;
        RequirePositive(errors, nameof(l.MaxTextChars), l.MaxTextChars);
        RequirePositive(errors, nameof(l.MaxImageBytes), l.MaxImageBytes);
        RequirePositive(errors, nameof(l.MaxScreenshotBytes), l.MaxScreenshotBytes);
        RequirePositive(errors, nameof(l.MaxPdfBase64Bytes), l.MaxPdfBase64Bytes);
        RequirePositive(errors, nameof(l.DefaultCallTimeoutSeconds), l.DefaultCallTimeoutSeconds);
        RequirePositive(errors, nameof(l.MaxCallTimeoutSeconds), l.MaxCallTimeoutSeconds);
        RequirePositive(errors, nameof(l.ApprovalTimeoutSeconds), l.ApprovalTimeoutSeconds);
        RequirePositive(errors, nameof(l.DownloadRetentionDays), l.DownloadRetentionDays);
        if (l.DefaultCallTimeoutSeconds > l.MaxCallTimeoutSeconds)
        {
            errors.Add("limits: defaultCallTimeoutSeconds must not exceed maxCallTimeoutSeconds.");
        }

        if (errors.Count > 0)
        {
            throw new ConfigException($"{source}: " + string.Join(" ", errors));
        }

        return config with { Permissions = permissions };
    }

    private static void RequirePositive(List<string> errors, string name, int value)
    {
        if (value <= 0)
        {
            errors.Add($"limits: {JsonNamingPolicy.CamelCase.ConvertName(name)} must be greater than 0.");
        }
    }
}
