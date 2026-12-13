using Client;
using Common;
using Server;

namespace Tests;

public class UserRegistryRenameTests
{
    private static Session NewSession(ServerContext context) => new(new MemoryStream(), context);

    private static ServerContext NewContext()
    {
        var users = new UserRegistry();
        var rooms = new RoomManager();
        var router = new Router(new RoomRouter(rooms), new PrivateRelay(users), new FileRelay(users, Limits.DefaultMaxFileBytes));
        return new ServerContext(users, rooms, router, SessionLimits.Default, Limits.DefaultMaxLineBytes, TimeProvider.System, RateLimitSettings.Default);
    }

    [Fact]
    public void Ac004_3_ConcurrentRenameToSameNameLetsExactlyOneWin()
    {
        for (var round = 0; round < 200; round++)
        {
            var context = NewContext();
            var first = NewSession(context);
            var second = NewSession(context);
            context.Users.TryAdd("first", first);
            context.Users.TryAdd("second", second);
            using var start = new Barrier(2);

            var results = new RenameResult[2];
            Parallel.Invoke(
                () => { start.SignalAndWait(); results[0] = context.Users.TryRename(first, "X"); },
                () => { start.SignalAndWait(); results[1] = context.Users.TryRename(second, "x"); });

            Assert.Single(results, r => r == RenameResult.Renamed);
            Assert.Single(results, r => r == RenameResult.Taken);
            Assert.Equal(2, context.Users.Names().Length);
            Assert.Contains(context.Users.Names(), n => n.Equals("x", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void RenameFreesOldName()
    {
        var context = NewContext();
        var session = NewSession(context);
        context.Users.TryAdd("old", session);

        Assert.Equal(RenameResult.Renamed, context.Users.TryRename(session, "new"));

        Assert.Equal("new", session.Name);
        Assert.Equal(["new"], context.Users.Names());
        Assert.True(context.Users.TryAdd("OLD", NewSession(context)));
    }

    [Fact]
    public void CaseOnlyChangeOfOwnNameIsAllowedButSameNameIsNot()
    {
        var context = NewContext();
        var session = NewSession(context);
        context.Users.TryAdd("alice", session);

        Assert.Equal(RenameResult.Renamed, context.Users.TryRename(session, "Alice"));
        Assert.Equal(["Alice"], context.Users.Names());
        Assert.Equal(RenameResult.Unchanged, context.Users.TryRename(session, "Alice"));
    }

    [Fact]
    public void RenameOfUnregisteredSessionDoesNothing()
    {
        var context = NewContext();
        var never = NewSession(context);
        var removed = NewSession(context);
        context.Users.TryAdd("removed", removed);
        context.Users.Remove(removed);

        Assert.Equal(RenameResult.NotRegistered, context.Users.TryRename(never, "x"));
        Assert.Equal(RenameResult.NotRegistered, context.Users.TryRename(removed, "x"));
        Assert.Empty(context.Users.Names());
    }
}

public sealed class NickTests : IAsyncLifetime
{
    private TestServer _server = null!;

    public Task InitializeAsync()
    {
        _server = new TestServer();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [Fact]
    public async Task Ac004_1_EveryoneSeesRenameAndListShowsNewName()
    {
        using var b = await _server.LoginAsync("B");
        using var a = await _server.LoginAsync("A");
        await b.ReceiveUntilAsync(m => m.Content == "A se připojil/a.");

        await a.SendAsync(Message.Create(MessageType.Nick) with { Content = "Alice" });

        var seenByB = await b.ReceiveAsync();
        Assert.Equal((MessageType.NickChanged, "A", "Alice"), (seenByB!.Type, seenByB.Content, seenByB.Target));
        var seenByA = await a.ReceiveAsync();
        Assert.Equal((MessageType.NickChanged, "A", "Alice"), (seenByA!.Type, seenByA.Content, seenByA.Target));

        await b.SendAsync(Message.Create(MessageType.List));
        Assert.Equal(["Alice", "B"], (await b.ReceiveAsync())!.Items!);

        await a.SendChatAsync("pod novým jménem");
        Assert.Equal("Alice", (await b.ReceiveAsync())!.Sender);
    }

    [Theory]
    [InlineData("B")]
    [InlineData("b")]
    [InlineData("")]
    [InlineData("A")]
    public async Task Ac004_2_TakenEmptyOrSameNameGivesErrorOnlyToRequester(string name)
    {
        using var b = await _server.LoginAsync("B");
        using var a = await _server.LoginAsync("A");
        await b.ReceiveUntilAsync(m => m.Content == "A se připojil/a.");

        await a.SendAsync(Message.Create(MessageType.Nick) with { Content = name });

        Assert.Equal(MessageType.Error, (await a.ReceiveAsync())!.Type);
        await a.SendAsync(Message.Create(MessageType.List));
        Assert.Equal(["A", "B"], (await a.ReceiveAsync())!.Items!);
        await a.SendChatAsync("sonda");
        Assert.Equal("sonda", (await b.ReceiveAsync())!.Content);
    }

    [Fact]
    public async Task OldNameIsFreeAfterRename()
    {
        using var a = await _server.LoginAsync("A");
        await a.SendAsync(Message.Create(MessageType.Nick) with { Content = "Alice" });
        await a.ReceiveUntilAsync(m => m.Type == MessageType.NickChanged);

        using var newA = await _server.LoginAsync("a");
        await newA.SendAsync(Message.Create(MessageType.List));
        Assert.Equal(["a", "Alice"], (await newA.ReceiveAsync())!.Items!);
    }

    [Fact]
    public async Task Ac004_1_PrivateMessagesReachRenamedUser()
    {
        var a = await StartClientAsync("A");
        var c = await StartClientAsync("C");

        a.Input.Add("/nick Alice");
        await c.Output.WaitForAsync("A je nyní Alice.");
        c.Input.Add("/msg Alice ahoj po přejmenování");

        await a.Output.WaitForAsync("C (soukromě): ahoj po přejmenování");
        a.Input.Add("/quit");
        c.Input.Add("/quit");
        await Task.WhenAll(a.Run, c.Run).WaitAsync(TimeSpan.FromSeconds(5));
    }

    private async Task<(ScriptedInput Input, SafeWriter Output, Task<int> Run)> StartClientAsync(string name)
    {
        var input = new ScriptedInput();
        var output = new SafeWriter();
        var client = new ChatClient(new ClientOptions("127.0.0.1", _server.Port, TestTls.ServerPin, Limits.DefaultMaxFileBytes), new ConsoleView(output), input);
        var run = client.RunAsync();
        input.Add(name);
        await output.WaitForAsync($"Přihlášen/a jako {name}.");
        return (input, output, run);
    }
}