using Common;
using Server;

namespace Tests;

public class HistoryTests
{
    private static Message Chat(string text) => Message.Create(MessageType.Chat) with { Sender = "A", Content = text };

    [Fact]
    public void KeepsLastMessagesInOrder()
    {
        var history = new History(3);
        foreach (var i in Enumerable.Range(1, 5))
        {
            history.Add(Chat($"m{i}"));
        }

        Assert.Equal(["m3", "m4", "m5"], history.ToArray().Select(m => m.Content));
    }

    [Fact]
    public void ZeroCapacityKeepsNothing()
    {
        var history = new History(0);
        history.Add(Chat("m"));

        Assert.Empty(history.ToArray());
    }

    [Fact]
    public void Ac006_2_PrivateMessageIsNotStoredInHistory()
    {
        var users = new UserRegistry();
        var rooms = new RoomManager();
        var relay = new PrivateRelay(users);
        var context = new ServerContext(users, rooms, new Router(new RoomRouter(rooms), relay, new FileRelay(users, Limits.DefaultMaxFileBytes)), SessionLimits.Default, Limits.DefaultMaxLineBytes, TimeProvider.System, RateLimitSettings.Default);
        var a = new Session(new MemoryStream(), context);
        var b = new Session(new MemoryStream(), context);
        users.TryAdd("A", a);
        users.TryAdd("B", b);
        rooms.EnterPublic(a);
        rooms.EnterPublic(b);

        relay.HandleAsync(a, Message.Create(MessageType.Private) with
        {
            Sender = "A",
            Target = "B",
            Nonce = Convert.ToBase64String(new byte[Limits.NonceSize]),
            Ciphertext = Convert.ToBase64String(new byte[4]),
            Tag = Convert.ToBase64String(new byte[Limits.TagSize]),
        });
        rooms.Broadcast(a, Chat("veřejně"));

        Assert.Equal(["veřejně"], rooms.Public.History.ToArray().Select(m => m.Content));
    }
}

public sealed class RoomTests : IAsyncLifetime
{
    private TestServer _server = null!;

