using System.Collections.Concurrent;
using Client;
using Common;

namespace Tests;

public class CommandParserTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyInputIsNothing(string? input)
    {
        Assert.Equal(CommandKind.None, CommandParser.Parse(input).Kind);
    }

    [Fact]
    public void PlainTextIsChat()
    {
        Assert.Equal(new Command(CommandKind.Chat, Text: "ahoj  všichni /msg"), CommandParser.Parse("  ahoj  všichni /msg  "));
    }

    [Fact]
    public void MsgKeepsWholeMultiWordText()
    {
        var command = CommandParser.Parse("/msg B ahoj jak  se máš");

        Assert.Equal(new Command(CommandKind.Private, "B", "ahoj jak  se máš"), command);
    }

    [Fact]
    public void MsgToleratesExtraSpacesBetweenArguments()
    {
        Assert.Equal(new Command(CommandKind.Private, "B", "ahoj"), CommandParser.Parse("/msg   B    ahoj"));
    }

    [Fact]
    public void MsgrRequestsReceipt()
    {
        Assert.Equal(new Command(CommandKind.PrivateWithReceipt, "bob", "přečti si to"), CommandParser.Parse("/msgr bob přečti si to"));
    }

    [Fact]
    public void MsgToRoomIsRoomChat()
    {
        Assert.Equal(new Command(CommandKind.RoomChat, "#general", "ahoj všem"), CommandParser.Parse("/msg #General ahoj všem"));
    }

    [Theory]
    [InlineData("/list", nameof(CommandKind.List))]
    [InlineData("/LIST", nameof(CommandKind.List))]
    [InlineData("/leave", nameof(CommandKind.Leave))]
    [InlineData("/rooms", nameof(CommandKind.Rooms))]
    [InlineData("/help", nameof(CommandKind.Help))]
    [InlineData("/quit", nameof(CommandKind.Quit))]
    public void CommandsWithoutArguments(string input, string kind)
    {
        Assert.Equal(new Command(Enum.Parse<CommandKind>(kind)), CommandParser.Parse(input));
    }

    [Fact]
    public void NickTakesNewName()
    {
        Assert.Equal(new Command(CommandKind.Nick, "Alice"), CommandParser.Parse("/nick Alice"));
    }

    [Theory]
    [InlineData("/join #room", "#room")]
    [InlineData("/join room", "#room")]
    [InlineData("/join #My-Room", "#my-room")]
    public void JoinNormalizesRoomName(string input, string room)
    {
        Assert.Equal(new Command(CommandKind.Join, room), CommandParser.Parse(input));
    }

    [Fact]
    public void SendKeepsPathWithSpaces()
    {
        Assert.Equal(new Command(CommandKind.Send, "bob", @"C:\moje soubory\a b.txt"), CommandParser.Parse(@"/send bob C:\moje soubory\a b.txt"));
    }

    [Fact]
    public void FingerprintTakesName()
    {
        Assert.Equal(new Command(CommandKind.Fingerprint, "bob"), CommandParser.Parse("/fingerprint bob"));
    }

    [Theory]
    [InlineData("/msg")]
    [InlineData("/msg bob")]
    [InlineData("/msg bob    ")]
    [InlineData("/msgr")]
    [InlineData("/msgr bob")]
    [InlineData("/msgr #room text")]
    [InlineData("/msg b@d text")]
    [InlineData("/msg #Bad_Room text")]
    [InlineData("/nick")]
    [InlineData("/nick a b")]
    [InlineData("/nick žluťák")]
    [InlineData("/join")]
    [InlineData("/join #a_b")]
    [InlineData("/send")]
    [InlineData("/send bob")]
    [InlineData("/fingerprint")]
    [InlineData("/fingerprint bob extra")]
    [InlineData("/join #a #b")]
    [InlineData("/teleport bob")]
    [InlineData("/")]
    public void InvalidOrIncompleteCommandsAreRejectedWithMessage(string input)
    {
        var command = CommandParser.Parse(input);

        Assert.Equal(CommandKind.Invalid, command.Kind);
        Assert.False(string.IsNullOrWhiteSpace(command.Text));
    }

    [Fact]
    public void TooLongTextIsRejected()
    {
        Assert.Equal(CommandKind.Invalid, CommandParser.Parse(new string('a', Limits.MaxContentLength + 1)).Kind);
        Assert.Equal(CommandKind.Invalid, CommandParser.Parse("/msg bob " + new string('a', Limits.MaxContentLength + 1)).Kind);
        Assert.Equal(CommandKind.Chat, CommandParser.Parse(new string('a', Limits.MaxContentLength)).Kind);
    }
}

