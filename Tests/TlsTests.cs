using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Client;
using Common;
using Server;

namespace Tests;

public sealed class TlsTests : IAsyncLifetime
{
    private TestServer _server = null!;

    public Task InitializeAsync()
    {
        _server = new TestServer();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [Fact]
    public async Task Ac008_1_CorrectPinConnectsAndChatWorks()
    {
        using var bob = await _server.LoginAsync("bob");
        var (input, output, run) = Start(new ClientOptions("127.0.0.1", _server.Port, TestTls.ServerPin, Limits.DefaultMaxFileBytes));

        input.Add("alice");
        await bob.ReceiveUntilAsync(m => m.Content == "alice se připojil/a.");
        input.Add("ahoj přes TLS");
        var chat = await bob.ReceiveUntilAsync(m => m.Type == MessageType.Chat);
        await bob.SendChatAsync("vidím tě");
        await output.WaitForAsync("bob: vidím tě");
        input.Add("/quit");

        Assert.Equal(("alice", "ahoj přes TLS"), (chat.Sender, chat.Content));
        Assert.Equal(0, await run.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task Ac008_1_FirstStartInEmptyDirectoryGeneratesCertificateAndClientUsesServerPin()
    {
        using var directory = new TempDirectory();
        var certPath = directory.File("server.pfx");
        var pinPath = directory.File("server.pin");
        var log = new StringWriter();
        using var certificate = global::Server.Tls.Prepare(certPath, pinPath, log);
        await using var server = new StartedServer(certificate);
        var (input, output, run) = Start(new ClientOptions("127.0.0.1", server.Port, null, Limits.DefaultMaxFileBytes, pinPath));

        input.Add("alice");
        await output.WaitForAsync("Přihlášen/a jako alice.");
        input.Add("/quit");

        Assert.Equal(0, await run.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.True(File.Exists(certPath));
        Assert.Equal(global::Server.Tls.Fingerprint(certificate), File.ReadAllText(pinPath));
        Assert.Contains("Vygenerován nový certifikát", log.ToString());
        Assert.Contains(File.ReadAllText(pinPath), log.ToString());
    }

    [Fact]
    public async Task Ac008_2_WrongPinIsRejectedAndNothingIsSent()
    {
        await using var proxy = new RecordingProxy(_server.Port);
        var wrongPin = new string('a', 64);
        var (input, output, run) = Start(new ClientOptions("127.0.0.1", proxy.Port, wrongPin, Limits.DefaultMaxFileBytes));

        input.Add("alice");

        Assert.Equal(1, await run.WaitAsync(TimeSpan.FromSeconds(10)));
        var text = output.ToString();
        Assert.Contains("nesouhlasí s otiskem", text);
        Assert.Contains(wrongPin, text);
        Assert.Contains(TestTls.ServerPin, text);
        Assert.Empty(proxy.Lines);
        using var bob = await _server.LoginAsync("bob");
        await bob.SendAsync(Message.Create(MessageType.List));
        Assert.Equal("bob", string.Join(",", (await bob.ReceiveUntilAsync(m => m.Type == MessageType.List)).Items!));
    }

    [Fact]
    public async Task Ac008_2_ForeignCertificateIsRejectedAndNothingIsSent()
    {
        await using var attacker = new RecordingProxy(_server.Port, TestTls.Other);
        var (input, output, run) = Start(new ClientOptions("127.0.0.1", attacker.Port, TestTls.ServerPin, Limits.DefaultMaxFileBytes));

        input.Add("alice");

        Assert.Equal(1, await run.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Contains("nesouhlasí s otiskem", output.ToString());
        Assert.Contains(global::Server.Tls.Fingerprint(TestTls.Other), output.ToString());
        Assert.Empty(attacker.Lines);
    }

    [Fact]
    public async Task MissingPinDoesNotConnectAndSaysWhereToFindIt()
    {
        using var directory = new TempDirectory();
        var missing = directory.File("server.pin");
        var (_, output, run) = Start(new ClientOptions("127.0.0.1", _server.Port, null, Limits.DefaultMaxFileBytes, missing));

        Assert.Equal(1, await run.WaitAsync(TimeSpan.FromSeconds(5)));
        var text = output.ToString();
        Assert.Contains("--pin", text);
        Assert.Contains("server.pin", text);
        Assert.DoesNotContain("Zadej jméno", text);
    }

    [Fact]
    public async Task InvalidPinFileDoesNotConnect()
    {
        using var directory = new TempDirectory();
        var pinPath = directory.File("server.pin");
        File.WriteAllText(pinPath, "not a fingerprint");
        var (_, output, run) = Start(new ClientOptions("127.0.0.1", _server.Port, null, Limits.DefaultMaxFileBytes, pinPath));

        Assert.Equal(1, await run.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Contains("neobsahuje platný otisk", output.ToString());
    }

    [Fact]
    public async Task ServerWithoutTlsResponseTimesOutHandshake()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            var input = new ScriptedInput();
            var output = new SafeWriter();
            var client = new ChatClient(new ClientOptions("127.0.0.1", port, TestTls.ServerPin, Limits.DefaultMaxFileBytes), new ConsoleView(output), input, handshakeTimeout: TimeSpan.FromMilliseconds(300));
            input.Add("alice");

            Assert.Equal(1, await client.RunAsync().WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Contains("TLS", output.ToString());
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public async Task PlainTcpClientIsDisconnectedAndOthersContinue()
    {
        using var bob = await _server.LoginAsync("bob");
        using var plain = new TcpClient();
        await plain.ConnectAsync(IPAddress.Loopback, _server.Port);
        var stream = plain.GetStream();
        var hello = Message.Create(MessageType.Hello) with { Content = "eve", PublicKey = TestServer.NewPublicKey() };
        await stream.WriteAsync(Encoding.UTF8.GetBytes(hello.ToJson() + "\n"));

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var buffer = new byte[1024];
        try
        {
            while (await stream.ReadAsync(buffer, timeout.Token) > 0)
            {
            }
        }
        catch (IOException)
        {
        }

        using var alice = await _server.LoginAsync("alice");
        await alice.SendChatAsync("pořád to jede");
        var chat = await bob.ReceiveUntilAsync(m => m.Type == MessageType.Chat);
        Assert.Equal(("alice", "pořád to jede"), (chat.Sender, chat.Content));
        Assert.DoesNotContain("eve", chat.Content);
    }

    private static (ScriptedInput Input, SafeWriter Output, Task<int> Run) Start(ClientOptions options)
    {
        var input = new ScriptedInput();
        var output = new SafeWriter();
        var client = new ChatClient(options, new ConsoleView(output), input);
        return (input, output, client.RunAsync());
    }

    private sealed class StartedServer : IAsyncDisposable
    {
        private readonly CancellationTokenSource _stop = new();
        private readonly ChatServer _server;
        private readonly Task _accept;

        public StartedServer(X509Certificate2 certificate)
        {
            _server = new ChatServer(new ServerOptions(0, Limits.MinMaxLineBytes), certificate);
            _server.Start();
            _accept = _server.AcceptClientsAsync(_stop.Token);
        }

        public int Port => _server.Port;

        public async ValueTask DisposeAsync()
        {
            await _stop.CancelAsync();
            await _accept;
        }
    }
}

public class ServerCertificateTests
{
    [Fact]
    public void SecondStartLoadsTheSameCertificateWithoutWarning()
    {
        using var directory = new TempDirectory();
        var certPath = directory.File("server.pfx");
        var pinPath = directory.File("server.pin");
        using var first = global::Server.Tls.Prepare(certPath, pinPath, TextWriter.Null);
        var log = new StringWriter();

        using var second = global::Server.Tls.Prepare(certPath, pinPath, log);

        Assert.Equal(global::Server.Tls.Fingerprint(first), global::Server.Tls.Fingerprint(second));
        Assert.Equal(global::Server.Tls.Fingerprint(second), File.ReadAllText(pinPath));
        Assert.DoesNotContain("Vygenerován", log.ToString());
        Assert.Matches("^[0-9a-f]{64}$", File.ReadAllText(pinPath));
    }

    [Fact]
    public void CorruptedPfxFailsAndIsNotOverwritten()
    {
        using var directory = new TempDirectory();
        var certPath = directory.File("server.pfx");
        var garbage = Encoding.UTF8.GetBytes("this is not a pfx");
        File.WriteAllBytes(certPath, garbage);

        Assert.ThrowsAny<CryptographicException>(() => global::Server.Tls.Prepare(certPath, directory.File("server.pin"), TextWriter.Null));
        Assert.Equal(garbage, File.ReadAllBytes(certPath));
        Assert.False(File.Exists(directory.File("server.pin")));
    }

    [Fact]
    public void GeneratedCertificateIsSelfSignedRsaForOneYear()
    {
        using var directory = new TempDirectory();
        var path = directory.File("server.pfx");
        global::Server.Tls.Generate(path);

        using var certificate = global::Server.Tls.Load(path);

        Assert.Equal("CN=TcpChat", certificate.Subject);
        Assert.Equal(2048, certificate.GetRSAPublicKey()!.KeySize);
        Assert.InRange((certificate.NotAfter - certificate.NotBefore).TotalDays, 365, 367);
    }

    [Fact]
    public void ServerOptionsReadCertPath()
    {
        Assert.Equal("server.pfx", ServerOptions.Parse([]).CertPath);
        Assert.Equal("my.pfx", ServerOptions.Parse(["7000", "--cert", "my.pfx"]).CertPath);
        Assert.Throws<ArgumentException>(() => ServerOptions.Parse(["--cert"]));
    }
}

public class ClientPinTests
{
    [Theory]
    [InlineData("AB", "ab")]
    [InlineData("ab:", "ab")]
    [InlineData("aB", "ab")]
    public void NormalizesPinFromAnyCommonFormat(string unit, string expected)
    {
        var text = string.Concat(Enumerable.Repeat(unit, 32));

        Assert.Equal(string.Concat(Enumerable.Repeat(expected, 32)), global::Client.Tls.NormalizePin(text));
    }

    [Fact]
    public void IgnoresWhitespaceAroundPinFromFile()
    {
        Assert.Equal(new string('c', 64), global::Client.Tls.NormalizePin("  " + new string('C', 64) + "\r\n"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("zz")]
    public void RejectsTextThatIsNotAFingerprint(string unit)
    {
        Assert.Null(global::Client.Tls.NormalizePin(string.Concat(Enumerable.Repeat(unit, 32))));
    }

    [Fact]
    public void OptionPinWinsOverPinFile()
    {
        using var directory = new TempDirectory();
        var pinPath = directory.File("server.pin");
        File.WriteAllText(pinPath, new string('b', 64));

        Assert.Equal(new string('a', 64), global::Client.Tls.ResolvePin(new string('a', 64), pinPath).Pin);
        Assert.Equal(new string('b', 64), global::Client.Tls.ResolvePin(null, pinPath).Pin);
    }

    [Fact]
    public void OptionPinIsNormalizedLikeThePinFile()
    {
        var colons = string.Join(':', Enumerable.Repeat("AB", 32));

        Assert.Equal(string.Concat(Enumerable.Repeat("ab", 32)), global::Client.Tls.ResolvePin(colons, "unused").Pin);
        Assert.Null(global::Client.Tls.ResolvePin("xyz", "unused").Pin);
    }
}