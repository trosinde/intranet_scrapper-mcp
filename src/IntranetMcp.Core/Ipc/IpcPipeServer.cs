using System.Collections.Concurrent;
using System.IO.Pipes;
using IntranetMcp.Core.Tools;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;

namespace IntranetMcp.Core.Ipc;

/// <summary>
/// Named pipe server of the manager. Each adapter gets its own pipe instance; tool calls on one
/// connection run concurrently, so a slow call (or one waiting for approval) never blocks others.
/// The pipe is created with <see cref="PipeOptions.CurrentUserOnly"/> (Windows: ACL for the current
/// user only; Unix: peer credentials checked). The first instance uses
/// <see cref="PipeOptions.FirstPipeInstance"/> so a squatted name makes the start fail.
/// </summary>
public sealed partial class IpcPipeServer : IAsyncDisposable
{
    public const PipeOptions BaseOptions = PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly;

    private readonly IIpcToolHandler _handler;
    private readonly ILogger _logger;
    private readonly IPipeServerStreamFactory _factory;
    private readonly CancellationTokenSource _cts = new();
    private readonly ConcurrentDictionary<Task, byte> _connections = new();
    private Task? _acceptLoop;
    private int _accepted;

    public IpcPipeServer(string pipeName, IIpcToolHandler handler, ILogger? logger = null, IPipeServerStreamFactory? factory = null)
    {
        if (!PipeNames.IsValid(pipeName))
        {
            throw new ArgumentException($"Invalid pipe name '{pipeName}'.", nameof(pipeName));
        }

        PipeName = pipeName;
        _handler = handler;
        _logger = logger ?? NullLogger.Instance;
        _factory = factory ?? DefaultPipeServerStreamFactory.Instance;
    }

    public string PipeName { get; }

    /// <summary>Number of adapter connections accepted so far.</summary>
    public int AcceptedConnections => Volatile.Read(ref _accepted);

    /// <summary>Creates the first pipe instance (fails if the name is taken) and starts accepting.</summary>
    public void Start()
    {
        if (_acceptLoop is not null)
        {
            throw new InvalidOperationException("Server already started.");
        }

        NamedPipeServerStream first = _factory.Create(PipeName, BaseOptions | PipeOptions.FirstPipeInstance);
        _acceptLoop = Task.Run(() => AcceptLoopAsync(first, _cts.Token));
    }

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync().ConfigureAwait(false);
        if (_acceptLoop is not null)
        {
            await _acceptLoop.ConfigureAwait(false);
        }

