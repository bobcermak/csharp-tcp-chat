using System.Security.Cryptography;
using Client;
using Client.Files;
using Common;
using Server;

namespace Tests;

internal sealed class ManualClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;

    public override DateTimeOffset GetUtcNow() => Now;
}

internal sealed class SentMessages
{
    private readonly Lock _lock = new();
    private readonly List<Message> _messages = [];

    public Func<Message, Task>? OnSend { get; set; }

    public Message[] All
    {
        get
        {
            lock (_lock)
            {
                return [.. _messages];
            }
        }
    }

    public async Task SendAsync(Message message)
    {
        lock (_lock)
        {
            _messages.Add(message);
        }

        if (OnSend is { } hook)
        {
            await hook(message);
        }
    }
}

internal static class FileMessages
{
    public static Message Start(byte[] content, string name = "a.bin", string sender = "alice", string? sha = null, string? fileId = null) =>
        Message.Create(MessageType.FileStart) with
        {
            Sender = sender,
            Target = "bob",
            FileId = fileId ?? Message.NewId(),
            FileName = name,
            FileSize = content.Length,
            Sha256 = sha ?? Convert.ToHexStringLower(SHA256.HashData(content)),
            ChunkCount = (content.Length + Limits.ChunkSize - 1) / Limits.ChunkSize,
        };

    public static Message StartOfSize(long size, string sender = "alice") =>
        Message.Create(MessageType.FileStart) with
        {
            Sender = sender,
            Target = "bob",
            FileId = Message.NewId(),
            FileName = "big.bin",
            FileSize = size,
            Sha256 = new string('0', 64),
            ChunkCount = (int)((size + Limits.ChunkSize - 1) / Limits.ChunkSize),
        };

    public static Message Chunk(Message start, byte[] content, int index, string sender = "alice")
    {
        var offset = index * Limits.ChunkSize;
        var length = Math.Min(Limits.ChunkSize, content.Length - offset);
        return Message.Create(MessageType.FileChunk) with
        {
            Sender = sender,
            FileId = start.FileId,
            ChunkIndex = index,
            Data = Convert.ToBase64String(content, offset, length),
        };
    }

    public static Message End(Message start, string sender = "alice") =>
        Message.Create(MessageType.FileEnd) with { Sender = sender, FileId = start.FileId };
}

public class SafeFileNameTests
{
    [Theory]
    [InlineData(@"..\..\x.exe", "x.exe")]
    [InlineData("../../x.exe", "x.exe")]
    [InlineData("/etc/passwd", "passwd")]
    [InlineData(@"C:\Windows\a.txt", "a.txt")]
    [InlineData("CON", "_CON")]
    [InlineData("nul.txt", "_nul.txt")]
    [InlineData("com1", "_com1")]
    [InlineData("LPT9.log", "_LPT9.log")]
    [InlineData("COM¹.txt", "_COM¹.txt")]
    [InlineData("conout$", "_conout$")]
    [InlineData("console.txt", "console.txt")]
    [InlineData("a<b>c:d\"e|f?g*h.txt", "abcdefgh.txt")]
    [InlineData("x\u0001y\u202Ez\u200B.txt", "xyz.txt")]
    [InlineData("name. . ", "name")]
    [InlineData("..", "file")]
    [InlineData("", "file")]
    [InlineData("   ", "file")]
    [InlineData("dir/", "file")]
    [InlineData("zpráva 🐎.txt", "zpráva 🐎.txt")]
    public void CleansName(string input, string expected)
    {
        Assert.Equal(expected, SafeFileName.Clean(input));
    }

    [Fact]
    public void LongNameIsShortenedAndKeepsExtension()
    {
        var clean = SafeFileName.Clean(new string('a', 255) + ".txt");

        Assert.True(clean.Length <= SafeFileName.MaxLength);
        Assert.EndsWith(".txt", clean);
    }
}

