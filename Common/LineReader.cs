using System.Text;

namespace Common;

public sealed class LineTooLongException(int maxLineBytes)
    : IOException($"Line exceeds the limit of {maxLineBytes} bytes.")
{
    public int MaxLineBytes { get; } = maxLineBytes;
}

public sealed class LineReader(Stream stream, int maxLineBytes = Limits.DefaultMaxLineBytes)
{
    private const int BlockSize = 16 * 1024;
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private byte[] _buffer = new byte[BlockSize * 2];
    private int _start;
    private int _end;
    private int _scanned;
    private bool _eof;

    public int MaxLineBytes { get; } = maxLineBytes;

    // Reads one line terminated by \n (without \r\n), null at end of stream; throws LineTooLongException over the limit.
    public async Task<string?> ReadLineAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            var newline = _buffer.AsSpan(_scanned, _end - _scanned).IndexOf((byte)'\n');
            if (newline >= 0)
            {
                var lineEnd = _scanned + newline;
                var line = TakeLine(lineEnd);
                _start = lineEnd + 1;
                _scanned = _start;
                return line;
            }

            _scanned = _end;
            var pending = _end - _start;
            var allowed = pending > 0 && _buffer[_end - 1] == (byte)'\r' ? MaxLineBytes + 1 : MaxLineBytes;
            if (pending > allowed)
            {
                throw new LineTooLongException(MaxLineBytes);
            }

            if (_eof)
            {
                if (_end == _start)
                {
                    return null;
                }

                var last = TakeLine(_end);
                _start = _end;
                _scanned = _end;
                return last;
            }

            MakeRoom();
            var read = await stream.ReadAsync(_buffer.AsMemory(_end, BlockSize), cancellationToken);
            if (read == 0)
            {
                _eof = true;
            }
            else
            {
                _end += read;
            }
        }
    }

    private string TakeLine(int lineEnd)
    {
        var length = lineEnd - _start;
        if (length > 0 && _buffer[lineEnd - 1] == (byte)'\r')
        {
            length--;
        }

        if (length > MaxLineBytes)
        {
            throw new LineTooLongException(MaxLineBytes);
        }

        return Utf8.GetString(_buffer, _start, length);
    }

    private void MakeRoom()
    {
        if (_start > 0)
        {
            var pending = _end - _start;
            Buffer.BlockCopy(_buffer, _start, _buffer, 0, pending);
            _scanned -= _start;
            _end = pending;
            _start = 0;
        }

        if (_buffer.Length - _end < BlockSize)
        {
            Array.Resize(ref _buffer, Math.Max(_buffer.Length * 2, _end + BlockSize));
        }
    }
}