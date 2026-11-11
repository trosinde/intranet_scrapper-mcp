using System.Text.Json.Serialization;

namespace IntranetMcp.Core.Configuration;

[JsonConverter(typeof(JsonStringEnumConverter<PermissionLevel>))]
public enum PermissionLevel
{
    [JsonStringEnumMemberName("allow")]
    Allow,

    [JsonStringEnumMemberName("ask")]
    Ask,

    [JsonStringEnumMemberName("deny")]
    Deny,
}
