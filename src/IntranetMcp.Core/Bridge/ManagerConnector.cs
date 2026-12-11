namespace IntranetMcp.Core.Bridge;

/// <summary>Opens the connection to the manager's pipe. Returns <see langword="null"/> when nothing answered in time.</summary>
public interface IPipeConnector
{
    Task<Stream?> TryConnectAsync(TimeSpan timeout, CancellationToken cancellationToken);
}

/// <summary>Starts the manager process.</summary>
public interface IManagerStarter
{
    void Start();
}

/// <summary>The manager could not be reached; the message is meant for the MCP client's log.</summary>
public sealed class ManagerUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);

/// <summary>
/// Connects the bridge to the manager. If the manager is not running, the bridge starts it and
/// waits at most <see cref="StartTimeout"/> (spec section 3).
/// </summary>
public sealed class ManagerConnector(IPipeConnector pipe, IManagerStarter starter, TimeProvider time)
{
    public static readonly TimeSpan FirstAttempt = TimeSpan.FromMilliseconds(500);
    public static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan RetrySlice = TimeSpan.FromSeconds(1);

    public async Task<Stream> ConnectAsync(CancellationToken cancellationToken)
    {
        var running = await pipe.TryConnectAsync(FirstAttempt, cancellationToken).ConfigureAwait(false);
        if (running is not null)
        {
            return running;
        }

        try
        {
            starter.Start();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new ManagerUnavailableException($"{ProductInfo.ManagerExeName} could not be started: {ex.Message}", ex);
        }

        var deadline = time.GetUtcNow() + StartTimeout;
        while (true)
        {
            var remaining = deadline - time.GetUtcNow();
            if (remaining <= TimeSpan.Zero)
            {
                throw new ManagerUnavailableException(
                    $"{ProductInfo.ManagerExeName} did not answer within {StartTimeout.TotalSeconds:0} s.");
            }

            var slice = remaining < RetrySlice ? remaining : RetrySlice;
            var stream = await pipe.TryConnectAsync(slice, cancellationToken).ConfigureAwait(false);
            if (stream is not null)
            {
                return stream;
            }
        }
    }
}
