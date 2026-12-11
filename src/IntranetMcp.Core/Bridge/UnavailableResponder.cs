using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace IntranetMcp.Core.Bridge;

/// <summary>
/// When the manager cannot be started, the bridge still answers: every JSON-RPC request gets the error
/// "Intranet MCP Manager could not be started" (architecture spec), so the client shows a reason instead of hanging.
/// Notifications and lines that are not JSON are ignored. Ends when the client closes stdin.
/// </summary>
public static class UnavailableResponder
{
    public const int ErrorCode = -32603;

    public static readonly string Message = $"{ProductInfo.DisplayName} could not be started";

    public static async Task RunAsync(Stream clientInput, Stream clientOutput, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(clientInput);
        ArgumentNullException.ThrowIfNull(clientOutput);
        using var reader = new StreamReader(clientInput, new UTF8Encoding(false), leaveOpen: true);
        while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            if (Answer(line) is { } answer)
            {
                await clientOutput.WriteAsync(Encoding.UTF8.GetBytes(answer + "\n"), cancellationToken).ConfigureAwait(false);
                await clientOutput.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>The error response to one line, or null if the line is not a request.</summary>
    public static string? Answer(string line)
    {
        JsonNode? message;
        try
        {
            message = JsonNode.Parse(line);
        }
        catch (JsonException)
        {
            return null;
        }

        if (message is not JsonObject request || !request.TryGetPropertyValue("id", out var id) || id is null || request["method"] is null)
        {
            return null;
        }

        return new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id.DeepClone(),
            ["error"] = new JsonObject { ["code"] = ErrorCode, ["message"] = Message },
        }.ToJsonString();
    }
}