public class ConsoleViewTests
{
    [Theory]
    [InlineData("\u001b[2K\r[System] fake", "[2K[System] fake")]
    [InlineData("a\nb\tc\u0007", "abc")]
    [InlineData("evil\u202Etxt.exe", "eviltxt.exe")]
    [InlineData("zero\u200Bwidth\u200D\uFEFF", "zerowidth")]
    [InlineData("line\u2028sep\u2029", "linesep")]
    [InlineData("c1\u0085\u009b", "c1")]
    [InlineData("ok\U000E0041\U000E0042", "ok")]
    [InlineData("Příliš žluťoučký kůň 🐎", "Příliš žluťoučký kůň 🐎")]
    [InlineData(null, "")]
    public void SanitizeRemovesControlBidiAndZeroWidthCharacters(string? input, string expected)
    {
        Assert.Equal(expected, ConsoleView.Sanitize(input));
    }

    [Fact]
    public void ChatShowsSenderAndText()
    {
        var line = ConsoleView.Format(Chat("A", "ahoj"));

        Assert.Equal(new OutputLine("A: ahoj", Tone.Normal), line);
    }

    [Fact]
    public void RoomChatHasRoomPrefix()
    {
        Assert.Equal("[#room] A: ahoj", ConsoleView.Format(Chat("A", "ahoj") with { Target = "#room" })!.Text);
    }

    [Fact]
    public void HistoryIsGrey()
    {
        Assert.Equal(Tone.History, ConsoleView.Format(Chat("A", "stará") with { History = true })!.Tone);
    }

    [Fact]
    public void ChatContentCannotFakeSystemLine()
    {
        var line = ConsoleView.Format(Chat("A", "\u001b[33m\r\n[System] server se vypíná"));

        Assert.Equal("A: [33m[System] server se vypíná", line!.Text);
        Assert.Equal(Tone.Normal, line.Tone);
    }

    [Fact]
    public void SystemIsYellowAndErrorIsRed()
    {
        Assert.Equal(new OutputLine("B se připojil/a.", Tone.System), ConsoleView.Format(Message.SystemText("B se připojil/a.")));
        Assert.Equal(new OutputLine("Jméno je obsazené.", Tone.Error), ConsoleView.Format(Message.ErrorText("Jméno je obsazené.")));
    }

    [Fact]
    public void ListAndRoomsShowItems()
    {
        Assert.Equal("Připojení uživatelé: A, B", ConsoleView.Format(Message.Create(MessageType.List) with { Items = ["A", "B"] })!.Text);
        Assert.Equal("Místnosti: #a (2), #b (1)", ConsoleView.Format(Message.Create(MessageType.Rooms) with { Items = ["#a (2)", "#b (1)"] })!.Text);
        Assert.Equal("Žádné místnosti.", ConsoleView.Format(Message.Create(MessageType.Rooms) with { Items = [] })!.Text);
    }

    [Fact]
    public void NickChangedAndContextAreAnnounced()
    {
        Assert.Equal("A je nyní Alice.", ConsoleView.Format(Message.Create(MessageType.NickChanged) with { Content = "A", Target = "Alice" })!.Text);
        Assert.Equal("Jsi v místnosti #x.", ConsoleView.Format(Message.Create(MessageType.Context) with { Target = "#x" })!.Text);
        Assert.Equal("Jsi ve veřejném chatu.", ConsoleView.Format(Message.Create(MessageType.Context))!.Text);
    }

    [Fact]
    public void PrivateLineIsMagentaWithLabel()
    {
        Assert.Equal(new OutputLine("A (soukromě): ahoj jak se máš", Tone.Private), ConsoleView.FormatPrivate("A", "ahoj jak se máš"));
    }

    [Fact]
    public void HelpListsEveryCommand()
    {
        foreach (var command in new[] { "/msg", "/msgr", "/list", "/nick", "/join", "/leave", "/rooms", "/send", "/fingerprint", "/help", "/quit" })
        {
            Assert.Contains(command, ConsoleView.HelpText);
        }
    }

    private static Message Chat(string sender, string text) => Message.Create(MessageType.Chat) with { Sender = sender, Content = text };
}

public class ClientOptionsTests
{
    private static readonly string Pin = new('A', 64);

    [Fact]
    public void UsesDefaultsWithoutArguments()
    {
        Assert.Equal(new ClientOptions("127.0.0.1", 6464, null, Limits.DefaultMaxFileBytes), ClientOptions.Parse([]));
    }

    [Fact]
    public void ReadsAllArguments()
    {
        var options = ClientOptions.Parse(["10.0.0.5", "7000", "--pin", Pin, "--max-file", "2048"]);

        Assert.Equal(new ClientOptions("10.0.0.5", 7000, Pin.ToLowerInvariant(), 2048), options);
    }

