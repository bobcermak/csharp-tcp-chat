using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Common;
using Server;

namespace Tests;

internal static class TestTls
{
    private static readonly Lazy<X509Certificate2> LazyServer = new(() => Create("server"));
    private static readonly Lazy<X509Certificate2> LazyOther = new(() => Create("other"));

    public static X509Certificate2 Server => LazyServer.Value;

    public static X509Certificate2 Other => LazyOther.Value;

    public static string ServerPin => global::Server.Tls.Fingerprint(Server);

    private static X509Certificate2 Create(string name)
    {
        using var directory = new TempDirectory();
        var path = directory.File(name + ".pfx");
        global::Server.Tls.Generate(path);
        return global::Server.Tls.Load(path);
    }

    public static async Task<SslStream> AcceptAsync(Stream inner, X509Certificate2 certificate, CancellationToken cancellationToken = default)
    {
        var ssl = new SslStream(inner, leaveInnerStreamOpen: false);
        await ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = certificate }, cancellationToken);
        return ssl;
    }

    public static async Task<SslStream> ConnectAsync(Stream inner, string pin, CancellationToken cancellationToken = default)
    {
        var ssl = new SslStream(inner, leaveInnerStreamOpen: false);
        await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
        {
            TargetHost = "localhost",
            EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
            RemoteCertificateValidationCallback = (_, certificate, _, _) => certificate is not null && global::Server.Tls.Fingerprint(certificate) == pin,
        }, cancellationToken);
        return ssl;
    }
}

internal sealed class TempDirectory : IDisposable
{
    public TempDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tcpchat-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}

internal sealed class TestServer : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly ChatServer _server;
    private readonly Task _acceptLoop;

    private static readonly RateLimitSettings Generous = new(int.MaxValue, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(10));

    public TestServer(SessionLimits? limits = null, RateLimitSettings? rate = null, long maxFileBytes = Limits.DefaultMaxFileBytes)
    {
        _server = new ChatServer(new ServerOptions(0, Limits.MinMaxLineBytes) { Rate = rate ?? Generous, MaxFileBytes = maxFileBytes }, TestTls.Server, limits);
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
        return new TestClient(tcp, await TestTls.ConnectAsync(tcp.GetStream(), TestTls.ServerPin));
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

internal sealed class TestClient(TcpClient tcp, Stream stream) : IDisposable
{
    private readonly Stream _stream = stream;
    private readonly LineReader _reader = new(stream, Limits.DefaultMaxLineBytes);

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

    public void Dispose()
    {
        _stream.Dispose();
        tcp.Dispose();
    }
}