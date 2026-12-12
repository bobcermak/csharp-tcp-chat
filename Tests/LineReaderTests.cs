using System.Text;
using Common;

namespace Tests;

public class LineReaderTests
{
    private static LineReader Reader(string text, int maxLineBytes = Limits.DefaultMaxLineBytes, int chunk = int.MaxValue) =>
        new(new ChunkedStream(Encoding.UTF8.GetBytes(text), chunk), maxLineBytes);

    [Fact]
    public async Task ReadsLinesUntilEndOfStream()
    {
        var reader = Reader("first\nsecond\n");

        Assert.Equal("first", await reader.ReadLineAsync());
        Assert.Equal("second", await reader.ReadLineAsync());
        Assert.Null(await reader.ReadLineAsync());
    }

    [Fact]
    public async Task StripsCarriageReturn()
    {
        var reader = Reader("a\r\nb\n");

        Assert.Equal("a", await reader.ReadLineAsync());
        Assert.Equal("b", await reader.ReadLineAsync());
    }

    [Fact]
    public async Task ReturnsUnterminatedLastLine()
    {
        var reader = Reader("one\nlast");

        Assert.Equal("one", await reader.ReadLineAsync());
        Assert.Equal("last", await reader.ReadLineAsync());
        Assert.Null(await reader.ReadLineAsync());
    }

    [Fact]
    public async Task ReturnsEmptyLine()
    {
        var reader = Reader("\nx\n");

        Assert.Equal("", await reader.ReadLineAsync());
        Assert.Equal("x", await reader.ReadLineAsync());
    }

    [Fact]
    public async Task JoinsLineSplitAcrossManyReads()
    {
        var line = new string('x', 50_000);
        var reader = Reader(line + "\nnext\n", chunk: 7);

        Assert.Equal(line, await reader.ReadLineAsync());
        Assert.Equal("next", await reader.ReadLineAsync());
    }

    [Fact]
    public async Task DecodesMultiByteCharacterSplitAcrossReads()
    {
        var reader = Reader("Příliš žluťoučký kůň\n", chunk: 1);

        Assert.Equal("Příliš žluťoučký kůň", await reader.ReadLineAsync());
    }

    [Fact]
    public async Task AcceptsLineExactlyAtLimit()
    {
        var line = new string('a', 1000);
        var reader = Reader(line + "\n", maxLineBytes: 1000, chunk: 300);

        Assert.Equal(line, await reader.ReadLineAsync());
    }

    [Fact]
    public async Task AcceptsCrLfLineAtLimitWhenNewlineArrivesLater()
    {
        var line = new string('a', 1000);
        var stream = new ScriptedStream([Encoding.UTF8.GetBytes(line + "\r"), Encoding.UTF8.GetBytes("\n")]);
        var reader = new LineReader(stream, 1000);

        Assert.Equal(line, await reader.ReadLineAsync());
    }

    [Fact]
    public async Task ThrowsWhenLineExceedsLimit()
    {
        var reader = Reader(new string('a', 1001) + "\n", maxLineBytes: 1000, chunk: 300);

        await Assert.ThrowsAsync<LineTooLongException>(() => reader.ReadLineAsync());
    }

    [Fact]
    public async Task ThrowsOnOverlongLineWithoutNewlineBeforeEndOfStream()
    {
        var stream = new ChunkedStream(Encoding.UTF8.GetBytes(new string('a', 5000)), 100);
        var reader = new LineReader(stream, 1000);

        await Assert.ThrowsAsync<LineTooLongException>(() => reader.ReadLineAsync());
        Assert.True(stream.Position <= 1000 + 16 * 1024, "reader must stop reading soon after the limit");
    }

    [Fact]
    public async Task ThrowsOnDefaultLimit()
    {
        var reader = Reader(new string('a', Limits.DefaultMaxLineBytes + 1) + "\n");

        await Assert.ThrowsAsync<LineTooLongException>(() => reader.ReadLineAsync());
    }

    [Fact]
    public async Task ReadsLinesFollowingAnotherInTheSameBlock()
    {
        var reader = Reader("a\nb\nc\n", chunk: 1000);

        Assert.Equal("a", await reader.ReadLineAsync());
        Assert.Equal("b", await reader.ReadLineAsync());
        Assert.Equal("c", await reader.ReadLineAsync());
        Assert.Null(await reader.ReadLineAsync());
    }

    private sealed class ChunkedStream(byte[] data, int chunk) : MemoryStream(data)
    {
        public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, chunk));

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            base.ReadAsync(buffer, offset, Math.Min(count, chunk), cancellationToken);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..Math.Min(buffer.Length, chunk)], cancellationToken);
    }

    private sealed class ScriptedStream(byte[][] reads) : Stream
    {
        private int _next;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_next >= reads.Length)
            {
                return 0;
            }

            var data = reads[_next++];
            data.CopyTo(buffer, offset);
            return data.Length;
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}