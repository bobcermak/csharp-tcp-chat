using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Common;
using Server;

namespace Tests;

internal sealed class TestServer : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly ChatServer _server;
    private readonly Task _acceptLoop;

    private static readonly RateLimitSettings Generous = new(int.MaxValue, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(10));

    public TestServer(SessionLimits? limits = null, RateLimitSettings? rate = null)
    {
        _server = new ChatServer(new ServerOptions(0, Limits.MinMaxLineBytes) { Rate = rate ?? Generous }, limits);
        _server.Start();
        _acceptLoop = _server.AcceptClientsAsync(_stop.Token);
    }

    public int Port => _server.Port;

    public static string NewPublicKey()
    {
        using var key = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        return Convert.ToBase64String(key.PublicKey.ExportSubjectPublicKeyInfo());
    }

    public async Task<TestClient> ConnectAsync(int? receiveBufferSize = null)
    {
        var tcp = new TcpClient();
        if (receiveBufferSize is { } size)
        {
            tcp.ReceiveBufferSize = size;
        }

        await tcp.ConnectAsync("127.0.0.1", _server.Port);
        return new TestClient(tcp);
    }

    public async Task<TestClient> LoginAsync(string name, int? receiveBufferSize = null)
    {
        var client = await ConnectAsync(receiveBufferSize);
        await client.SendAsync(Message.Create(MessageType.Hello) with { Content = name, PublicKey = NewPublicKey() });
        var welcome = await client.ReceiveAsync();
        Assert.Equal(MessageType.Welcome, welcome?.Type);
        Assert.Equal(MessageType.Context, (await client.ReceiveAsync())?.Type);
        return client;
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _acceptLoop;
    }
}

internal sealed class TestClient(TcpClient tcp) : IDisposable
{
    private readonly NetworkStream _stream = tcp.GetStream();
    private readonly LineReader _reader = new(tcp.GetStream(), Limits.DefaultMaxLineBytes);

    public Task SendAsync(Message message) => SendAsync(message.ToJson());

    public async Task SendAsync(string line)
    {
        await _stream.WriteAsync(Encoding.UTF8.GetBytes(line + "\n"));
    }

    public Task SendChatAsync(string text) => SendAsync(Message.Create(MessageType.Chat) with { Content = text });

    public async Task<Message?> ReceiveAsync(double timeoutSeconds = 5)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
        string? line;
        try
        {
            line = await _reader.ReadLineAsync(timeout.Token);
        }
        catch (IOException)
        {
            return null;
        }

        if (line is null)
        {
            return null;
        }

        var parsed = MessageValidator.Parse(line);
        Assert.True(parsed.IsValid, parsed.Error);
        return parsed.Message;
    }

    public async Task<Message> ReceiveUntilAsync(Func<Message, bool> predicate)
    {
        while (true)
        {
            var message = await ReceiveAsync();
            Assert.NotNull(message);
            if (predicate(message))
            {
                return message;
            }
        }
    }

    public async Task AssertDisconnectedAsync()
    {
        while (await ReceiveAsync() is not null)
        {
        }
    }

    public void Dispose() => tcp.Dispose();
}