    [Fact]
    public void AcceptsPinWithColons()
    {
        var pin = string.Join(':', Enumerable.Repeat("ab", 32));

        Assert.Equal(string.Concat(Enumerable.Repeat("ab", 32)), ClientOptions.Parse(["--pin", pin]).Pin);
    }

    [Theory]
    [InlineData("host", "abc")]
    [InlineData("host", "0")]
    [InlineData("host", "70000")]
    [InlineData("--pin")]
    [InlineData("--pin", "xyz")]
    [InlineData("--max-file", "-1")]
    [InlineData("--max-file")]
    [InlineData("--unknown")]
    [InlineData("a", "1", "b")]
    public void RejectsInvalidArguments(params string[] args)
    {
        Assert.Throws<ArgumentException>(() => ClientOptions.Parse(args));
    }
}

public class ChatClientTests
{
    [Fact]
    public async Task ClientLogsInSendsChatAndShowsReplies()
    {
        await using var server = new TestServer();
        using var bob = await server.LoginAsync("bob");
        var input = new ScriptedInput();
        var output = new SafeWriter();
        var client = new ChatClient(new ClientOptions("127.0.0.1", server.Port, null, Limits.DefaultMaxFileBytes), new ConsoleView(output), input);
        var run = client.RunAsync();

        input.Add("al ice");
        input.Add("alice");
        await bob.ReceiveUntilAsync(m => m.Content == "alice se připojil/a.");
        input.Add("ahoj  všichni");
        var chat = await bob.ReceiveAsync();
        Assert.Equal(("alice", "ahoj  všichni"), (chat!.Sender, chat.Content));

        input.Add("/teleport");
        input.Add("/msg #nikde text");
        input.Add("/list");
        await WaitForAsync(output, "Připojení uživatelé: alice, bob");
        input.Add("/quit");

        Assert.Equal(0, await run.WaitAsync(TimeSpan.FromSeconds(5)));
        var text = output.ToString();
        Assert.Contains("Neplatné jméno al ice", text);
        Assert.Contains("Přihlášen/a jako alice.", text);
        Assert.Contains("alice: ahoj  všichni", text);
        Assert.Contains("Neznámý příkaz /teleport", text);
        Assert.Contains("Nejsi v místnosti #nikde.", text);
        await bob.ReceiveUntilAsync(m => m.Content == "alice se odpojil/a.");
    }

    [Fact]
    public async Task TakenNameEndsClientWithError()
    {
        await using var server = new TestServer();
        using var bob = await server.LoginAsync("bob");
        var input = new ScriptedInput();
        var output = new SafeWriter();
        var client = new ChatClient(new ClientOptions("127.0.0.1", server.Port, null, Limits.DefaultMaxFileBytes), new ConsoleView(output), input);

        input.Add("BOB");

        Assert.Equal(1, await client.RunAsync().WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Contains("Jméno BOB je obsazené.", output.ToString());
    }

    [Fact]
    public async Task UnreachableServerEndsClientWithError()
    {
        var input = new ScriptedInput();
        var output = new SafeWriter();
        var client = new ChatClient(new ClientOptions("127.0.0.1", 1, null, Limits.DefaultMaxFileBytes), new ConsoleView(output), input);

        input.Add("alice");

        Assert.Equal(1, await client.RunAsync().WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Contains("Nelze se připojit", output.ToString());
    }

    [Fact]
    public async Task SilentServerTimesOutWaitingForWelcome()
    {
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
            var input = new ScriptedInput();
            var output = new SafeWriter();
            var client = new ChatClient(new ClientOptions("127.0.0.1", port, null, Limits.DefaultMaxFileBytes), new ConsoleView(output), input, TimeSpan.FromMilliseconds(300));

            input.Add("alice");

            Assert.Equal(1, await client.RunAsync().WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Contains("Server neodpověděl", output.ToString());
        }
        finally
        {
            listener.Stop();
        }
    }

    private static async Task WaitForAsync(SafeWriter output, string text)
    {
        for (var i = 0; i < 100 && !output.ToString().Contains(text); i++)
        {
            await Task.Delay(50);
        }

        Assert.Contains(text, output.ToString());
    }

    private sealed class ScriptedInput : TextReader
    {
        private readonly BlockingCollection<string> _lines = [];

        public void Add(string line) => _lines.Add(line);

        public override string? ReadLine() => _lines.TryTake(out var line, TimeSpan.FromSeconds(10)) ? line : null;
    }

    private sealed class SafeWriter : StringWriter
    {
        private readonly Lock _lock = new();

        public override void Write(string? value)
        {
            lock (_lock)
            {
                base.Write(value);
            }
        }

        public override void WriteLine(string? value)
        {
            lock (_lock)
            {
                base.WriteLine(value);
            }
        }

        public override string ToString()
        {
            lock (_lock)
            {
                return base.ToString();
            }
        }
    }
}