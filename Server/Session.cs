using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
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
    private const string P256Oid = "1.2.840.10045.3.1.7";
    private static readonly string[] P256Names = ["nistP256", "ECDH_P256", "ECDSA_P256", "secp256r1"];
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private readonly Stream _stream;
    private readonly ServerContext _server;
    private readonly Socket? _socket;
    private readonly Channel<byte[]> _outgoing;
    private readonly CancellationTokenSource _close = new();
    private readonly CancellationTokenSource _writerAbort = new();
    private readonly Queue<long> _recentLines = new();
    private readonly RateLimiter _rateLimiter;
    private long _queuedBytes;
    private int _closeRequested;
    private int _state = (int)SessionState.AwaitingHello;

    public Session(Stream stream, ServerContext server, Socket? socket = null)
    {
        _stream = stream;
        _server = server;
        _socket = socket;
        _rateLimiter = new RateLimiter(server.Rate, server.Time);
        _outgoing = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(server.Limits.QueueCapacity)
        {
            SingleReader = true,
            FullMode = BoundedChannelFullMode.Wait,
        });
    }

    private volatile string? _name;

    public string? Name { get => _name; set => _name = value; }

    public string? PublicKey { get; private set; }

    public Room? Room { get; set; }

    public SessionState State => (SessionState)Volatile.Read(ref _state);

    // Queues a message for this client without blocking; a full queue means a slow client, so the session is asked to close.
    public bool Send(Message message) => Send(Encode(message));

    public static byte[] Encode(Message message) => Utf8.GetBytes(message.ToJson() + "\n");

    public bool Send(byte[] bytes)
    {
        if (Volatile.Read(ref _closeRequested) != 0)
        {
            return false;
        }

        if (Interlocked.Add(ref _queuedBytes, bytes.Length) > _server.Limits.QueueMaxBytes || !_outgoing.Writer.TryWrite(bytes))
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

    // Only asks for the close: the token is cancelled on the thread pool so callers holding a lock never run cleanup inline.
    public void RequestClose()
    {
        if (Interlocked.Exchange(ref _closeRequested, 1) == 0)
        {
            ThreadPool.QueueUserWorkItem(static close => ((CancellationTokenSource)close!).Cancel(), _close);
        }
    }

    public Task HandleListAsync(Message request)
    {
        Send(Message.Create(MessageType.List) with { Items = _server.Users.Names() });
        return Task.CompletedTask;
    }

    public Task HandleNickAsync(Message request)
    {
        var newName = request.Content!;
        var result = _server.Users.TryRename(this, newName, static (oldName, name) =>
            Encode(Message.Create(MessageType.NickChanged) with { Content = oldName, Target = name }));
        switch (result)
        {
            case RenameResult.Taken:
                Send(Message.ErrorText($"Jméno {newName} je obsazené.", request.Id));
                break;
            case RenameResult.Unchanged:
                Send(Message.ErrorText($"Už se jmenuješ {newName}.", request.Id));
                break;
            case RenameResult.NotRegistered:
                Send(Message.ErrorText("Nejsi přihlášen/a.", request.Id));
                break;
        }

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
            SendAndClose(Message.ErrorText($"Řádek je delší než {_server.MaxLineBytes} B."));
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
        var reader = new LineReader(_stream, _server.MaxLineBytes);
        while (!cancellationToken.IsCancellationRequested && Volatile.Read(ref _closeRequested) == 0)
        {
            var line = State == SessionState.AwaitingHello
                ? await ReadHelloLineAsync(reader, cancellationToken)
                : await reader.ReadLineAsync(cancellationToken);
            if (line is null)
            {
                return;
            }

            if (IsFlooding())
            {
                SendAndClose(Message.ErrorText($"Příliš mnoho zpráv (víc než {_server.Limits.FloodLimit} za sekundu), spojení je ukončeno."));
                return;
            }

            var parsed = MessageValidator.Parse(line);
            if (State == SessionState.AwaitingHello)
            {
                if (parsed.Message is not { Type: MessageType.Hello } hello)
                {
                    SendAndClose(Message.ErrorText(parsed.Error ?? "Nejdřív se přihlas zprávou hello.", parsed.RefId ?? parsed.Message?.Id));
                    return;
                }

                if (!Login(hello))
                {
                    return;
                }

                continue;
            }

            if (parsed.Message is null)
            {
                Send(Message.ErrorText(parsed.Error!, parsed.RefId));
                continue;
            }

            if (IsRateLimited(parsed.Message.Type) && !_rateLimiter.TryPass(out var reply))
            {
                if (reply is not null)
                {
                    Send(reply with { RefId = parsed.Message.Id });
                }

                continue;
            }

            await _server.Router.RouteAsync(this, parsed.Message with { Sender = Name });
        }
    }

    private bool Login(Message hello)
    {
        var name = hello.Content!;
        if (!IsP256PublicKey(hello.PublicKey!))
        {
            SendAndClose(Message.ErrorText("Neplatný veřejný klíč, očekává se ECDH P-256.", hello.Id));
            return false;
        }

        PublicKey = hello.PublicKey;
        if (!_server.Users.TryAdd(name, this, Message.Create(MessageType.Welcome) with { Content = name }))
        {
            SendAndClose(Message.ErrorText($"Jméno {name} je obsazené.", hello.Id));
            return false;
        }

        Interlocked.CompareExchange(ref _state, (int)SessionState.LoggedIn, (int)SessionState.AwaitingHello);
        _server.Rooms.EnterPublic(this);
        return true;
    }

    private static bool IsP256PublicKey(string base64)
    {
        try
        {
            var bytes = Convert.FromBase64String(base64);
            using var key = ECDiffieHellman.Create();
            key.ImportSubjectPublicKeyInfo(bytes, out var read);
            var curve = key.ExportParameters(includePrivateParameters: false).Curve;
            return read == bytes.Length
                && curve.IsNamed
                && (curve.Oid?.Value == P256Oid || P256Names.Contains(curve.Oid?.FriendlyName));
        }
        catch (Exception e) when (e is CryptographicException or FormatException)
        {
            return false;
        }
    }

    private static bool IsRateLimited(MessageType type) => type is MessageType.Chat or MessageType.Private or MessageType.Nick
        or MessageType.Join or MessageType.Leave or MessageType.List or MessageType.Rooms or MessageType.FileStart;

    private bool IsFlooding()
    {
        var now = _server.Time.GetTimestamp();
        while (_recentLines.Count > 0 && _server.Time.GetElapsedTime(_recentLines.Peek(), now) >= _server.Limits.FloodWindow)
        {
            _recentLines.Dequeue();
        }

        _recentLines.Enqueue(now);
        return _recentLines.Count > _server.Limits.FloodLimit;
    }

    private async Task<string?> ReadHelloLineAsync(LineReader reader, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_server.Limits.HelloTimeout);
        try
        {
            return await reader.ReadLineAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            SendAndClose(Message.ErrorText("Přihlášení vypršelo."));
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

    // Cleans up exactly once from the session's own task: unregisters, announces the departure, drains the writer and closes the connection.
    private async Task CloseAsync(Task writer)
    {
        Volatile.Write(ref _state, (int)SessionState.Closing);
        RequestClose();
        _server.Users.Remove(this);
        _server.Rooms.Exit(this, disconnected: true);
        _server.Router.Disconnected(this);
        _outgoing.Writer.TryComplete();
        if (await Task.WhenAny(writer, Task.Delay(_server.Limits.WriterDrainTimeout)) != writer)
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
            if (_stream is SslStream ssl && !_writerAbort.IsCancellationRequested)
            {
                await ssl.ShutdownAsync().WaitAsync(_server.Limits.LingerTimeout);
            }

            _socket.Shutdown(SocketShutdown.Send);
            using var timeout = new CancellationTokenSource(_server.Limits.LingerTimeout);
            var buffer = new byte[16 * 1024];
            while (await _socket.ReceiveAsync(buffer, SocketFlags.None, timeout.Token) > 0)
            {
            }
        }
        catch (Exception e) when (e is SocketException or OperationCanceledException or ObjectDisposedException or IOException or InvalidOperationException or NotSupportedException or TimeoutException)
        {
        }
    }
}