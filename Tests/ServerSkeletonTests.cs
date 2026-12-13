using Common;
using Server;

namespace Tests;

public class ServerOptionsTests
{
    [Fact]
    public void UsesDefaultsWithoutArguments()
    {
        var options = ServerOptions.Parse([]);

        Assert.Equal(6464, options.Port);
        Assert.Equal(Limits.DefaultMaxLineBytes, options.MaxLineBytes);
        Assert.Equal(50, options.HistorySize);
        Assert.Equal(RateLimitSettings.Default, options.Rate);
        Assert.Equal(Limits.DefaultMaxFileBytes, options.MaxFileBytes);
    }

    [Fact]
    public void ReadsMaxFile()
    {
        Assert.Equal(5000, ServerOptions.Parse(["--max-file", "5000"]).MaxFileBytes);
        Assert.Equal(Limits.MaxMaxFileBytes, ServerOptions.Parse(["--max-file", "2097152"]).MaxFileBytes);
    }

    [Fact]
    public void ReadsRateLimitSettings()
    {
        var options = ServerOptions.Parse(["--rate", "3", "--warn-window", "60", "--mute", "5"]);

        Assert.Equal(new RateLimitSettings(3, TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(5)), options.Rate);
    }

    [Fact]
    public void ReadsHistorySize()
    {
        Assert.Equal(0, ServerOptions.Parse(["--history", "0"]).HistorySize);
        Assert.Equal(200, ServerOptions.Parse(["6464", "--history", "200"]).HistorySize);
    }

    [Fact]
    public void ReadsPortAndMaxLine()
    {
        var options = ServerOptions.Parse(["7000", "--max-line", "200000"]);

        Assert.Equal(7000, options.Port);
        Assert.Equal(200000, options.MaxLineBytes);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("70000")]
    [InlineData("--max-line", "1000")]
    [InlineData("--max-line", "2147483647")]
    [InlineData("--max-line")]
    [InlineData("--unknown")]
    [InlineData("--history")]
    [InlineData("--history", "-1")]
    [InlineData("--history", "201")]
    [InlineData("--history", "abc")]
    [InlineData("--rate")]
    [InlineData("--rate", "0")]
    [InlineData("--rate", "41")]
    [InlineData("--warn-window", "0")]
    [InlineData("--mute", "3601")]
    [InlineData("--mute", "x")]
    [InlineData("6464", "6465")]
    [InlineData("--max-file")]
    [InlineData("--max-file", "0")]
    [InlineData("--max-file", "x")]
    [InlineData("--max-file", "2097153")]
    public void RejectsInvalidArguments(params string[] args)
    {
        Assert.Throws<ArgumentException>(() => ServerOptions.Parse(args));
    }
}

public sealed class ServerSkeletonTests : IAsyncLifetime
{
    private TestServer _server = null!;

    public Task InitializeAsync()
    {
        _server = new TestServer();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [Fact]
    public async Task InvalidJsonBeforeLoginGetsErrorAndDisconnect()
    {
        using var client = await _server.ConnectAsync();

        await client.SendAsync("this is not json");

        var reply = await client.ReceiveAsync();
        Assert.Equal(MessageType.Error, reply!.Type);
        Assert.Null(await client.ReceiveAsync());
    }

    [Fact]
    public async Task OtherMessageBeforeHelloGetsErrorWithRefId()
    {
        using var client = await _server.ConnectAsync();
        var chat = Message.Create(MessageType.Chat) with { Content = "hi" };

        await client.SendAsync(chat.ToJson());

        var reply = await client.ReceiveAsync();
        Assert.Equal(MessageType.Error, reply!.Type);
        Assert.Equal(chat.Id, reply.RefId);
        Assert.Null(await client.ReceiveAsync());
    }

    [Fact]
    public async Task TooLongLineDisconnectsOnlyThatClient()
    {
        using var bystander = await _server.ConnectAsync();
        using var flooder = await _server.ConnectAsync();

        await flooder.SendAsync(new string('x', Limits.MinMaxLineBytes + 1));

        var reply = await flooder.ReceiveAsync();
        Assert.Equal(MessageType.Error, reply!.Type);
        Assert.Null(await flooder.ReceiveAsync());

        await bystander.SendAsync("{}");
        Assert.Equal(MessageType.Error, (await bystander.ReceiveAsync())!.Type);
    }

    [Fact]
    public async Task ServerKeepsAcceptingAfterBrokenClients()
    {
        for (var i = 0; i < 3; i++)
        {
            using var broken = await _server.ConnectAsync();
            await broken.SendAsync("{\"type\":\"teleport\"");
        }

        using var client = await _server.ConnectAsync();
        await client.SendAsync("[]");

        Assert.Equal(MessageType.Error, (await client.ReceiveAsync())!.Type);
    }
}