public sealed class FileReceiverTests : IDisposable
{
    private readonly TempDirectory _directory = new();
    private readonly SentMessages _sent = new();
    private readonly SafeWriter _output = new();
    private readonly ManualClock _clock = new();

    private string Downloads => Path.Combine(_directory.Path, "downloads");

    public void Dispose() => _directory.Dispose();

    private FileReceiver NewReceiver(long maxFile = Limits.DefaultMaxFileBytes) =>
        new(_sent.SendAsync, new ConsoleView(_output), Downloads, maxFile, _clock);

    private static byte[] Random(int size) => RandomNumberGenerator.GetBytes(size);

    private Message Result => Assert.Single(_sent.All, m => m.Type == MessageType.FileResult);

    private string[] SavedFiles => Directory.Exists(Downloads) ? Directory.GetFiles(Downloads) : [];

    [Fact]
    public async Task ChunksInAnyOrderAreSavedAsIdenticalFile()
    {
        var receiver = NewReceiver();
        var content = Random(200 * 1024);
        var start = FileMessages.Start(content, "report.pdf");

        await receiver.HandleAsync(start);
        foreach (var index in new[] { 3, 0, 2, 1 })
        {
            await receiver.HandleAsync(FileMessages.Chunk(start, content, index));
        }

        await receiver.HandleAsync(FileMessages.End(start));

        Assert.Equal(content, await File.ReadAllBytesAsync(Path.Combine(Downloads, "report.pdf")));
        Assert.True(Result.Ok);
        Assert.Equal(start.FileId, Result.FileId);
        Assert.Contains("alice posílá soubor report.pdf (200 kB)", _output.ToString());
        Assert.Contains("uložen", _output.ToString());
    }

    [Fact]
    public async Task EmptyFileIsSaved()
    {
        var receiver = NewReceiver();
        var start = FileMessages.Start([], "empty.txt");

        await receiver.HandleAsync(start);
        await receiver.HandleAsync(FileMessages.End(start));

        Assert.Empty(await File.ReadAllBytesAsync(Path.Combine(Downloads, "empty.txt")));
        Assert.True(Result.Ok);
    }

    [Fact]
    public async Task Ac011_2_WrongSha256SavesNothingAndReportsError()
    {
        var receiver = NewReceiver();
        var content = Random(1000);
        var start = FileMessages.Start(content, sha: new string('a', 64));

        await receiver.HandleAsync(start);
        await receiver.HandleAsync(FileMessages.Chunk(start, content, 0));
        await receiver.HandleAsync(FileMessages.End(start));

        Assert.Empty(SavedFiles);
        Assert.False(Result.Ok);
        Assert.Contains("SHA-256", Result.Content);
        Assert.Contains("SHA-256", _output.ToString());
    }

