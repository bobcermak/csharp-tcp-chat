using Client;
using Common;
using Server;

namespace Tests;

public class PendingReceiptsTests
{
    private sealed class ManualTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static (Session A, Session B, Session C) Sessions()
    {
        var users = new UserRegistry();
        var rooms = new RoomManager();
        var context = new ServerContext(users, rooms, new Router(new RoomRouter(rooms), new PrivateRelay(users), new FileRelay(users, Limits.DefaultMaxFileBytes)), SessionLimits.Default, Limits.DefaultMaxLineBytes, TimeProvider.System, RateLimitSettings.Default);
        return (new Session(new MemoryStream(), context), new Session(new MemoryStream(), context), new Session(new MemoryStream(), context));
    }

    [Fact]
    public void ReceiptIsConsumedOnceAndOnlyByTheRecipient()
    {
        var (a, b, c) = Sessions();
        var receipts = new PendingReceipts(TimeProvider.System);
        receipts.Add("m1", sender: a, recipient: b);

        Assert.Null(receipts.TryConsume("m1", from: c));
        Assert.Same(a, receipts.TryConsume("m1", from: b));
        Assert.Null(receipts.TryConsume("m1", from: b));
    }

    [Fact]
    public void ReceiptExpiresAfter60Seconds()
    {
        var (a, b, _) = Sessions();
        var time = new ManualTime();
        var receipts = new PendingReceipts(time);
        receipts.Add("m1", a, b);
        receipts.Add("m2", a, b);

        time.Now += TimeSpan.FromSeconds(59);
        Assert.Same(a, receipts.TryConsume("m1", b));
        time.Now += TimeSpan.FromSeconds(2);
        Assert.Null(receipts.TryConsume("m2", b));
    }

    [Fact]
    public void SenderKeepsAtMost100PendingReceipts()
    {
        var (a, b, _) = Sessions();
        var receipts = new PendingReceipts(TimeProvider.System);
        foreach (var i in Enumerable.Range(0, 101))
        {
            receipts.Add($"m{i}", a, b);
        }

        Assert.Null(receipts.TryConsume("m0", b));
        Assert.Same(a, receipts.TryConsume("m1", b));
        Assert.Same(a, receipts.TryConsume("m100", b));
    }

    [Fact]
    public void ConfirmedReceiptsDoNotCountTowardTheLimit()
    {
        var (a, b, c) = Sessions();
        var receipts = new PendingReceipts(TimeProvider.System);
        receipts.Add("waiting", a, b);
        foreach (var i in Enumerable.Range(0, 150))
        {
            receipts.Add($"m{i}", a, c);
            Assert.Same(a, receipts.TryConsume($"m{i}", c));
        }

        Assert.Same(a, receipts.TryConsume("waiting", b));
    }

    [Fact]
    public void ForgetDropsEntriesOfDisconnectedSession()
    {
        var (a, b, c) = Sessions();
        var receipts = new PendingReceipts(TimeProvider.System);
        receipts.Add("from-a", a, b);
        receipts.Add("to-a", c, a);
        receipts.Add("other", c, b);

        receipts.Forget(a);

        Assert.Null(receipts.TryConsume("from-a", b));
        Assert.Null(receipts.TryConsume("to-a", a));
        Assert.Same(c, receipts.TryConsume("other", b));
    }
}

public sealed class ReceiptTests : IAsyncLifetime
{
    private TestServer _server = null!;
    private readonly List<(ScriptedInput Input, Task<int> Run)> _clients = [];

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
    public async Task Ac005_1_SenderGetsReceiptReferringToTheMessage()
    {
        await using var proxy = new RecordingProxy(_server.Port);
        var (aInput, aOutput) = await StartAsync("A", proxy.Port);
        var (_, bOutput) = await StartAsync("B");

        aInput.Add("/msgr B přečti si to prosím");

        await bOutput.WaitForAsync("A (soukromě): přečti si to prosím");
        await aOutput.WaitForAsync("B si přečetl/a zprávu (přečti si to prosím)");
        var sent = proxy.Lines.Select(l => MessageValidator.Parse(l).Message!).ToArray();
        var message = Assert.Single(sent, m => m.Type == MessageType.Private);
        var receipt = Assert.Single(sent, m => m.Type == MessageType.Receipt);
        Assert.True(message.RequestReceipt);
        Assert.Equal((message.Id, "B", "A"), (receipt.RefId, receipt.Sender, receipt.Target));
    }

    [Fact]
    public async Task Ac005_2_PlainPrivateMessageSendsNoReceipt()
    {
        await using var proxy = new RecordingProxy(_server.Port);
        var (aInput, aOutput) = await StartAsync("A");
        var (bInput, bOutput) = await StartAsync("B", proxy.Port);

        aInput.Add("/msg B bez potvrzení");
        await bOutput.WaitForAsync("A (soukromě): bez potvrzení");
        bInput.Add("/list");
        await bOutput.WaitForAsync("Připojení uživatelé:");

        Assert.DoesNotContain(proxy.Lines, l => l.Contains("\"type\":\"receipt\""));
        Assert.DoesNotContain("přečetl", aOutput.ToString());
    }

