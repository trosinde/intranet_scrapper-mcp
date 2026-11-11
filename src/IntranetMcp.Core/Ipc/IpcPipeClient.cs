using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Text.Json.Nodes;
using IntranetMcp.Core.Tools;
using ModelContextProtocol.Protocol;

namespace IntranetMcp.Core.Ipc;

/// <summary>
/// Adapter side of the pipe: one connection per adapter, hello first, then any number of
/// concurrent tool calls. Uses <see cref="PipeOptions.CurrentUserOnly"/>, so a pipe owned by
/// another user is refused.
/// </summary>
public sealed class IpcPipeClient : IAsyncDisposable
{
    private readonly IpcConnection _connection;
    private readonly ConcurrentDictionary<string, TaskCompletionSource<IpcMessage>> _pending = new(StringComparer.Ordinal);
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _readLoop;
    private volatile bool _closed;

    private IpcPipeClient(Stream stream)
    {
        _connection = new IpcConnection(stream);
        _readLoop = Task.Run(ReadLoopAsync);
    }

    public bool IsConnected => !_closed;

    /// <summary>Connects within <paramref name="timeout"/> and sends hello; throws <see cref="TimeoutException"/> if no server answers.</summary>
    public static async Task<IpcPipeClient> ConnectAsync(string pipeName, TimeSpan timeout, string? clientName, CancellationToken cancellationToken)
    {
        if (!PipeNames.IsValid(pipeName))
        {
            throw new ArgumentException($"Invalid pipe name '{pipeName}'.", nameof(pipeName));
        }

        var stream = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        try
        {
            await stream.ConnectAsync(timeout, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await stream.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        var client = new IpcPipeClient(stream);
        await client._connection.SendAsync(new IpcMessage
        {
            Type = IpcMessageTypes.Hello,
            ProtocolVersion = IpcProtocol.Version,
            ClientName = clientName,
            Pid = Environment.ProcessId,
        }, cancellationToken).ConfigureAwait(false);
        return client;
    }

    /// <summary>Sends a tool call and waits for its result. Cancelling sends tool_cancel to the manager.</summary>
    public async Task<CallToolResult> CallAsync(string tool, JsonObject arguments, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_closed, this);
        string id = Guid.NewGuid().ToString("N");
        var tcs = new TaskCompletionSource<IpcMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = tcs;
        try
        {
            await _connection.SendAsync(new IpcMessage { Type = IpcMessageTypes.ToolCall, Id = id, Tool = tool, Arguments = arguments }, cancellationToken).ConfigureAwait(false);
            if (_closed)
            {
                tcs.TrySetException(new IOException("Pipe to the manager was closed."));
            }

            IpcMessage reply;
            try
            {
                reply = await tcs.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested && !_closed)
            {
                await TrySendAsync(new IpcMessage { Type = IpcMessageTypes.ToolCancel, Id = id }).ConfigureAwait(false);
                throw;
            }

            return reply.Type switch
            {
                IpcMessageTypes.ToolResult when reply.Result is { } json => ToolResults.FromJson(json),
                IpcMessageTypes.Error => ToolResults.Error(reply.Error?.Message ?? "Manager error."),
                _ => throw new InvalidDataException("Manager sent an unexpected reply."),
            };
        }
        finally
        {
            _pending.TryRemove(id, out _);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _closed = true;
        await _cts.CancelAsync().ConfigureAwait(false);
        await _connection.DisposeAsync().ConfigureAwait(false);
        await _readLoop.ConfigureAwait(false);
        _cts.Dispose();
    }

    private async Task ReadLoopAsync()
    {
        Exception failure = new IOException("Pipe to the manager was closed.");
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                IpcMessage? message = await _connection.ReceiveAsync(_cts.Token).ConfigureAwait(false);
                if (message is null)
                {
                    break;
                }

                if (message.Id is { } id && _pending.TryGetValue(id, out TaskCompletionSource<IpcMessage>? tcs))
                {
                    tcs.TrySetResult(message);
                }
                else if (message.Type == IpcMessageTypes.Error)
                {
                    // Connection-level error (e.g. unsupported version): fail everything.
                    failure = new IOException(message.Error?.Message ?? "Manager rejected the connection.");
                    break;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ObjectDisposedException or OperationCanceledException)
        {
            failure = ex is IOException ? ex : new IOException("Pipe to the manager failed.", ex);
        }

        _closed = true;
        foreach (TaskCompletionSource<IpcMessage> tcs in _pending.Values)
        {
            tcs.TrySetException(failure);
        }
    }

    private async Task TrySendAsync(IpcMessage message)
    {
        try
        {
            await _connection.SendAsync(message, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException)
        {
            // Connection already gone; nothing to cancel.
        }
    }
}