    [Fact]
    public async Task Ac011_2_MissingChunkSavesNothingAndReportsError()
    {
        var receiver = NewReceiver();
        var content = Random(150 * 1024);
        var start = FileMessages.Start(content);

        await receiver.HandleAsync(start);
        await receiver.HandleAsync(FileMessages.Chunk(start, content, 0));
        await receiver.HandleAsync(FileMessages.Chunk(start, content, 2));
        await receiver.HandleAsync(FileMessages.End(start));

        Assert.Empty(SavedFiles);
        Assert.False(Result.Ok);
        Assert.Contains("chunk", Result.Content, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("a.bin", _output.ToString());
    }

    [Theory]
    [InlineData("duplicate")]
    [InlineData("out-of-range")]
    [InlineData("wrong-size")]
    public async Task BadChunkCancelsTransfer(string kind)
    {
        var receiver = NewReceiver();
        var content = Random(100 * 1024);
        var start = FileMessages.Start(content);
        await receiver.HandleAsync(start);
        await receiver.HandleAsync(FileMessages.Chunk(start, content, 0));

        var bad = kind switch
        {
            "duplicate" => FileMessages.Chunk(start, content, 0),
            "out-of-range" => FileMessages.Chunk(start, content, 1) with { ChunkIndex = 2 },
            _ => FileMessages.Chunk(start, content, 1) with { Data = Convert.ToBase64String(new byte[10]) },
        };
        await receiver.HandleAsync(bad);
        await receiver.HandleAsync(FileMessages.Chunk(start, content, 1));
        await receiver.HandleAsync(FileMessages.End(start));

        Assert.Empty(SavedFiles);
        Assert.False(Result.Ok);
    }

    [Fact]
    public async Task Ac011_3_NameWithPathIsSavedOnlyInsideDownloads()
    {
        var receiver = NewReceiver();
        var content = Random(10);
        var start = FileMessages.Start(content, @"..\..\x.exe");

        await receiver.HandleAsync(start);
        await receiver.HandleAsync(FileMessages.Chunk(start, content, 0));
        await receiver.HandleAsync(FileMessages.End(start));

        Assert.Equal([Path.Combine(Downloads, "x.exe")], SavedFiles);
        Assert.Equal(["downloads"], Directory.GetFileSystemEntries(_directory.Path).Select(Path.GetFileName));
        Assert.True(Result.Ok);
    }

    [Fact]
    public async Task ExistingFileIsNotOverwritten()
    {
        Directory.CreateDirectory(Downloads);
        await File.WriteAllTextAsync(Path.Combine(Downloads, "a.txt"), "old");
        await File.WriteAllTextAsync(Path.Combine(Downloads, "a (1).txt"), "old");
        var receiver = NewReceiver();
        var content = Random(10);
        var start = FileMessages.Start(content, "a.txt");

        await receiver.HandleAsync(start);
        await receiver.HandleAsync(FileMessages.Chunk(start, content, 0));
        await receiver.HandleAsync(FileMessages.End(start));

        Assert.Equal("old", await File.ReadAllTextAsync(Path.Combine(Downloads, "a.txt")));
        Assert.Equal(content, await File.ReadAllBytesAsync(Path.Combine(Downloads, "a (2).txt")));
    }

    [Fact]
    public async Task FileOverOwnLimitIsRejectedAtStart()
    {
        var receiver = NewReceiver(maxFile: 1000);

        await receiver.HandleAsync(FileMessages.StartOfSize(1001));

        Assert.False(Result.Ok);
        Assert.Contains("1000", Result.Content);
    }

    [Fact]
    public async Task Ac011_6_TwentyFirstFileIsRejected()
    {
        var receiver = NewReceiver();
        for (var i = 0; i < FileReceiver.MaxFiles; i++)
        {
            var start = FileMessages.Start([], $"f{i}.txt");
            await receiver.HandleAsync(start);
            await receiver.HandleAsync(FileMessages.End(start));
        }

        var last = FileMessages.Start([], "f20.txt");
        await receiver.HandleAsync(last);

        var results = _sent.All.Where(m => m.Type == MessageType.FileResult).ToArray();
        Assert.Equal(FileReceiver.MaxFiles, results.Count(r => r.Ok));
        var rejected = Assert.Single(results, r => !r.Ok);
        Assert.Equal(last.FileId, rejected.FileId);
        Assert.Contains("20", rejected.Content);
        Assert.Equal(FileReceiver.MaxFiles, SavedFiles.Length);
    }

    [Fact]
    public async Task Ac011_6_FileOverTwentyMegabytesInTotalIsRejected()
    {
        var receiver = NewReceiver(maxFile: 16 * 1024 * 1024);

        await receiver.HandleAsync(FileMessages.StartOfSize(15 * 1024 * 1024));
        var over = FileMessages.StartOfSize(6 * 1024 * 1024);
        await receiver.HandleAsync(over);

        var rejected = Assert.Single(_sent.All, m => m.Type == MessageType.FileResult);
        Assert.Equal(over.FileId, rejected.FileId);
        Assert.False(rejected.Ok);
    }

    [Fact]
    public async Task FailedTransferDoesNotUseUpQuota()
    {
        var receiver = NewReceiver(maxFile: 16 * 1024 * 1024);
        var first = FileMessages.StartOfSize(15 * 1024 * 1024);
        await receiver.HandleAsync(first);
        await receiver.HandleAsync(FileMessages.End(first));

        await receiver.HandleAsync(FileMessages.StartOfSize(6 * 1024 * 1024));

        Assert.Single(_sent.All, m => m.Type == MessageType.FileResult);
    }

    [Fact]
    public async Task TransferWithoutChunkFor30SecondsTimesOut()
    {
        var receiver = NewReceiver();
        var content = Random(100 * 1024);
        var start = FileMessages.Start(content);
        await receiver.HandleAsync(start);
        _clock.Now += TimeSpan.FromSeconds(29);
        await receiver.HandleAsync(FileMessages.Chunk(start, content, 0));
        _clock.Now += TimeSpan.FromSeconds(29);
        await receiver.SweepAsync();
        Assert.DoesNotContain(_sent.All, m => m.Type == MessageType.FileResult);

        _clock.Now += TimeSpan.FromSeconds(2);
        await receiver.SweepAsync();
        await receiver.HandleAsync(FileMessages.Chunk(start, content, 1));
        await receiver.HandleAsync(FileMessages.End(start));

        Assert.False(Result.Ok);
        Assert.Empty(SavedFiles);
        Assert.Contains("vypršel", _output.ToString());
    }

    [Fact]
    public async Task ServerCancellationShowsErrorAndSavesNothing()
    {
        var receiver = NewReceiver();
        var content = Random(100 * 1024);
        var start = FileMessages.Start(content);
        await receiver.HandleAsync(start);
        await receiver.HandleAsync(FileMessages.Chunk(start, content, 0));

        var cancel = Message.Create(MessageType.FileResult) with { FileId = start.FileId, Ok = false, Content = "Odesílatel se odpojil." };
        Assert.True(await receiver.HandleResultAsync(cancel));
        await receiver.HandleAsync(FileMessages.Chunk(start, content, 1));
        await receiver.HandleAsync(FileMessages.End(start));

        Assert.Empty(SavedFiles);
        Assert.Empty(_sent.All);
        Assert.Contains("Odesílatel se odpojil.", _output.ToString());
        Assert.False(await receiver.HandleResultAsync(cancel));
    }
}

public sealed class FileSenderTests : IDisposable
{
    private readonly TempDirectory _directory = new();
    private readonly SentMessages _sent = new();
    private readonly SafeWriter _output = new();
    private readonly ManualClock _clock = new();

