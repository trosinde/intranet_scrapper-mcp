using System.IO.Pipes;
using IntranetMcp.Core.Bridge;

namespace IntranetMcp.Stdio;

/// <summary>
/// Connects to the manager's pipe. <see cref="PipeOptions.CurrentUserOnly"/> makes Windows check that the
/// pipe belongs to the current user, so no other account can pose as the manager.
/// </summary>
internal sealed class NamedPipeConnector(string pipeName) : IPipeConnector
{
    public async Task<Stream?> TryConnectAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        var pipe = new NamedPipeClientStream(
            ".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        try
        {
            await pipe.ConnectAsync(timeout, cancellationToken).ConfigureAwait(false);
            return pipe;
        }
        catch (TimeoutException)
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            return null;
        }
        catch (UnauthorizedAccessException ex)
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            throw new ManagerUnavailableException("The manager pipe belongs to another user; connection refused.", ex);
        }
        catch
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }
}
