using System.Text.Json;

namespace IntranetMcp.Core.Ipc;

/// <summary>
/// JSON-lines framing over a stream: one compact JSON object per line, UTF-8, '\n' terminated.
/// Writes are serialized by a lock so concurrent tool calls never interleave; there is one reader.
/// </summary>
public sealed class IpcConnection : IAsyncDisposable
{
    private readonly Stream _stream;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private byte[] _buffer = new byte[16 * 1024];
    private int _start;
    private int _end;

    public IpcConnection(Stream stream)
    {
        _stream = stream;
    }

    public async Task SendAsync(IpcMessage message, CancellationToken cancellationToken)
    {
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(message, IpcProtocol.JsonOptions);
        if (json.Length + 1 > IpcProtocol.MaxLineBytes)
        {
            throw new InvalidDataException($"IPC message of {json.Length} bytes exceeds the limit of {IpcProtocol.MaxLineBytes} bytes.");
        }

        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _stream.WriteAsync(json, CancellationToken.None).ConfigureAwait(false);
            await _stream.WriteAsync("\n"u8.ToArray(), CancellationToken.None).ConfigureAwait(false);
            await _stream.FlushAsync(CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>Reads the next message; <c>null</c> on a clean end of stream.</summary>
    public async Task<IpcMessage?> ReceiveAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            int newline = Array.IndexOf(_buffer, (byte)'\n', _start, _end - _start);
            if (newline >= 0)
            {
                ReadOnlyMemory<byte> line = _buffer.AsMemory(_start, newline - _start);
                _start = newline + 1;
                if (line.Length == 0 || (line.Length == 1 && line.Span[0] == (byte)'\r'))
                {
                    continue;
                }

                return Parse(line.Span);
            }

            if (_end - _start >= IpcProtocol.MaxLineBytes)
            {
                throw new InvalidDataException($"IPC line exceeds {IpcProtocol.MaxLineBytes} bytes.");
            }

            Compact();
            int read = await _stream.ReadAsync(_buffer.AsMemory(_end), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                if (_end > _start)
                {
                    throw new EndOfStreamException("IPC stream ended inside a line.");
                }

                return null;
            }

            _end += read;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stream.DisposeAsync().ConfigureAwait(false);
        _writeLock.Dispose();
    }

    private static IpcMessage Parse(ReadOnlySpan<byte> line)
    {
        try
        {
            IpcMessage message = JsonSerializer.Deserialize<IpcMessage>(line, IpcProtocol.JsonOptions)
                ?? throw new InvalidDataException("IPC line contains null.");
            return string.IsNullOrEmpty(message.Type) ? throw new InvalidDataException("IPC message without type.") : message;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("IPC line is not a valid message.", ex);
        }
    }

    private void Compact()
    {
        if (_start > 0)
        {
            Buffer.BlockCopy(_buffer, _start, _buffer, 0, _end - _start);
            _end -= _start;
            _start = 0;
        }

        if (_end == _buffer.Length)
        {
            int size = Math.Min(_buffer.Length * 2, IpcProtocol.MaxLineBytes + 1);
            byte[] bigger = new byte[size];
            Buffer.BlockCopy(_buffer, 0, bigger, 0, _end);
            _buffer = bigger;
        }
    }
}