    public Task InitializeAsync()
    {
        _server = new TestServer(SessionLimits.Default with { FloodLimit = 1000 });
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [Fact]
    public async Task Ac006_1_NewUserGetsLast50PublicMessagesInOrder()
    {
        using var a = await _server.LoginAsync("A");
        foreach (var i in Enumerable.Range(1, 60))
        {
            await a.SendChatAsync($"zpráva {i}");
        }

        await a.ReceiveUntilAsync(m => m.Content == "zpráva 60");

        using var c = await _server.LoginAsync("C");
        foreach (var i in Enumerable.Range(11, 50))
        {
            var replay = await c.ReceiveAsync();
            Assert.Equal((MessageType.Chat, "A", $"zpráva {i}", true), (replay!.Type, replay.Sender, replay.Content, replay.History));
        }

        await a.SendChatAsync("živě");
        var live = await c.ReceiveAsync();
        Assert.Equal(("živě", false), (live!.Content, live.History));
    }

    [Fact]
    public async Task Ac009_1_RoomMessageReachesOnlyMembers()
    {
        using var c = await _server.LoginAsync("C");
        using var a = await _server.LoginAsync("A");
        using var b = await _server.LoginAsync("B");

        await JoinAsync(a, "#x");
        await JoinAsync(b, "#x");
        Assert.Equal("B přišel/přišla.", (await a.ReceiveUntilAsync(m => m.Type == MessageType.System)).Content);

        await a.SendChatAsync("jen pro #x");
        var seenByB = await b.ReceiveAsync();
        Assert.Equal(("A", "jen pro #x", "#x"), (seenByB!.Sender, seenByB.Content, seenByB.Target));

        await c.ReceiveUntilAsync(m => m.Content == "B odešel/odešla.");
        await c.SendChatAsync("sonda");
        Assert.Equal("sonda", (await c.ReceiveAsync())!.Content);
    }

    [Fact]
    public async Task Ac009_2_RoomsListsRoomsWithCountsAndLeaveReturnsToPublic()
    {
        using var c = await _server.LoginAsync("C");
        using var a = await _server.LoginAsync("A");
        using var b = await _server.LoginAsync("B");
        await JoinAsync(a, "#x");
        await JoinAsync(b, "#y");
        await JoinAsync(c, "#y");

        await a.SendAsync(Message.Create(MessageType.Rooms));
        Assert.Equal(["#x (1)", "#y (2)"], (await a.ReceiveAsync())!.Items!);

        await a.SendAsync(Message.Create(MessageType.Leave));
        var context = await a.ReceiveAsync();
        Assert.Equal((MessageType.Context, null), (context!.Type, context.Target));
        await a.SendAsync(Message.Create(MessageType.Rooms));
        Assert.Equal(["#y (2)"], (await a.ReceiveAsync())!.Items!);

        await b.SendAsync(Message.Create(MessageType.Leave));
        await b.ReceiveUntilAsync(m => m.Type == MessageType.Context);
        await a.ReceiveUntilAsync(m => m.Content == "B přišel/přišla.");
        await a.SendChatAsync("zpět ve veřejném");
        var seenByB = await b.ReceiveAsync();
        Assert.Equal(("A", "zpět ve veřejném", null), (seenByB!.Sender, seenByB.Content, seenByB.Target));
    }

    [Fact]
    public async Task Ac009_3_MessageToRoomYouAreNotInGivesError()
    {
        using var a = await _server.LoginAsync("A");
        using var b = await _server.LoginAsync("B");
        await JoinAsync(b, "#y");

        await a.SendAsync(Message.Create(MessageType.Chat) with { Content = "ahoj", Target = "#y" });
        var fromPublic = await a.ReceiveUntilAsync(m => m.Type != MessageType.System);
        Assert.Equal((MessageType.Error, "Nejsi v místnosti #y."), (fromPublic.Type, fromPublic.Content));

        await JoinAsync(a, "#x");
        await a.SendAsync(Message.Create(MessageType.Chat) with { Content = "ahoj", Target = "#y" });
        var error = await a.ReceiveAsync();
        Assert.Equal((MessageType.Error, "Nejsi v místnosti #y."), (error!.Type, error.Content));

        await b.SendAsync(Message.Create(MessageType.Chat) with { Content = "sonda", Target = "#y" });
        Assert.Equal("sonda", (await b.ReceiveAsync())!.Content);
    }

    [Fact]
    public async Task JoiningRoomReplaysItsHistoryAndEmptyRoomDisappears()
    {
        using var a = await _server.LoginAsync("A");
        using var b = await _server.LoginAsync("B");
        await JoinAsync(a, "#x");
        await a.SendChatAsync("první");
        await a.SendChatAsync("druhá");
        await a.ReceiveUntilAsync(m => m.Content == "druhá");

        await b.SendAsync(Message.Create(MessageType.Join) with { Target = "#x" });
        await b.ReceiveUntilAsync(m => m.Type == MessageType.Context);
        Assert.Equal(["první", "druhá"], new[] { (await b.ReceiveAsync())!, (await b.ReceiveAsync())! }.Where(m => m.History).Select(m => m.Content));

        await b.SendAsync(Message.Create(MessageType.Leave));
        await b.ReceiveUntilAsync(m => m.Type == MessageType.Context);
        await a.SendAsync(Message.Create(MessageType.Leave));
        await b.ReceiveUntilAsync(m => m.Content == "A přišel/přišla.");
        await b.SendAsync(Message.Create(MessageType.Rooms));
        Assert.Empty((await b.ReceiveAsync())!.Items!);

        await b.SendAsync(Message.Create(MessageType.Join) with { Target = "#x" });
        await b.ReceiveUntilAsync(m => m.Type == MessageType.Context);
        await b.SendChatAsync("nová");
        Assert.Equal(("nová", false), Pair(await b.ReceiveAsync()));
    }

    [Fact]
    public async Task JoiningCurrentRoomOrLeavingPublicChatIsRefused()
    {
        using var a = await _server.LoginAsync("A");

        await a.SendAsync(Message.Create(MessageType.Leave));
        Assert.Equal(MessageType.Error, (await a.ReceiveAsync())!.Type);

        await JoinAsync(a, "#x");
        await a.SendAsync(Message.Create(MessageType.Join) with { Target = "#x" });
        var again = await a.ReceiveAsync();
        Assert.Equal((MessageType.System, "Už jsi v místnosti #x."), (again!.Type, again.Content));
    }

    [Fact]
    public async Task ChatKeepsOnlyChatFieldsLiveAndInHistory()
    {
        using var a = await _server.LoginAsync("A");
        await a.SendAsync(Message.Create(MessageType.Chat) with
        {
            Content = "ahoj",
            Data = Convert.ToBase64String(new byte[10_000]),
            Items = ["x"],
            PublicKey = "AAAA",
            History = true,
        });
        var live = await a.ReceiveAsync();
        Assert.Equal(("A", "ahoj", false, null, null, null), (live!.Sender, live.Content, live.History, live.Data, live.Items, live.PublicKey));

        using var b = await _server.LoginAsync("B");
        var replay = await b.ReceiveAsync();
        Assert.Equal(("A", "ahoj", true, null, null, null), (replay!.Sender, replay.Content, replay.History, replay.Data, replay.Items, replay.PublicKey));
    }

    private static (string?, bool) Pair(Message? message) => (message!.Content, message.History);

    private static async Task JoinAsync(TestClient client, string room)
    {
        await client.SendAsync(Message.Create(MessageType.Join) with { Target = room });
        var context = await client.ReceiveUntilAsync(m => m.Type == MessageType.Context);
        Assert.Equal(room, context.Target);
    }
}