        await Task.WhenAll(_connections.Keys).ConfigureAwait(false);
        _cts.Dispose();
    }

    private async Task AcceptLoopAsync(NamedPipeServerStream next, CancellationToken ct)
    {
        while (true)
        {
            NamedPipeServerStream current = next;
            try
            {
                await current.WaitForConnectionAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                await current.DisposeAsync().ConfigureAwait(false);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // UnauthorizedAccessException: peer is not the current user (Unix peer credential check).
                LogAcceptFailed(_logger, ex);
                await current.DisposeAsync().ConfigureAwait(false);
                next = _factory.Create(PipeName, BaseOptions);
                continue;
            }

            Interlocked.Increment(ref _accepted);
            next = _factory.Create(PipeName, BaseOptions);
            Task connection = ServeConnectionAsync(new IpcConnection(current), ct);
            _connections.TryAdd(connection, 0);
            _ = connection.ContinueWith(t => _connections.TryRemove(t, out _), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
    }

    private async Task ServeConnectionAsync(IpcConnection connection, CancellationToken serverCt)
    {
        await Task.Yield();
        using var connectionCts = CancellationTokenSource.CreateLinkedTokenSource(serverCt);
        var inFlight = new ConcurrentDictionary<string, CancellationTokenSource>(StringComparer.Ordinal);
        var calls = new List<Task>();
        await using (connection.ConfigureAwait(false))
        {
            try
            {
                IpcMessage? hello = await connection.ReceiveAsync(connectionCts.Token).ConfigureAwait(false);
                if (hello?.Type != IpcMessageTypes.Hello)
                {
                    await SendErrorAsync(connection, null, IpcErrorCodes.BadRequest, "First message must be hello.").ConfigureAwait(false);
                    return;
                }

                if (hello.ProtocolVersion != IpcProtocol.Version)
                {
                    await SendErrorAsync(connection, null, IpcErrorCodes.UnsupportedVersion,
                        $"IPC protocol version {hello.ProtocolVersion} is not supported by the manager (expected {IpcProtocol.Version}).").ConfigureAwait(false);
                    return;
                }

                var client = new IpcClientInfo(hello.ClientName, hello.Pid);
                LogHello(_logger, client.ClientName, client.Pid);

                while (true)
                {
                    IpcMessage? message = await connection.ReceiveAsync(connectionCts.Token).ConfigureAwait(false);
                    if (message is null)
                    {
                        return;
                    }

                    switch (message.Type)
                    {
                        case IpcMessageTypes.ToolCall when !string.IsNullOrEmpty(message.Id) && !string.IsNullOrEmpty(message.Tool):
                            var callCts = CancellationTokenSource.CreateLinkedTokenSource(connectionCts.Token);
                            if (!inFlight.TryAdd(message.Id, callCts))
                            {
                                callCts.Dispose();
                                await SendErrorAsync(connection, message.Id, IpcErrorCodes.BadRequest, "Duplicate request id.").ConfigureAwait(false);
                                break;
                            }

                            calls.RemoveAll(t => t.IsCompleted);
                            calls.Add(RunCallAsync(connection, client, message, callCts, inFlight));
                            break;

                        case IpcMessageTypes.ToolCancel when message.Id is not null:
                            if (inFlight.TryGetValue(message.Id, out CancellationTokenSource? cts))
                            {
                                await cts.CancelAsync().ConfigureAwait(false);
                            }

                            break;

                        default:
                            await SendErrorAsync(connection, message.Id, IpcErrorCodes.BadRequest, $"Unexpected message type '{message.Type}'.").ConfigureAwait(false);
                            break;
                    }
                }
            }
            catch (OperationCanceledException) when (connectionCts.IsCancellationRequested)
            {
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ObjectDisposedException)
            {
                LogConnectionFailed(_logger, ex);
            }
            finally
            {
                // Adapter gone or server stopping: cancel what it was waiting for.
                await connectionCts.CancelAsync().ConfigureAwait(false);
                await Task.WhenAll(calls).ConfigureAwait(false);
            }
        }

        async Task SendErrorAsync(IpcConnection c, string? id, string code, string text) =>
            await c.SendAsync(new IpcMessage { Type = IpcMessageTypes.Error, Id = id, Error = new IpcError(code, text) }, CancellationToken.None).ConfigureAwait(false);
    }

    private async Task RunCallAsync(IpcConnection connection, IpcClientInfo client, IpcMessage call, CancellationTokenSource cts, ConcurrentDictionary<string, CancellationTokenSource> inFlight)
    {
        await Task.Yield();
        try
        {
            CallToolResult result;
            try
            {
                result = await _handler.HandleAsync(client, call.Tool!, call.Arguments ?? [], cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested)
            {
                result = ToolResults.Error("Cancelled");
            }
#pragma warning disable CA1031 // A failing tool must not tear down the connection.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogHandlerFailed(_logger, call.Tool!, ex);
                result = ToolResults.Error("Internal error in IntranetMcp Manager.");
            }

            await connection.SendAsync(new IpcMessage { Type = IpcMessageTypes.ToolResult, Id = call.Id, Result = ToolResults.ToJson(result) }, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException)
        {
            LogConnectionFailed(_logger, ex);
        }
        finally
        {
            inFlight.TryRemove(call.Id!, out _);
            cts.Dispose();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Pipe accept failed or client rejected")]
    private static partial void LogAcceptFailed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Information, Message = "Adapter connected: client={Client} pid={Pid}")]
    private static partial void LogHello(ILogger logger, string? client, int? pid);

    [LoggerMessage(Level = LogLevel.Information, Message = "Pipe connection closed with error")]
    private static partial void LogConnectionFailed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Error, Message = "Handler failed for tool {Tool}")]
    private static partial void LogHandlerFailed(ILogger logger, string tool, Exception ex);
}

/// <summary>Creates pipe server instances. The manager may plug in an explicit Windows ACL.</summary>
public interface IPipeServerStreamFactory
{
    NamedPipeServerStream Create(string pipeName, PipeOptions options);
}

public sealed class DefaultPipeServerStreamFactory : IPipeServerStreamFactory
{
    public static DefaultPipeServerStreamFactory Instance { get; } = new();

    public NamedPipeServerStream Create(string pipeName, PipeOptions options) =>
        new(pipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, options);
}
