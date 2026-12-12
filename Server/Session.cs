using System.Net.Sockets;
using System.Text;
using System.Threading.Channels;
using Common;

namespace Server;

internal enum SessionState
{
    AwaitingHello,
    LoggedIn,
    Closing,
    Closed,
}

internal sealed class Session
{
    public const int QueueCapacity = 1000;
    public const long QueueMaxBytes = 4 * 1024 * 1024;
    public static readonly TimeSpan HelloTimeout = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan WriterDrainTimeout = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan LingerTimeout = TimeSpan.FromSeconds(1);

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private readonly Stream _stream;
    private readonly int _maxLineBytes;
    private readonly Router _router;
    private readonly Socket? _socket;
    private readonly Channel<byte[]> _outgoing = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(QueueCapacity)
    {
        SingleReader = true,
        FullMode = BoundedChannelFullMode.Wait,
    });
    private readonly CancellationTokenSource _close = new();
    private readonly CancellationTokenSource _writerAbort = new();
    private long _queuedBytes;
    private int _state = (int)SessionState.AwaitingHello;

    public Session(Stream stream, int maxLineBytes, Router router, Socket? socket = null)
    {
        _stream = stream;
        _maxLineBytes = maxLineBytes;
        _router = router;
        _socket = socket;
    }

    public string? Name { get; set; }

    public string? PublicKey { get; set; }

    public SessionState State => (SessionState)Volatile.Read(ref _state);

    public CancellationToken Closing => _close.Token;

    // Queues a message for this client without blocking; a full queue means a slow client, so the session is asked to close.
    public bool Send(Message message)
    {
        if (_close.IsCancellationRequested)
        {
            return false;
        }

        var bytes = Utf8.GetBytes(message.ToJson() + "\n");
        if (Interlocked.Add(ref _queuedBytes, bytes.Length) > QueueMaxBytes || !_outgoing.Writer.TryWrite(bytes))
        {
            Interlocked.Add(ref _queuedBytes, -bytes.Length);
            RequestClose();
            return false;
        }

        return true;
    }

    public void SendAndClose(Message message)
    {
        Send(message);
        _outgoing.Writer.TryComplete();
        RequestClose();
    }

    public void RequestClose() => _close.Cancel();

    public void MarkLoggedIn(string name, string publicKey)
    {
        Name = name;
        PublicKey = publicKey;
        Interlocked.CompareExchange(ref _state, (int)SessionState.LoggedIn, (int)SessionState.AwaitingHello);
    }

    public Task HandleHelloAsync(Message hello)
    {
        SendAndClose(Message.ErrorText("Login is not available yet.", hello.Id));
        return Task.CompletedTask;
    }

    public Task HandleListAsync(Message request)
    {
        Send(Message.ErrorText("/list is not available yet.", request.Id));
        return Task.CompletedTask;
    }

    public Task HandleNickAsync(Message request)
    {
        Send(Message.ErrorText("/nick is not available yet.", request.Id));
        return Task.CompletedTask;
    }

    // Runs the session: reads and dispatches messages until the client leaves or the session is asked to close, then cleans up once.
    public async Task RunAsync(CancellationToken serverStopping)
    {
        var writer = Task.Run(WriteLoopAsync, CancellationToken.None);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(_close.Token, serverStopping);
        try
        {
            await ReadLoopAsync(stop.Token);
        }
        catch (LineTooLongException)
        {
            SendAndClose(Message.ErrorText($"Line is longer than {_maxLineBytes} bytes."));
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        finally
        {
            await CloseAsync(writer);
        }
    }

    private async Task ReadLoopAsync(CancellationToken cancellationToken)
    {
        var reader = new LineReader(_stream, _maxLineBytes);
        while (!cancellationToken.IsCancellationRequested)
        {
            var line = State == SessionState.AwaitingHello
                ? await ReadHelloLineAsync(reader, cancellationToken)
                : await reader.ReadLineAsync(cancellationToken);
            if (line is null)
            {
                return;
            }

            var parsed = MessageValidator.Parse(line);
            if (State == SessionState.AwaitingHello)
            {
                if (parsed.Message is not { Type: MessageType.Hello } hello)
                {
                    SendAndClose(Message.ErrorText(parsed.Error ?? "Log in with hello first.", parsed.RefId ?? parsed.Message?.Id));
                    return;
                }

                await HandleHelloAsync(hello);
                continue;
            }

            if (parsed.Message is null)
            {
                Send(Message.ErrorText(parsed.Error!, parsed.RefId));
                continue;
            }

            await _router.RouteAsync(this, parsed.Message with { Sender = Name });
        }
    }

    private async Task<string?> ReadHelloLineAsync(LineReader reader, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(HelloTimeout);
        try
        {
            return await reader.ReadLineAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            SendAndClose(Message.ErrorText("Login timed out."));
            return null;
        }
    }

    private async Task WriteLoopAsync()
    {
        try
        {
            await foreach (var bytes in _outgoing.Reader.ReadAllAsync(_writerAbort.Token))
            {
                Interlocked.Add(ref _queuedBytes, -bytes.Length);
                await _stream.WriteAsync(bytes, _writerAbort.Token);
                if (!_outgoing.Reader.TryPeek(out _))
                {
                    await _stream.FlushAsync(_writerAbort.Token);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException)
        {
            RequestClose();
        }
        catch (ObjectDisposedException)
        {
            RequestClose();
        }
    }

    private async Task CloseAsync(Task writer)
    {
        Volatile.Write(ref _state, (int)SessionState.Closing);
        RequestClose();
        _outgoing.Writer.TryComplete();
        if (await Task.WhenAny(writer, Task.Delay(WriterDrainTimeout)) != writer)
        {
            await _writerAbort.CancelAsync();
        }

        await writer;
        await LingerAsync();
        await _stream.DisposeAsync();
        Volatile.Write(ref _state, (int)SessionState.Closed);
    }

    // Sends FIN and discards unread input for a moment, so closing with unread data does not reset the connection and drop the last error.
    private async Task LingerAsync()
    {
        if (_socket is null)
        {
            return;
        }

        try
        {
            _socket.Shutdown(SocketShutdown.Send);
            using var timeout = new CancellationTokenSource(LingerTimeout);
            var buffer = new byte[16 * 1024];
            while (await _socket.ReceiveAsync(buffer, SocketFlags.None, timeout.Token) > 0)
            {
            }
        }
        catch (Exception e) when (e is SocketException or OperationCanceledException or ObjectDisposedException)
        {
        }
    }
}