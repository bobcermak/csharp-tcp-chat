using System.Net;
using System.Net.Sockets;
using System.Text;
using Client;
using Common;

namespace Tests;

public sealed class PrivateMessageTests : IAsyncLifetime
{
    private TestServer _server = null!;
    private readonly List<RunningClient> _clients = [];

    public Task InitializeAsync()
    {
        _server = new TestServer();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        foreach (var client in _clients)
        {
            client.Input.Add("/quit");
        }

        await Task.WhenAll(_clients.Select(c => c.Run.WaitAsync(TimeSpan.FromSeconds(5))));
        await _server.DisposeAsync();
    }

    [Fact]
    public async Task Ac002_1_And_Ac010_1_OnlyRecipientReadsAndServerSeesOnlyCiphertext()
    {
        await using var proxy = new RecordingProxy(_server.Port);
        var a = await StartAsync("A", proxy.Port);
        var b = await StartAsync("B");
        var c = await StartAsync("C");

        a.Input.Add("/msg B ahoj jak se máš");

        await b.Output.WaitForAsync("A (soukromě): ahoj jak se máš");
        await Task.Delay(300);
        Assert.DoesNotContain("ahoj jak", c.Output.ToString());
        Assert.DoesNotContain("ahoj jak", a.Output.ToString());
        var lines = proxy.Lines;
        Assert.Contains(lines, line => line.Contains("\"type\":\"private\"") && line.Contains("\"ciphertext\""));
        Assert.DoesNotContain(lines, line => line.Contains("ahoj") || line.Contains(Convert.ToBase64String(Encoding.UTF8.GetBytes("ahoj jak se máš"))));
    }

    [Fact]
    public async Task Ac002_2_UnknownRecipientGetsError()
    {
        var a = await StartAsync("A");

        a.Input.Add("/msg nikdo ahoj");

        await a.Output.WaitForAsync("Uživatel nikdo není připojen.");
    }

    [Fact]
    public async Task RecipientNameIsCaseInsensitive()
    {
        var a = await StartAsync("A");
        var b = await StartAsync("Bob");

        a.Input.Add("/msg bOB zdravím");

        await b.Output.WaitForAsync("A (soukromě): zdravím");
    }

    [Fact]
    public async Task ReconnectedRecipientWithNewKeyStillReadsAndSenderIsWarned()
    {
        var a = await StartAsync("A");
        var b = await StartAsync("B");
        a.Input.Add("/msg B první");
        await b.Output.WaitForAsync("A (soukromě): první");

        b.Input.Add("/quit");
        await b.Run.WaitAsync(TimeSpan.FromSeconds(5));
        await a.Output.WaitForAsync("B se odpojil/a.");
        var b2 = await StartAsync("B");

        a.Input.Add("/msg B druhá");

        await b2.Output.WaitForAsync("A (soukromě): druhá");
        await a.Output.WaitForAsync("B má nový klíč");
    }

    [Fact]
    public async Task FingerprintsMatchOnBothSides()
    {
        var a = await StartAsync("A");
        var b = await StartAsync("B");

        a.Input.Add("/fingerprint B");
        b.Input.Add("/fingerprint A");

        await a.Output.WaitForAsync("Otisk B:");
        await b.Output.WaitForAsync("Otisk A:");
        var bAsSeenByA = Value(a.Output.ToString(), "Otisk B:");
        var bOwn = Value(b.Output.ToString(), "Tvůj otisk:");
        Assert.Equal(bOwn, bAsSeenByA);
    }

    [Fact]
    public async Task ServerRelaysOnlyEncryptedFields()
    {
        using var bob = await _server.LoginAsync("bob");
        using var alice = await _server.LoginAsync("alice");
        var nonce = Convert.ToBase64String(new byte[Limits.NonceSize]);
        var tag = Convert.ToBase64String(new byte[Limits.TagSize]);

        await alice.SendAsync(Message.Create(MessageType.Private) with
        {
            Target = "bob",
            Nonce = nonce,
            Ciphertext = "AAAA",
            Tag = tag,
            Content = "plain",
            PublicKey = TestServer.NewPublicKey(),
            Items = ["x"],
        });

        var relayed = await bob.ReceiveUntilAsync(m => m.Type == MessageType.Private);
        Assert.Equal(("alice", "bob", nonce, "AAAA", tag), (relayed.Sender, relayed.Target, relayed.Nonce, relayed.Ciphertext, relayed.Tag));
        Assert.Null(relayed.Content);
        Assert.Null(relayed.PublicKey);
        Assert.Null(relayed.Items);
    }

    [Fact]
    public async Task ReceiptIsNotSilentlyDropped()
    {
        using var bob = await _server.LoginAsync("bob");
        using var alice = await _server.LoginAsync("alice");

        await alice.SendAsync(Message.Create(MessageType.Receipt) with { Target = "bob", RefId = Message.NewId() });

        Assert.Equal(MessageType.Error, (await alice.ReceiveUntilAsync(m => m.Type == MessageType.Error)).Type);
    }

    private static string Value(string output, string label)
    {
        var line = output.Split('\n').First(l => l.StartsWith(label, StringComparison.Ordinal));
        return line[label.Length..].Trim();
    }

    private async Task<RunningClient> StartAsync(string name, int? port = null)
    {
        var input = new ScriptedInput();
        var output = new SafeWriter();
        var client = new ChatClient(new ClientOptions("127.0.0.1", port ?? _server.Port, null, Limits.DefaultMaxFileBytes), new ConsoleView(output), input);
        var running = new RunningClient(input, output, client.RunAsync());
        _clients.Add(running);
        input.Add(name);
        await output.WaitForAsync($"Přihlášen/a jako {name}.");
        return running;
    }

    private sealed record RunningClient(ScriptedInput Input, SafeWriter Output, Task<int> Run);

    private sealed class RecordingProxy : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly int _target;
        private readonly CancellationTokenSource _stop = new();
        private readonly List<string> _lines = [];
        private readonly Task _accept;

        public RecordingProxy(int target)
        {
            _target = target;
            _listener.Start();
            _accept = AcceptAsync();
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        public IReadOnlyList<string> Lines
        {
            get
            {
                lock (_lines)
                {
                    return [.. _lines];
                }
            }
        }

        private async Task AcceptAsync()
        {
            try
            {
                using var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                using var server = new TcpClient();
                await server.ConnectAsync(IPAddress.Loopback, _target, _stop.Token);
                await Task.WhenAny(PumpAsync(client.GetStream(), server.GetStream()), PumpAsync(server.GetStream(), client.GetStream()));
            }
            catch (Exception e) when (e is OperationCanceledException or IOException or SocketException)
            {
            }
        }

        private async Task PumpAsync(NetworkStream from, NetworkStream to)
        {
            var reader = new LineReader(from);
            while (await reader.ReadLineAsync(_stop.Token) is { } line)
            {
                lock (_lines)
                {
                    _lines.Add(line);
                }

                await to.WriteAsync(Encoding.UTF8.GetBytes(line + "\n"), _stop.Token);
            }
        }

        public async ValueTask DisposeAsync()
        {
            await _stop.CancelAsync();
            _listener.Stop();
            await _accept;
        }
    }
}