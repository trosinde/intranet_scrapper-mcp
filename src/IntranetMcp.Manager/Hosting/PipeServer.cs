using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using IntranetMcp.Core.Hosting;

namespace IntranetMcp.Manager.Hosting;

internal sealed record PipeServerSettings(string PipeName, string UserSid);

/// <summary>
/// Accepts bridge connections on the per-user pipe. Each connection is one MCP session; all sessions share
/// one tool registry. Only the own user may connect, never over the network.
/// </summary>
internal sealed partial class PipeServer(PipeServerSettings settings, McpSession session, ILogger<PipeServer> logger) : BackgroundService
{
    private readonly List<Task> _sessions = [];
    private readonly Lock _gate = new();
    private int _active;

    /// <summary>Raised on a thread-pool thread whenever a client connects or disconnects.</summary>
    public event EventHandler? SessionsChanged;

    public int ActiveSessions => Volatile.Read(ref _active);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogListening(settings.PipeName);
        while (!stoppingToken.IsCancellationRequested)
        {
            var pipe = CreatePipe();
            try
            {
                await pipe.WaitForConnectionAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                await pipe.DisposeAsync().ConfigureAwait(false);
                break;
            }
            catch (IOException ex)
            {
                LogAcceptFailed(ex);
                await pipe.DisposeAsync().ConfigureAwait(false);
                continue;
            }

            var running = ServeAsync(pipe, stoppingToken);
            lock (_gate)
            {
                _sessions.RemoveAll(t => t.IsCompleted);
                _sessions.Add(running);
            }
        }

        Task[] remaining;
        lock (_gate)
        {
            remaining = [.. _sessions];
        }

        await Task.WhenAll(remaining).ConfigureAwait(false);
    }

    private async Task ServeAsync(NamedPipeServerStream pipe, CancellationToken stoppingToken)
    {
        await Task.Yield(); // leave the accept loop before the session starts
        Changed(+1);
        try
        {
            await session.RunAsync(pipe, pipe, stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException ex)
        {
            LogClientGone(ex.Message);
        }
#pragma warning disable CA1031 // One broken session must never stop the server.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogSessionFailed(ex);
        }
        finally
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            Changed(-1);
        }
    }

    private void Changed(int delta)
    {
        var now = Interlocked.Add(ref _active, delta);
        LogSessions(now);
        SessionsChanged?.Invoke(this, EventArgs.Empty);
    }

    private NamedPipeServerStream CreatePipe()
    {
        var user = new SecurityIdentifier(settings.UserSid);
        var security = new PipeSecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        // The bridge connects with CurrentUserOnly, which compares the pipe owner with the token's default
        // owner. That is the user normally, but BUILTIN\Administrators in an elevated process (e.g. CI runners).
        using (var identity = WindowsIdentity.GetCurrent())
        {
            security.SetOwner(identity.Owner ?? user);
        }

        security.AddAccessRule(new PipeAccessRule(user, PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));

        return NamedPipeServerStreamAcl.Create(
            settings.PipeName,
            PipeDirection.InOut,
            NamedPipeServerStream.MaxAllowedServerInstances,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous,
            inBufferSize: 0,
            outBufferSize: 0,
            security);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Listening on pipe {PipeName}")]
    private partial void LogListening(string pipeName);

    [LoggerMessage(Level = LogLevel.Information, Message = "Active MCP sessions: {Count}")]
    private partial void LogSessions(int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Pipe accept failed")]
    private partial void LogAcceptFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Client disconnected: {Reason}")]
    private partial void LogClientGone(string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "MCP session failed")]
    private partial void LogSessionFailed(Exception exception);
}
