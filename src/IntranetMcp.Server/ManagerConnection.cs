using System.Text.Json;
using System.Text.Json.Nodes;
using IntranetMcp.Core.Ipc;
using IntranetMcp.Core.Tools;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

namespace IntranetMcp.Server;

/// <summary>
/// Lazy pipe connection to the manager (one per adapter process). Connects on the first
/// tools/call; if the pipe is missing, starts the manager once and waits up to
/// <see cref="AdapterOptions.StartupTimeout"/>. A broken connection is re-established on the next call.
/// </summary>
internal sealed partial class ManagerConnection(
    AdapterOptions options,
    IManagerLauncher launcher,
    ILogger<ManagerConnection> logger,
    TimeProvider? timeProvider = null) : IToolCallForwarder, IAsyncDisposable
{
    public const string NotReachableMessage = "Manager not reachable";

    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _disposeCts = new();
    private IpcPipeClient? _client;
    private Task<IpcPipeClient?>? _connecting;

    public async Task<CallToolResult> CallAsync(string toolName, JsonObject arguments, string? clientName, CancellationToken cancellationToken)
    {
        IpcPipeClient? client = await GetClientAsync(clientName, cancellationToken).ConfigureAwait(false);
        if (client is null)
        {
            return ToolResults.Error(NotReachableMessage);
        }

        try
        {
            return await client.CallAsync(toolName, arguments, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ObjectDisposedException or JsonException)
        {
            // Not retried: the tool may already have run in the manager.
            LogCallFailed(logger, toolName, ex);
            return ToolResults.Error(NotReachableMessage + ": connection lost.");
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _disposeCts.CancelAsync().ConfigureAwait(false);
        Task<IpcPipeClient?>? connecting;
        lock (_gate)
        {
            connecting = _connecting;
        }

        if (connecting is not null)
        {
            try
            {
                if (await connecting.ConfigureAwait(false) is { } late)
                {
                    await late.DisposeAsync().ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        if (_client is not null)
        {
            await _client.DisposeAsync().ConfigureAwait(false);
        }

        _disposeCts.Dispose();
    }

    /// <summary>
    /// Returns the live connection or joins the one connect attempt in progress, so parallel
    /// calls share a single manager start and a single 30 s wait.
    /// </summary>
    private async Task<IpcPipeClient?> GetClientAsync(string? clientName, CancellationToken ct)
    {
        Task<IpcPipeClient?> attempt;
        IpcPipeClient? stale = null;
        lock (_gate)
        {
            if (_client is { IsConnected: true } live)
            {
                return live;
            }

            if (_connecting is null)
            {
                stale = _client;
                _client = null;
                _connecting = ConnectOrStartAsync(clientName, _disposeCts.Token);
            }

            attempt = _connecting;
        }

        if (stale is not null)
        {
            await stale.DisposeAsync().ConfigureAwait(false);
        }

        IpcPipeClient? client;
        try
        {
            client = await attempt.WaitAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            lock (_gate)
            {
                if (ReferenceEquals(_connecting, attempt) && attempt.IsCompleted)
                {
                    _connecting = null;
                    _client = attempt.IsCompletedSuccessfully ? attempt.Result : null;
                }
            }
        }

        return client;
    }

    private async Task<IpcPipeClient?> ConnectOrStartAsync(string? clientName, CancellationToken ct)
    {
        IpcPipeClient? client = await TryConnectAsync(options.ProbeTimeout, clientName, ct).ConfigureAwait(false);
        if (client is not null)
        {
            return client;
        }

        if (!launcher.TryStart())
        {
            return null;
        }

        long start = _time.GetTimestamp();
        while (true)
        {
            TimeSpan remaining = options.StartupTimeout - _time.GetElapsedTime(start);
            if (remaining <= TimeSpan.Zero)
            {
                LogNotReachable(logger, options.PipeName, options.StartupTimeout.TotalSeconds);
                return null;
            }

            client = await TryConnectAsync(remaining < options.ProbeTimeout ? remaining : options.ProbeTimeout, clientName, ct).ConfigureAwait(false);
            if (client is not null)
            {
                return client;
            }
        }
    }

    private async Task<IpcPipeClient?> TryConnectAsync(TimeSpan timeout, string? clientName, CancellationToken ct)
    {
        try
        {
            return await IpcPipeClient.ConnectAsync(options.PipeName, timeout, clientName, ct).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return null;
        }
        catch (IOException ex)
        {
            LogConnectFailed(logger, ex);
            await Task.Delay(TimeSpan.FromMilliseconds(100), _time, ct).ConfigureAwait(false);
            return null;
        }
        catch (UnauthorizedAccessException ex)
        {
            // Pipe exists but belongs to another user: never talk to it.
            LogForeignPipe(logger, options.PipeName, ex);
            await Task.Delay(TimeSpan.FromMilliseconds(100), _time, ct).ConfigureAwait(false);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Manager not reachable on pipe {Pipe} after {Seconds} s")]
    private static partial void LogNotReachable(ILogger logger, string pipe, double seconds);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Pipe connect failed")]
    private static partial void LogConnectFailed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Error, Message = "Pipe {Pipe} is owned by another user; refusing to connect")]
    private static partial void LogForeignPipe(ILogger logger, string pipe, Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Forwarding {Tool} failed")]
    private static partial void LogCallFailed(ILogger logger, string tool, Exception ex);
}
