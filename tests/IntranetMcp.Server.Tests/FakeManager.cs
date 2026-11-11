using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using IntranetMcp.Core.Ipc;
using IntranetMcp.Core.Security;
using IntranetMcp.Core.Tools;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;

namespace IntranetMcp.Server.Tests;

/// <summary>
/// Stand-in for IntranetMcp.Manager without Windows or a browser: real pipe server and real
/// host allowlist check, but a fake executor that echoes the call.
/// </summary>
internal sealed class FakeManager : IAsyncDisposable, IIpcToolHandler
{
    private readonly IpcPipeServer _server;
    private readonly ToolCallDispatcher _dispatcher;

    public FakeManager(string pipeName, IEnumerable<string> allowedHosts, TimeSpan? delay = null)
    {
        PipeName = pipeName;
        Executor = new EchoExecutor(delay ?? TimeSpan.Zero);
        var allowlist = new HostAllowlist(allowedHosts.Select(HostPattern.Parse));
        _dispatcher = new ToolCallDispatcher(() => allowlist, Executor, NullLogger<ToolCallDispatcher>.Instance);
        _server = new IpcPipeServer(pipeName, this);
    }

    public string PipeName { get; }

    public EchoExecutor Executor { get; }

    /// <summary>Distinct adapter connections seen (by hello).</summary>
    public int Connections => _server.AcceptedConnections;

    public (string? Client, int? Pid) LastHello { get; private set; }

    public static Task<FakeManager> StartAsync(string pipeName, params string[] allowedHosts)
    {
        var m = new FakeManager(pipeName, allowedHosts);
        m._server.Start();
        return Task.FromResult(m);
    }

    public void Start() => _server.Start();

    public ValueTask DisposeAsync() => _server.DisposeAsync();

    public Task<CallToolResult> HandleAsync(IpcClientInfo client, string tool, JsonObject arguments, CancellationToken cancellationToken)
    {
        LastHello = (client.ClientName, client.Pid);
        return _dispatcher.HandleAsync(client, tool, arguments, cancellationToken);
    }

    internal sealed class EchoExecutor(TimeSpan delay) : IToolExecutor
    {
        public ConcurrentQueue<(string Tool, JsonObject Args)> Calls { get; } = new();

        public async Task<CallToolResult> ExecuteAsync(string toolName, JsonObject arguments, CancellationToken cancellationToken)
        {
            Calls.Enqueue((toolName, arguments));
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, cancellationToken);
            }

            return new CallToolResult
            {
                Content =
                [
                    new TextContentBlock { Text = $"fake:{toolName}:{arguments["url"]}" },
                    ImageContentBlock.FromBytes(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, "image/png"),
                ],
                StructuredContent = JsonSerializer.SerializeToElement(arguments),
            };
        }
    }
}