    [Fact]
    public async Task Ac007_3_ForgedReceiptIsDroppedAndReceiptFloodDisconnectsOnlySender()
    {
        using var bob = await _server.LoginAsync("bob");
        using var alice = await _server.LoginAsync("alice");
        await bob.ReceiveUntilAsync(m => m.Content == "alice se připojil/a.");

        await alice.SendAsync(Message.Create(MessageType.Receipt) with { Target = "bob", RefId = Message.NewId() });
        await alice.SendAsync(Message.Create(MessageType.List));
        Assert.Equal(MessageType.List, (await alice.ReceiveAsync())!.Type);

        foreach (var _ in Enumerable.Range(0, 60))
        {
            await alice.SendAsync(Message.Create(MessageType.Receipt) with { Target = "bob", RefId = Message.NewId() });
        }

        await alice.AssertDisconnectedAsync();
        Assert.Equal("alice se odpojil/a.", (await bob.ReceiveAsync())!.Content);
        await bob.SendChatAsync("pořád tu");
        Assert.Equal("pořád tu", (await bob.ReceiveAsync())!.Content);
    }

    [Fact]
    public async Task ReceiptPassesOnlyFromRecipientOfAMessageThatAskedForIt()
    {
        using var bob = await _server.LoginAsync("bob");
        using var carol = await _server.LoginAsync("carol");
        using var alice = await _server.LoginAsync("alice");
        var plain = PrivateTo("bob", requestReceipt: false);
        var asked = PrivateTo("bob", requestReceipt: true);
        await alice.SendAsync(plain);
        await alice.SendAsync(asked);
        await bob.ReceiveUntilAsync(m => m.Id == asked.Id);

        await bob.SendAsync(ReceiptFor(plain.Id!, "alice"));
        await carol.SendAsync(ReceiptFor(asked.Id!, "alice"));
        await RoundTripAsync(carol);
        await bob.SendAsync(ReceiptFor(asked.Id!, "alice"));
        await bob.SendAsync(ReceiptFor(asked.Id!, "alice"));
        await RoundTripAsync(bob);

        var receipt = await alice.ReceiveAsync();
        Assert.Equal((MessageType.Receipt, "bob", "alice", asked.Id), (receipt!.Type, receipt.Sender, receipt.Target, receipt.RefId));
        await RoundTripAsync(alice);
    }

    [Fact]
    public async Task ReceiptReachesSenderWhoRenamedMeanwhile()
    {
        using var bob = await _server.LoginAsync("bob");
        using var alice = await _server.LoginAsync("alice");
        var asked = PrivateTo("bob", requestReceipt: true);
        await alice.SendAsync(asked);
        await bob.ReceiveUntilAsync(m => m.Id == asked.Id);
        await alice.SendAsync(Message.Create(MessageType.Nick) with { Content = "alice2" });
        await alice.ReceiveUntilAsync(m => m.Type == MessageType.NickChanged);

        await bob.SendAsync(ReceiptFor(asked.Id!, "alice"));

        var receipt = await alice.ReceiveAsync();
        Assert.Equal((MessageType.Receipt, "alice2", asked.Id), (receipt!.Type, receipt.Target, receipt.RefId));
    }

    private static Message PrivateTo(string target, bool requestReceipt) => Message.Create(MessageType.Private) with
    {
        Target = target,
        Nonce = Convert.ToBase64String(new byte[Limits.NonceSize]),
        Ciphertext = "AAAA",
        Tag = Convert.ToBase64String(new byte[Limits.TagSize]),
        RequestReceipt = requestReceipt,
    };

    private static async Task RoundTripAsync(TestClient client)
    {
        await client.SendAsync(Message.Create(MessageType.List));
        Assert.Equal(MessageType.List, (await client.ReceiveUntilAsync(m => m.Type != MessageType.System)).Type);
    }

    private static Message ReceiptFor(string id, string target) => Message.Create(MessageType.Receipt) with { Target = target, RefId = id };

    private async Task<(ScriptedInput Input, SafeWriter Output)> StartAsync(string name, int? port = null)
    {
        var input = new ScriptedInput();
        var output = new SafeWriter();
        var client = new ChatClient(new ClientOptions("127.0.0.1", port ?? _server.Port, TestTls.ServerPin, Limits.DefaultMaxFileBytes), new ConsoleView(output), input);
        _clients.Add((input, client.RunAsync()));
        input.Add(name);
        await output.WaitForAsync($"Přihlášen/a jako {name}.");
        return (input, output);
    }
}