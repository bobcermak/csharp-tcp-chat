using Common;
using Server;

namespace Tests;

public sealed class LoginAndPublicChatTests : IAsyncLifetime
{
    private TestServer _server = null!;

    public Task InitializeAsync()
    {
        _server = new TestServer();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [Fact]
    public async Task Ac001_1_ChatReachesOthersAndDisconnectIsAnnounced()
    {
        using var b = await _server.LoginAsync("B");
        var a = await _server.LoginAsync("A");
        await b.ReceiveUntilAsync(m => m.Type == MessageType.System && m.Content!.Contains("A se připojil/a"));

        await a.SendChatAsync("ahoj všichni");

        var chat = await b.ReceiveAsync();
        Assert.Equal(MessageType.Chat, chat!.Type);
        Assert.Equal("A", chat.Sender);
        Assert.Equal("ahoj všichni", chat.Content);
        Assert.Equal(MessageType.Chat, (await a.ReceiveAsync())!.Type);

        a.Dispose();

        var left = await b.ReceiveAsync();
        Assert.Equal(MessageType.System, left!.Type);
        Assert.Equal("A se odpojil/a.", left.Content);
    }

    [Fact]
    public async Task WelcomeCarriesCanonicalNameAndContextIsPublic()
    {
        using var client = await _server.ConnectAsync();

        await client.SendAsync(Message.Create(MessageType.Hello) with { Content = "Karel", PublicKey = TestServer.NewPublicKey() });

        var welcome = await client.ReceiveAsync();
        Assert.Equal(MessageType.Welcome, welcome!.Type);
        Assert.Equal("Karel", welcome.Content);
        var context = await client.ReceiveAsync();
        Assert.Equal(MessageType.Context, context!.Type);
        Assert.Null(context.Target);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a")]
    [InlineData("A")]
    public async Task Ac001_2_EmptyOrTakenNameGetsErrorAndDisconnectOthersSeeNothing(string name)
    {
        using var a = await _server.LoginAsync("a");
        using var intruder = await _server.ConnectAsync();

        await intruder.SendAsync(Message.Create(MessageType.Hello) with { Content = name, PublicKey = TestServer.NewPublicKey() });

        Assert.Equal(MessageType.Error, (await intruder.ReceiveAsync())!.Type);
        await intruder.AssertDisconnectedAsync();

        using var probe = await _server.LoginAsync("probe");
        var next = await a.ReceiveAsync();
        Assert.Equal("probe se připojil/a.", next!.Content);
    }

    [Fact]
    public async Task RejectedLoginIsNotFollowedBySecondHelloInSameWrite()
    {
        using var a = await _server.LoginAsync("a");
        using var intruder = await _server.ConnectAsync();
        var taken = Message.Create(MessageType.Hello) with { Content = "a", PublicKey = TestServer.NewPublicKey() };
        var free = Message.Create(MessageType.Hello) with { Content = "sneaky", PublicKey = TestServer.NewPublicKey() };

        await intruder.SendAsync(taken.ToJson() + "\n" + free.ToJson());

        Assert.Equal(MessageType.Error, (await intruder.ReceiveAsync())!.Type);
        await intruder.AssertDisconnectedAsync();
        using var probe = await _server.LoginAsync("probe");
        Assert.Equal("probe se připojil/a.", (await a.ReceiveAsync())!.Content);
    }

    [Fact]
    public async Task PublicKeyWithExplicitCurveParametersIsRejected()
    {
        using var key = System.Security.Cryptography.ECDiffieHellman.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
        var parameters = key.ExportExplicitParameters(includePrivateParameters: false);
        using var explicitKey = System.Security.Cryptography.ECDiffieHellman.Create(parameters);
        using var client = await _server.ConnectAsync();

        await client.SendAsync(Message.Create(MessageType.Hello) with
        {
            Content = "explicit",
            PublicKey = Convert.ToBase64String(explicitKey.PublicKey.ExportSubjectPublicKeyInfo()),
        });

        Assert.Equal(MessageType.Error, (await client.ReceiveAsync())!.Type);
        await client.AssertDisconnectedAsync();
    }

    [Fact]
    public async Task NameIsFreeAgainAfterDisconnect()
    {
        var first = await _server.LoginAsync("again");
        first.Dispose();

        await Task.Delay(300);
        using var second = await _server.LoginAsync("AGAIN");
    }

    [Theory]
    [InlineData("AAAA")]
    [InlineData("MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEAAAA")]
    public async Task InvalidPublicKeyGetsErrorAndDisconnect(string key)
    {
        using var client = await _server.ConnectAsync();

        await client.SendAsync(Message.Create(MessageType.Hello) with { Content = "keyless", PublicKey = key });

        Assert.Equal(MessageType.Error, (await client.ReceiveAsync())!.Type);
        await client.AssertDisconnectedAsync();
    }

    [Fact]
    public async Task PublicKeyOnOtherCurveIsRejected()
    {
        using var key = System.Security.Cryptography.ECDiffieHellman.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP384);
        using var client = await _server.ConnectAsync();

        await client.SendAsync(Message.Create(MessageType.Hello) with
        {
            Content = "p384",
            PublicKey = Convert.ToBase64String(key.PublicKey.ExportSubjectPublicKeyInfo()),
        });

        Assert.Equal(MessageType.Error, (await client.ReceiveAsync())!.Type);
        await client.AssertDisconnectedAsync();
    }

    [Fact]
    public async Task Ac003_1_ListReturnsAllConnectedUsers()
    {
        using var c = await _server.LoginAsync("C");
        using var b = await _server.LoginAsync("b");
        using var a = await _server.LoginAsync("A");

        await a.SendAsync(Message.Create(MessageType.List));

        var list = await a.ReceiveAsync();
        Assert.Equal(MessageType.List, list!.Type);
        Assert.Equal(["A", "b", "C"], list.Items!);
    }

    [Fact]
    public async Task SenderFromClientIsOverwritten()
    {
        using var b = await _server.LoginAsync("B");
        using var a = await _server.LoginAsync("A");
        await b.ReceiveUntilAsync(m => m.Content == "A se připojil/a.");

        await a.SendAsync(Message.Create(MessageType.Chat) with { Content = "x", Sender = "B" });

        Assert.Equal("A", (await b.ReceiveAsync())!.Sender);
    }

    [Fact]
    public async Task Nfr001_BadInputNeverBreaksOtherClients()
    {
        using var b = await _server.LoginAsync("B");
        using var a = await _server.LoginAsync("A");
        await b.ReceiveUntilAsync(m => m.Content == "A se připojil/a.");

        await a.SendAsync("{not json");
        Assert.Equal(MessageType.Error, (await a.ReceiveAsync())!.Type);

        var unknown = Guid.NewGuid().ToString();
        await a.SendAsync($"{{\"type\":\"teleport\",\"id\":\"{unknown}\"}}");
        var unknownError = await a.ReceiveAsync();
        Assert.Equal(MessageType.Error, unknownError!.Type);
        Assert.Equal(unknown, unknownError.RefId);

        await a.SendChatAsync("still here");
        Assert.Equal("still here", (await b.ReceiveAsync())!.Content);

        await a.SendAsync(new string('x', Limits.MinMaxLineBytes + 1));
        await a.ReceiveUntilAsync(m => m.Type == MessageType.Error);
        await a.AssertDisconnectedAsync();
        Assert.Equal("A se odpojil/a.", (await b.ReceiveAsync())!.Content);

        using var c = await _server.LoginAsync("C");
        await c.SendChatAsync("hi");
        Assert.Equal("C se připojil/a.", (await b.ReceiveAsync())!.Content);
        Assert.Equal("hi", (await b.ReceiveAsync())!.Content);
    }

    [Fact]
    public async Task HelloAfterLoginIsRejectedButSessionStays()
    {
        using var a = await _server.LoginAsync("A");

        await a.SendAsync(Message.Create(MessageType.Hello) with { Content = "A2", PublicKey = TestServer.NewPublicKey() });
        Assert.Equal(MessageType.Error, (await a.ReceiveAsync())!.Type);

        await a.SendAsync(Message.Create(MessageType.List));
        Assert.Equal(["A"], (await a.ReceiveAsync())!.Items!);
    }
}

public sealed class SessionLimitTests
{
    [Fact]
    public async Task Ac001_3_SlowClientIsDisconnectedOthersContinue()
    {
        await using var server = new TestServer(SessionLimits.Default with { QueueCapacity = 20, SendBufferSize = 4096, FloodLimit = 10_000 });
        using var slow = await server.LoginAsync("slow", receiveBufferSize: 1024);
        using var b = await server.LoginAsync("B");
        using var a = await server.LoginAsync("A");
        await b.ReceiveUntilAsync(m => m.Content == "A se připojil/a.");

        var text = new string('x', 1500);
        var announced = false;
        for (var i = 0; i < 2000 && !announced; i++)
        {
            await a.SendChatAsync(text);
            var received = await b.ReceiveAsync();
            announced = received is { Type: MessageType.System, Content: "slow se odpojil/a." };
        }

        Assert.True(announced, "slow client was not disconnected");
        await a.SendChatAsync("after");
        await b.ReceiveUntilAsync(m => m.Content == "after");
    }

    [Fact]
    public async Task FloodOverLimitDisconnectsOnlySender()
    {
        await using var server = new TestServer(SessionLimits.Default with { FloodLimit = 50 });
        using var b = await server.LoginAsync("B");
        using var a = await server.LoginAsync("A");
        await b.ReceiveUntilAsync(m => m.Content == "A se připojil/a.");

        for (var i = 0; i < 60; i++)
        {
            await a.SendAsync("garbage");
        }

        await a.ReceiveUntilAsync(m => m.Type == MessageType.Error && m.Content!.Contains("Příliš mnoho"));
        await a.AssertDisconnectedAsync();
        await b.ReceiveUntilAsync(m => m.Content == "A se odpojil/a.");

        using var c = await server.LoginAsync("C");
        await c.SendChatAsync("ok");
        await b.ReceiveUntilAsync(m => m.Content == "ok");
    }

    [Fact]
    public async Task MissingHelloTimesOut()
    {
        await using var server = new TestServer(SessionLimits.Default with { HelloTimeout = TimeSpan.FromMilliseconds(200) });
        using var client = await server.ConnectAsync();

        var reply = await client.ReceiveAsync();

        Assert.Equal(MessageType.Error, reply!.Type);
        await client.AssertDisconnectedAsync();
    }
}