using System.IO.Pipes;
using System.Text.Json;
using IntranetMcp.Core.Access;
using IntranetMcp.Core.Configuration;
using IntranetMcp.Core.Hosting;
using IntranetMcp.Core.Sites;
using IntranetMcp.Core.Tools;
using IntranetMcp.Fake;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace IntranetMcp.Tests;

/// <summary>Real MCP client and server over in-memory pipes, with the fake browser behind the tools.</summary>
internal sealed class ToolHarness : IAsyncDisposable
{
    /// <summary>The name Claude Code sends in its handshake.</summary>
    public const string ClientName = "claude-code";

    private readonly AnonymousPipeServerStream _clientToServer = new(PipeDirection.Out);
    private readonly AnonymousPipeServerStream _serverToClient = new(PipeDirection.Out);
    private readonly AnonymousPipeClientStream _serverInput;
    private readonly AnonymousPipeClientStream _clientInput;
    private readonly CancellationTokenSource _stop = new();
    private readonly TempDir _dir = new();
    private Task? _server;

    public ToolHarness()
    {
        Rules = new SiteRuleStore(_dir.File("sites.json"), Time);
        Broker = new ApprovalBroker(Time, () => Settings.ApprovalTimeout, (p, m) => Rules.SetMode(p, m, RuleSource.Dialog), Session);
        Access = new AccessController(() => Rules.Current, () => Settings.ToolPermissions, Broker, Session);
        Environment = new ToolEnvironment(Browser, Access, () => Settings, [new FakeDocuments()], Time);
        Gate = new ToolGate(Environment, Audit);
        Tools = ToolCatalog.Create(Gate);
        Republish();
        _serverInput = new AnonymousPipeClientStream(PipeDirection.In, _clientToServer.ClientSafePipeHandle);
        _clientInput = new AnonymousPipeClientStream(PipeDirection.In, _serverToClient.ClientSafePipeHandle);
    }

    public ManualTime Time { get; } = new();

    public FakeBrowser Browser { get; } = new();

    public SiteRuleStore Rules { get; }

    public SessionAllowances Session { get; } = new();

    public ApprovalBroker Broker { get; }

    public AccessController Access { get; }

    /// <summary>Settings the tools read; change tool modes and call <see cref="Republish"/>.</summary>
    public AppSettings Settings { get; } = new();

    public MemoryAudit Audit { get; } = new();

    public ToolEnvironment Environment { get; }

    public ToolGate Gate { get; }

    public IReadOnlyList<ModelContextProtocol.Server.McpServerTool> Tools { get; }

    public ToolRegistry Registry { get; } = new();

    public McpSession Session2 => _session ??= new McpSession(Registry);

    private McpSession? _session;

    public McpClient? Client { get; private set; }

    public void Republish() => ToolCatalog.Publish(Registry, Tools, Settings.ToolPermissions);

    public void Allow(string pattern, string? searchUrl = null, string? selector = null) =>
        Rules.Upsert(new SiteRule(SitePattern.Parse(pattern), AccessMode.Allowed, SearchUrl: searchUrl, ContentSelector: selector));

    public void Block(string pattern) => Rules.SetMode(SitePattern.Parse(pattern), AccessMode.Blocked, RuleSource.User);

    public async Task<McpClient> ConnectAsync()
    {
        _server = Session2.RunAsync(_serverInput, _serverToClient, _stop.Token);
        Client = await McpClient.CreateAsync(
            new StreamClientTransport(_clientToServer, _clientInput),
            new McpClientOptions { ClientInfo = new Implementation { Name = ClientName, Version = "1.0" } },
            cancellationToken: TestContext.Current.CancellationToken);
        return Client;
    }

    public async Task<CallToolResult> RawAsync(string tool, Dictionary<string, object?>? arguments = null)
    {
        var client = Client ?? await ConnectAsync();
        return await client.CallToolAsync(tool, arguments, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Calls a tool and returns the parsed JSON of its first text block plus whether it was an error.</summary>
    public async Task<(JsonElement Json, bool IsError)> CallAsync(string tool, Dictionary<string, object?>? arguments = null)
    {
        var result = await RawAsync(tool, arguments);
        var text = result.Content.OfType<TextContentBlock>().First().Text;
        return (JsonDocument.Parse(text).RootElement.Clone(), result.IsError == true);
    }

    public async Task<JsonElement> OkAsync(string tool, Dictionary<string, object?>? arguments = null)
    {
        var (json, isError) = await CallAsync(tool, arguments);
        Assert.False(isError, json.ToString());
        return json;
    }

    public async Task<(string Code, string Message)> ErrorAsync(string tool, Dictionary<string, object?>? arguments = null)
    {
        var (json, isError) = await CallAsync(tool, arguments);
        Assert.True(isError, json.ToString());
        var error = json.GetProperty("error");
        return (error.GetProperty("code").GetString()!, error.GetProperty("message").GetString()!);
    }

    /// <summary>Waits for the approval prompt and answers it.</summary>
    public async Task AnswerAsync(ApprovalChoice choice, string? scope = null, int count = 1)
    {
        await Wait.UntilAsync(() => Broker.Pending.Count > 0 && Broker.Pending[0].Count == count, "the approval prompt");
        Broker.Answer(Broker.Pending[0].Id, choice, scope is null ? null : SitePattern.Parse(scope));
    }

    public async ValueTask DisposeAsync()
    {
        Broker.Dispose();
        if (Client is not null)
        {
            await Client.DisposeAsync();
        }

        await _stop.CancelAsync();
        await _clientToServer.DisposeAsync();
        await _serverToClient.DisposeAsync();
        if (_server is not null)
        {
            try
            {
                await _server;
            }
            catch (OperationCanceledException)
            {
            }
            catch (IOException)
            {
            }
        }

        await _serverInput.DisposeAsync();
        await _clientInput.DisposeAsync();
        _stop.Dispose();
        _dir.Dispose();
    }
}