    public void Dispose() => _directory.Dispose();

    private FileSender NewSender(long maxFile = Limits.DefaultMaxFileBytes) =>
        new(_sent.SendAsync, new ConsoleView(_output), maxFile, _clock);

    private string CreateFile(string name, int size)
    {
        var path = _directory.File(name);
        File.WriteAllBytes(path, RandomNumberGenerator.GetBytes(size));
        return path;
    }

    [Fact]
    public async Task SendsStartChunksAndEnd()
    {
        var path = CreateFile("photo.jpg", 200 * 1024);
        var content = await File.ReadAllBytesAsync(path);

        await NewSender().SendAsync("bob", path);

        var sent = _sent.All;
        var start = sent[0];
        Assert.Equal((MessageType.FileStart, "bob", "photo.jpg", 200 * 1024L, 4), (start.Type, start.Target, start.FileName, start.FileSize, start.ChunkCount));
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(content)), start.Sha256);
        Assert.Equal([0, 1, 2, 3], sent[1..5].Select(m => m.ChunkIndex!.Value));
        Assert.All(sent[1..5], m => Assert.Equal(start.FileId, m.FileId));
        Assert.Equal(content, sent[1..5].SelectMany(m => Convert.FromBase64String(m.Data!)).ToArray());
        Assert.Equal(MessageType.FileEnd, sent[5].Type);
        Assert.Equal(6, sent.Length);
        Assert.All(sent, m => Assert.Null(MessageValidator.Validate(m)));
    }

    [Fact]
    public async Task Ac011_4_FileOverLimitIsNotSent()
    {
        var path = CreateFile("big.bin", 1000);

        await NewSender(maxFile: 999).SendAsync("bob", path);

        Assert.Empty(_sent.All);
        Assert.Contains("999", _output.ToString());
    }

    [Fact]
    public async Task Ac011_4_DefaultLimitIsOneMegabyte()
    {
        var path = CreateFile("big.bin", 1024 * 1024 + 1);

        await NewSender().SendAsync("bob", path);

        Assert.Empty(_sent.All);
    }

    [Fact]
    public async Task MissingFileIsReported()
    {
        await NewSender().SendAsync("bob", _directory.File("nothing.txt"));

        Assert.Empty(_sent.All);
        Assert.Contains("nothing.txt", _output.ToString());
    }

    [Fact]
    public async Task QuotedPathWorks()
    {
        var path = CreateFile("my file.txt", 10);

        await NewSender().SendAsync("bob", $"\"{path}\"");

        Assert.Equal("my file.txt", _sent.All[0].FileName);
    }

    [Fact]
    public async Task Ac011_2_ErrorResultIsShownToSender()
    {
        var sender = NewSender();
        await sender.SendAsync("bob", CreateFile("a.txt", 10));
        var fileId = _sent.All[0].FileId;

        var handled = sender.HandleResult(Message.Create(MessageType.FileResult) with { Sender = "bob", FileId = fileId, Ok = false, Content = "Nesouhlasí SHA-256." });

        Assert.True(handled);
        Assert.Contains("a.txt", _output.ToString());
        Assert.Contains("Nesouhlasí SHA-256.", _output.ToString());
        Assert.False(sender.HandleResult(Message.Create(MessageType.FileResult) with { FileId = fileId, Ok = true }));
    }

    [Fact]
    public async Task Ac011_1_OkResultIsShownToSender()
    {
        var sender = NewSender();
        await sender.SendAsync("bob", CreateFile("a.txt", 10));

        sender.HandleResult(Message.Create(MessageType.FileResult) with { Sender = "bob", FileId = _sent.All[0].FileId, Ok = true });

        Assert.Contains("Soubor a.txt doručen uživateli bob.", _output.ToString());
    }

    [Fact]
    public async Task EarlyErrorStopsSendingChunks()
    {
        var sender = NewSender();
        _sent.OnSend = message =>
        {
            if (message.Type == MessageType.FileChunk)
            {
                sender.HandleResult(Message.Create(MessageType.FileResult) with { FileId = message.FileId, Ok = false, Content = "Uživatel bob není připojen." });
            }

            return Task.CompletedTask;
        };

        await sender.SendAsync("bob", CreateFile("a.bin", 300 * 1024));

        Assert.Equal([MessageType.FileStart, MessageType.FileChunk], _sent.All.Select(m => m.Type));
    }

    [Fact]
    public async Task ServerErrorForStartCancelsTransfer()
    {
        var sender = NewSender();
        await sender.SendAsync("bob", CreateFile("a.txt", 10));

        sender.HandleReply(Message.ErrorText("Ztlumen/a ještě 5 s.", _sent.All[0].Id));

        Assert.False(sender.HandleResult(Message.Create(MessageType.FileResult) with { FileId = _sent.All[0].FileId, Ok = true }));
        Assert.Contains("a.txt", _output.ToString());
    }

    [Fact]
    public async Task RateLimitWarningForStartStopsSendingChunks()
    {
        var sender = NewSender();
        _sent.OnSend = message =>
        {
            if (message.Type == MessageType.FileStart)
            {
                sender.HandleReply(Message.SystemText("Posíláš víc než 5 zpráv za sekundu, zprávy navíc se zahazují.") with { RefId = message.Id });
            }

            return Task.CompletedTask;
        };

        await sender.SendAsync("bob", CreateFile("a.bin", 300 * 1024));

        Assert.Equal([MessageType.FileStart], _sent.All.Select(m => m.Type));
    }

    [Fact]
    public async Task UnrelatedReplyDoesNotCancelTransfer()
    {
        var sender = NewSender();
        await sender.SendAsync("bob", CreateFile("a.txt", 10));

        sender.HandleReply(Message.SystemText("bob se připojil/a."));
        sender.HandleReply(Message.ErrorText("Jiná chyba.", Message.NewId()));

        Assert.True(sender.HandleResult(Message.Create(MessageType.FileResult) with { FileId = _sent.All[0].FileId, Ok = true }));
    }

    [Fact]
    public async Task MissingResultTimesOutAfter30Seconds()
    {
        var sender = NewSender();
        await sender.SendAsync("bob", CreateFile("a.txt", 10));

        _clock.Now += TimeSpan.FromSeconds(29);
        sender.Sweep();
        Assert.DoesNotContain("nepotvrdil", _output.ToString());
        _clock.Now += TimeSpan.FromSeconds(2);
        sender.Sweep();

        Assert.Contains("nepotvrdil", _output.ToString());
        Assert.False(sender.HandleResult(Message.Create(MessageType.FileResult) with { FileId = _sent.All[0].FileId, Ok = true }));
    }
}

