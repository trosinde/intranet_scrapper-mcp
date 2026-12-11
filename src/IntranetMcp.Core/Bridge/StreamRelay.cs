namespace IntranetMcp.Core.Bridge;

/// <summary>
/// Copies bytes between the MCP client (stdin/stdout) and the manager's pipe without reading them
/// (decision 0002). Ends as soon as either side closes.
/// </summary>
public static class StreamRelay
{
    private const int BufferSize = 16 * 1024;

    public static async Task RunAsync(Stream clientInput, Stream clientOutput, Stream manager, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(clientInput);
        ArgumentNullException.ThrowIfNull(clientOutput);
        ArgumentNullException.ThrowIfNull(manager);

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var toManager = PumpAsync(clientInput, manager, stop.Token);
        var toClient = PumpAsync(manager, clientOutput, stop.Token);

        var first = await Task.WhenAny(toManager, toClient).ConfigureAwait(false);
        await stop.CancelAsync().ConfigureAwait(false);
        await first.ConfigureAwait(false); // surface a failure of the side that ended first

        try
        {
            await Task.WhenAll(toManager, toClient).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // The other direction was stopped on purpose.
        }
    }

    private static async Task PumpAsync(Stream source, Stream target, CancellationToken cancellationToken)
    {
        var buffer = new byte[BufferSize];
        while (true)
        {
            var read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                return;
            }

            await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            await target.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
