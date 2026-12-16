using System.Diagnostics;
using System.Text.Json;
using IntranetMcp.Core.Access;
using IntranetMcp.Core.Audit;
using IntranetMcp.Core.Permissions;
using IntranetMcp.Core.Sites;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace IntranetMcp.Core.Tools;

/// <summary>
/// The one gate every tool call passes: pause and blocked tools, then the tool with a navigation guard that decides
/// each hop, then one log record (audit-log spec: one record per call).
/// </summary>
public sealed partial class ToolGate(ToolEnvironment env, IAuditLog audit, ILogger? logger = null)
{
    private readonly ILogger _logger = logger ?? NullLogger.Instance;

    public ToolEnvironment Environment => env;

    public async ValueTask<CallToolResult> RunAsync(
        string tool, IDictionary<string, JsonElement>? arguments, string client,
        Func<CancellationToken, ValueTask<CallToolResult>> execute, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execute);
        var started = Stopwatch.GetTimestamp();
        var guard = new NavigationGuard(env.Access, client, tool, env.Settings.SignInHosts);
        var scope = new CallScope(client, tool, guard);
        CallToolResult? result = null;
        var gate = env.Access.CheckCall(tool);
        try
        {
            if (!gate.Allowed)
            {
                result = ToolResults.Error(gate.ToException());
                return result;
            }

            CallScope.Current = scope;
            result = await execute(cancellationToken).ConfigureAwait(false);
            return result;
        }
        finally
        {
            CallScope.Current = null;
            await WriteAuditAsync(tool, arguments, client, scope, gate, result, Stopwatch.GetElapsedTime(started)).ConfigureAwait(false);
        }
    }

    private async Task WriteAuditAsync(
        string tool, IDictionary<string, JsonElement>? arguments, string client, CallScope scope, AccessVerdict gate,
        CallToolResult? result, TimeSpan elapsed)
    {
        var guard = scope.Guard;
        var hops = guard.Hops;
        var url = scope.LoggedUrl ?? (hops.Count > 0 ? hops[0] : null) ?? UrlArgument(tool, arguments);
        var code = result is null ? "ERROR" : ToolResults.ErrorCode(result);
        CallResult callResult;
        if (!gate.Allowed)
        {
            callResult = gate.Result;
        }
        else if (guard.Refused is { } refused)
        {
            callResult = refused.Result;
        }
        else if (code is null)
        {
            callResult = guard.Approved || scope.WriteApproved ? CallResult.Approved : CallResult.Ok;
        }
        else
        {
            callResult = code switch
            {
                ErrorCodes.Blocked => CallResult.Blocked,
                ErrorCodes.DeniedByUser => CallResult.Denied,
                ErrorCodes.TimeoutApproval => CallResult.Timeout,
                ErrorCodes.Paused => CallResult.Paused,
                _ => CallResult.Error,
            };
        }

        var decision = (guard.Refused ?? guard.First)?.Decision;
        if (decision is null && url is not null && callResult is CallResult.Blocked && gate.Allowed)
        {
            decision = env.Rules.Decide(url);
        }

        var record = new AuditRecord(
            env.Time.GetUtcNow(), client, tool,
            url?.Scheme ?? string.Empty,
            url is null ? string.Empty : HostNames.Display(url),
            url is null ? string.Empty : UrlRedaction.Path(url, env.Settings.KeepQueryStrings),
            callResult,
            decision?.RuleText,
            (long)elapsed.TotalMilliseconds,
            code is null && result is not null ? ToolResults.Size(result) : 0);
        try
        {
            await audit.WriteAsync(record, CancellationToken.None).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // A broken log database must not fail the call that already ran.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogAuditFailed(_logger, ex, tool);
        }
    }

    /// <summary>The URL argument of a call that stopped before it opened anything (pause, blocked tool, bad argument).</summary>
    private static Uri? UrlArgument(string tool, IDictionary<string, JsonElement>? arguments)
    {
        if (arguments is null)
        {
            return null;
        }

        string? Text(string name) =>
            arguments.TryGetValue(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        var raw = tool == ToolInfos.Search && Text("site") is { Length: > 0 } site ? $"https://{site.Trim()}/" : Text("url");
        return raw is not null && Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var url) && !string.IsNullOrEmpty(url.Host) ? url : null;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Log record for {Tool} could not be written")]
    private static partial void LogAuditFailed(ILogger logger, Exception exception, string tool);
}

/// <summary>Wraps a tool so that its calls run through the <see cref="ToolGate"/>.</summary>
public sealed class GatedTool(McpServerTool inner, ToolGate gate) : DelegatingMcpServerTool(inner)
{
    public override ValueTask<CallToolResult> InvokeAsync(RequestContext<CallToolRequestParams> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var client = ClientName(request.Server.ClientInfo?.Name);
        return gate.RunAsync(ProtocolTool.Name, request.Params?.Arguments, client, ct => base.InvokeAsync(request, ct), cancellationToken);
    }

    /// <summary>Friendly names for the clients the manager can set up; others as they introduce themselves.</summary>
    public static string ClientName(string? name) => name switch
    {
        null or "" => "unknown",
        "claude-code" => "Claude Code",
        "claude-ai" => "Claude Desktop",
        "opencode" => "OpenCode",
        "Visual Studio Code" or "vscode" => "VS Code",
        _ => name,
    };
}
