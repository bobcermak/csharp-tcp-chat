using Common;
using Server;

namespace Tests;

public class RateLimiterTests
{
    private sealed class ManualTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly ManualTime _time = new();
    private readonly RateLimiter _limiter;

    public RateLimiterTests() => _limiter = new RateLimiter(RateLimitSettings.Default, _time);

    private (int Passed, List<Message> Replies) Send(int count, TimeSpan? gap = null)
    {
        var passed = 0;
        var replies = new List<Message>();
        for (var i = 0; i < count; i++)
        {
            if (_limiter.TryPass(out var reply))
            {
                passed++;
            }

            if (reply is not null)
            {
                replies.Add(reply);
            }

            _time.Now += gap ?? TimeSpan.FromMilliseconds(100);
        }

        return (passed, replies);
    }

    [Fact]
    public void Ac007_1_SixthMessageWithinOneSecondIsDroppedWithWarning()
    {
        var (passed, replies) = Send(6);

        Assert.Equal(5, passed);
        var warning = Assert.Single(replies);
        Assert.Equal(MessageType.System, warning.Type);
        Assert.Contains("víc než 5 zpráv za sekundu", warning.Content);
    }

    [Fact]
    public void Ac007_2_SecondExceedWithin30SecondsMutesFor10SecondsThenMessagesPass()
    {
        Send(6);
        _time.Now += TimeSpan.FromSeconds(20);

        var (passed, replies) = Send(6);
        Assert.Equal(5, passed);
        var mute = Assert.Single(replies);
        Assert.Equal((MessageType.System, "Ztlumen/a na 10 s."), (mute.Type, mute.Content));

        _time.Now += TimeSpan.FromSeconds(4);
        Assert.False(_limiter.TryPass(out var muted));
        Assert.Equal((MessageType.Error, "Ztlumen/a ještě 6 s."), (muted!.Type, muted.Content));

        _time.Now += TimeSpan.FromSeconds(6);
        var (after, afterReplies) = Send(5);
        Assert.Equal(5, after);
        Assert.Empty(afterReplies);
    }

    [Fact]
    public void ExceedAfterMoreThan30SecondsOnlyWarnsAgain()
    {
        Send(6);
        _time.Now += TimeSpan.FromSeconds(31);

        var (_, replies) = Send(6);

        Assert.Equal(MessageType.System, Assert.Single(replies).Type);
        Assert.DoesNotContain("Ztlumen", replies[0].Content);
        _time.Now += TimeSpan.FromSeconds(1);
        Assert.True(_limiter.TryPass(out _));
    }

    [Fact]
    public void PastedBurstOnlyWarnsAndDropsTheRestSilently()
    {
        var (passed, replies) = Send(20, TimeSpan.FromMilliseconds(40));

        Assert.Equal(5, passed);
        var warning = Assert.Single(replies);
        Assert.DoesNotContain("Ztlumen", warning.Content);
        _time.Now += TimeSpan.FromSeconds(1);
        Assert.True(_limiter.TryPass(out _));
    }

    [Fact]
    public void AfterMuteEndsFirstExceedOnlyWarns()
    {
        Send(6);
        _time.Now += TimeSpan.FromSeconds(1);
        Send(6);
        _time.Now += TimeSpan.FromSeconds(11);

        var (_, replies) = Send(6);

        Assert.Equal(MessageType.System, Assert.Single(replies).Type);
        Assert.DoesNotContain("Ztlumen", replies[0].Content);
    }

    [Fact]
    public void WhileMutedAnswersAtMostOncePerSecond()
    {
        Send(6);
        _time.Now += TimeSpan.FromSeconds(1);
        Send(6);

        var (passed, replies) = Send(20, TimeSpan.FromMilliseconds(100));

        Assert.Equal(0, passed);
        Assert.Equal(2, replies.Count);
        Assert.All(replies, r => Assert.Equal(MessageType.Error, r.Type));
    }

    [Fact]
    public void DroppedMessagesDoNotFillTheWindow()
    {
        Send(5, TimeSpan.Zero);
        Assert.False(_limiter.TryPass(out _));
        _time.Now += TimeSpan.FromSeconds(1);

        Assert.Equal(5, Send(5, TimeSpan.Zero).Passed);
    }
}

public sealed class RateLimitIntegrationTests : IAsyncLifetime
{
    private TestServer _server = null!;

    public Task InitializeAsync()
    {
        _server = new TestServer(rate: RateLimitSettings.Default);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [Fact]
    public async Task Ac007_1_OnlyFiveOfSixChatsReachOthersAndSenderIsWarned()
    {
        using var b = await _server.LoginAsync("B");
        using var a = await _server.LoginAsync("A");
        await b.ReceiveUntilAsync(m => m.Content == "A se připojil/a.");

        foreach (var i in Enumerable.Range(1, 6))
        {
            await a.SendChatAsync($"m{i}");
        }

        var toA = new List<Message>();
        for (var i = 0; i < 6; i++)
        {
            toA.Add((await a.ReceiveAsync())!);
        }

        Assert.Equal(["m1", "m2", "m3", "m4", "m5"], toA.Where(m => m.Type == MessageType.Chat).Select(m => m.Content));
        Assert.Single(toA, m => m.Type == MessageType.System && m.Content!.Contains("víc než 5 zpráv za sekundu"));
        foreach (var i in Enumerable.Range(1, 5))
        {
            Assert.Equal($"m{i}", (await b.ReceiveAsync())!.Content);
        }

        await b.SendAsync(Message.Create(MessageType.List));
        Assert.Equal(MessageType.List, (await b.ReceiveAsync())!.Type);
    }

    [Fact]
    public async Task KeyRequestsAndReceiptsAreNotCounted()
    {
        using var b = await _server.LoginAsync("B");
        using var a = await _server.LoginAsync("A");

        foreach (var _ in Enumerable.Range(0, 10))
        {
            await a.SendAsync(Message.Create(MessageType.KeyRequest) with { Target = "B" });
            await a.SendAsync(Message.Create(MessageType.Receipt) with { Target = "B", RefId = Message.NewId() });
        }

        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(MessageType.Key, (await a.ReceiveAsync())!.Type);
        }

        await a.SendChatAsync("pořád můžu psát");
        Assert.Equal("pořád můžu psát", (await a.ReceiveAsync())!.Content);
    }

    [Fact]
    public async Task InvalidMessagesAreNotCounted()
    {
        using var a = await _server.LoginAsync("A");

        foreach (var _ in Enumerable.Range(0, 10))
        {
            await a.SendAsync("{\"type\":\"chat\"}");
        }

        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(MessageType.Error, (await a.ReceiveAsync())!.Type);
        }

        await a.SendChatAsync("platná");
        Assert.Equal("platná", (await a.ReceiveAsync())!.Content);
    }
}