public sealed class FileRelayTests : IAsyncLifetime
{
    private TestServer _server = null!;

    public Task InitializeAsync()
    {
        _server = new TestServer(SessionLimits.Default with { FileIdleTimeout = TimeSpan.FromMilliseconds(500) }, maxFileBytes: 300 * 1024);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private static Message Start(byte[] content, string target = "bob") => FileMessages.Start(content) with { Sender = null, Target = target };

    private static Message Chunk(Message start, byte[] content, int index) => FileMessages.Chunk(start, content, index) with { Sender = null };

    private static Message End(Message start) => FileMessages.End(start) with { Sender = null };

    private async Task<(TestClient Alice, TestClient Bob)> PairAsync()
    {
        var bob = await _server.LoginAsync("bob");
        var alice = await _server.LoginAsync("alice");
        await bob.ReceiveUntilAsync(m => m.Content == "alice se připojil/a.");
        return (alice, bob);
    }

    [Fact]
    public async Task TransferIsRelayedAndResultGoesBackToSender()
    {
        var (alice, bob) = await PairAsync();
        using var a = alice;
        using var b = bob;
        var content = RandomNumberGenerator.GetBytes(70 * 1024);
        var start = Start(content);

        await alice.SendAsync(start);
        await alice.SendAsync(Chunk(start, content, 0));
        await alice.SendAsync(Chunk(start, content, 1));
        await alice.SendAsync(End(start));

        var relayedStart = await bob.ReceiveAsync();
        Assert.Equal((MessageType.FileStart, "alice", start.FileId, start.Sha256), (relayedStart!.Type, relayedStart.Sender, relayedStart.FileId, relayedStart.Sha256));
        var first = await bob.ReceiveAsync();
        var second = await bob.ReceiveAsync();
        Assert.Equal((0, 1), (first!.ChunkIndex, second!.ChunkIndex));
        Assert.Equal(MessageType.FileEnd, (await bob.ReceiveAsync())!.Type);

        await bob.SendAsync(Message.Create(MessageType.FileResult) with { FileId = start.FileId, Ok = true });
        var result = await alice.ReceiveAsync();
        Assert.Equal((MessageType.FileResult, "bob", true), (result!.Type, result.Sender, result.Ok));

        var next = Start(content);
        await alice.SendAsync(next);
        Assert.Equal(next.FileId, (await bob.ReceiveAsync())!.FileId);
    }

    [Fact]
    public async Task StartToUnknownUserFails()
    {
        using var alice = await _server.LoginAsync("alice");
        var start = Start([1, 2, 3], target: "nobody");

        await alice.SendAsync(start);

        var result = await alice.ReceiveAsync();
        Assert.Equal((MessageType.FileResult, start.FileId, false), (result!.Type, result.FileId, result.Ok));
        Assert.Contains("nobody", result.Content);
    }

    [Fact]
    public async Task StartOverServerLimitFails()
    {
        var (alice, bob) = await PairAsync();
        using var a = alice;
        using var b = bob;
        var start = Start(new byte[300 * 1024 + 1]);

        await alice.SendAsync(start);

        var result = await alice.ReceiveAsync();
        Assert.False(result!.Ok);
        Assert.Contains((300 * 1024).ToString(), result.Content);
        await bob.SendChatAsync("ping");
        Assert.Equal(MessageType.Chat, (await bob.ReceiveAsync())!.Type);
    }

    [Fact]
    public async Task SecondTransferAtOnceFails()
    {
        var (alice, bob) = await PairAsync();
        using var a = alice;
        using var b = bob;
        await alice.SendAsync(Start([1]));
        var second = Start([2]);

        await alice.SendAsync(second);

        var result = await alice.ReceiveAsync();
        Assert.Equal((second.FileId, false), (result!.FileId, result.Ok));
    }

    [Fact]
    public async Task MoreDataThanAnnouncedCancelsTransferOnBothSides()
    {
        var (alice, bob) = await PairAsync();
        using var a = alice;
        using var b = bob;
        var content = RandomNumberGenerator.GetBytes(10);
        var start = Start(content);
        await alice.SendAsync(start);
        await bob.ReceiveAsync();

        await alice.SendAsync(Chunk(start, content, 0));
        await alice.SendAsync(Chunk(start, content, 0));

        Assert.Equal(MessageType.FileChunk, (await bob.ReceiveAsync())!.Type);
        var toBob = await bob.ReceiveAsync();
        var toAlice = await alice.ReceiveAsync();
        Assert.Equal((MessageType.FileResult, false), (toBob!.Type, toBob.Ok));
        Assert.Equal((MessageType.FileResult, false), (toAlice!.Type, toAlice.Ok));
    }

    [Fact]
    public async Task ChunkFromOtherUserIsDropped()
    {
        var (alice, bob) = await PairAsync();
        using var a = alice;
        using var b = bob;
        using var carol = await _server.LoginAsync("carol");
        var content = RandomNumberGenerator.GetBytes(10);
        var start = Start(content);
        await alice.SendAsync(start);
        await bob.ReceiveUntilAsync(m => m.Type == MessageType.FileStart);

        await carol.SendAsync(Chunk(start, content, 0));
        await carol.SendAsync(End(start));
        await alice.SendAsync(Chunk(start, content, 0));

        var chunk = await bob.ReceiveUntilAsync(m => m.Type != MessageType.System);
        Assert.Equal((MessageType.FileChunk, "alice"), (chunk.Type, chunk.Sender));
    }

    [Fact]
    public async Task ResultFromSomeoneElseIsDropped()
    {
        var (alice, bob) = await PairAsync();
        using var a = alice;
        using var b = bob;
        using var carol = await _server.LoginAsync("carol");
        await alice.ReceiveUntilAsync(m => m.Content == "carol se připojil/a.");
        var start = Start([1]);
        await alice.SendAsync(start);

        await carol.SendAsync(Message.Create(MessageType.FileResult) with { FileId = start.FileId, Ok = true });
        await alice.SendChatAsync("ping");

        Assert.Equal(MessageType.Chat, (await alice.ReceiveAsync())!.Type);
    }

    [Fact]
    public async Task IdleTransferIsCancelledOnBothSides()
    {
        var (alice, bob) = await PairAsync();
        using var a = alice;
        using var b = bob;
        var start = Start([1, 2]);
        await alice.SendAsync(start);
        await bob.ReceiveAsync();

        var toAlice = await alice.ReceiveAsync();
        var toBob = await bob.ReceiveAsync();

        Assert.Equal((MessageType.FileResult, false), (toAlice!.Type, toAlice.Ok));
        Assert.Equal((MessageType.FileResult, start.FileId), (toBob!.Type, toBob.FileId));
        Assert.Contains("vypršel", toBob.Content);
    }

    [Fact]
    public async Task Ac011_5_SenderDisconnectCancelsTransferForRecipient()
    {
        var (alice, bob) = await PairAsync();
        using var b = bob;
        var content = RandomNumberGenerator.GetBytes(100 * 1024);
        var start = Start(content);
        await alice.SendAsync(start);
        await alice.SendAsync(Chunk(start, content, 0));
        await bob.ReceiveAsync();
        await bob.ReceiveAsync();

        alice.Dispose();

        var result = await bob.ReceiveUntilAsync(m => m.Type == MessageType.FileResult);
        Assert.Equal((start.FileId, false), (result.FileId, result.Ok));
        Assert.Contains("odpojil", result.Content);
    }

    [Fact]
    public async Task RecipientDisconnectCancelsTransferForSender()
    {
        var (alice, bob) = await PairAsync();
        using var a = alice;
        var start = Start([1]);
        await alice.SendAsync(start);
        await bob.ReceiveAsync();

        bob.Dispose();

        var result = await alice.ReceiveUntilAsync(m => m.Type == MessageType.FileResult);
        Assert.Equal((start.FileId, false), (result.FileId, result.Ok));
    }
}

public sealed class FileTransferEndToEndTests : IAsyncLifetime
{
    private readonly TempDirectory _directory = new();
    private readonly List<RunningClient> _clients = [];
    private TestServer _server = null!;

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
        _directory.Dispose();
    }

    [Fact]
    public async Task Ac011_1_FileOf200KbArrivesIdenticalAndBothSidesSeeConfirmation()
    {
        var alice = await StartAsync("alice");
        var bob = await StartAsync("bob");
        var content = RandomNumberGenerator.GetBytes(200 * 1024);
        var path = _directory.File("photo.jpg");
        await File.WriteAllBytesAsync(path, content);

        alice.Input.Add($"/send bob {path}");

        await alice.Output.WaitForAsync("Soubor photo.jpg doručen uživateli bob.");
        await bob.Output.WaitForAsync("alice posílá soubor photo.jpg (200 kB)");
        await bob.Output.WaitForAsync("uložen");
        Assert.Equal(content, await File.ReadAllBytesAsync(Path.Combine(bob.Downloads, "photo.jpg")));
    }

    [Fact]
    public async Task Ac011_5_SenderDisconnectLeavesNothingAtRecipient()
    {
        var bob = await StartAsync("bob");
        using var alice = await _server.LoginAsync("alice");
        var content = RandomNumberGenerator.GetBytes(200 * 1024);
        var start = FileMessages.Start(content, "half.bin") with { Sender = null };
        await alice.SendAsync(start);
        await alice.SendAsync(FileMessages.Chunk(start, content, 0) with { Sender = null });
        await bob.Output.WaitForAsync("alice posílá soubor half.bin");

        alice.Dispose();

        await bob.Output.WaitForAsync("Odesílatel se odpojil.");
        Assert.False(Directory.Exists(bob.Downloads) && Directory.EnumerateFileSystemEntries(bob.Downloads).Any());
    }

    private async Task<RunningClient> StartAsync(string name)
    {
        var input = new ScriptedInput();
        var output = new SafeWriter();
        var downloads = Path.Combine(_directory.Path, name, "downloads");
        var client = new ChatClient(new ClientOptions("127.0.0.1", _server.Port, TestTls.ServerPin, Limits.DefaultMaxFileBytes), new ConsoleView(output), input, downloadsDirectory: downloads);
        var running = new RunningClient(input, output, client.RunAsync(), downloads);
        _clients.Add(running);
        input.Add(name);
        await output.WaitForAsync($"Přihlášen/a jako {name}.");
        return running;
    }

    private sealed record RunningClient(ScriptedInput Input, SafeWriter Output, Task<int> Run, string Downloads);
}