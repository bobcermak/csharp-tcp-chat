using System.Net.Sockets;
using System.Text;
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
    [InlineData("6464", "6465")]
    public void RejectsInvalidArguments(params string[] args)
    {
        Assert.Throws<ArgumentException>(() => ServerOptions.Parse(args));
    }
}

public sealed class ServerSkeletonTests : IAsyncLifetime
{
    private readonly CancellationTokenSource _stop = new();
    private ChatServer _server = null!;
    private Task _acceptLoop = Task.CompletedTask;

    public Task InitializeAsync()
    {
        _server = new ChatServer(new ServerOptions(0, Limits.MinMaxLineBytes));
        _server.Start();
        _acceptLoop = _server.AcceptClientsAsync(_stop.Token);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _stop.CancelAsync();
        await _acceptLoop;
    }

    [Fact]
    public async Task InvalidJsonBeforeLoginGetsErrorAndDisconnect()
    {
        using var client = await Connect();

        await client.SendAsync("this is not json");

        var reply = await client.ReceiveAsync();
        Assert.Equal(MessageType.Error, reply!.Type);
        Assert.Null(await client.ReceiveAsync());
    }

    [Fact]
    public async Task OtherMessageBeforeHelloGetsErrorWithRefId()
    {
        using var client = await Connect();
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
        using var bystander = await Connect();
        using var flooder = await Connect();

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
            using var broken = await Connect();
            await broken.SendAsync("{\"type\":\"teleport\"");
        }

        using var client = await Connect();
        await client.SendAsync("[]");

        Assert.Equal(MessageType.Error, (await client.ReceiveAsync())!.Type);
    }

    private async Task<TestClient> Connect()
    {
        var tcp = new TcpClient();
        await tcp.ConnectAsync("127.0.0.1", _server.Port);
        return new TestClient(tcp);
    }

    private sealed class TestClient(TcpClient tcp) : IDisposable
    {
        private readonly NetworkStream _stream = tcp.GetStream();
        private readonly LineReader _reader = new(tcp.GetStream());

        public async Task SendAsync(string line)
        {
            await _stream.WriteAsync(Encoding.UTF8.GetBytes(line + "\n"));
        }

        public async Task<Message?> ReceiveAsync()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            string? line;
            try
            {
                line = await _reader.ReadLineAsync(timeout.Token);
            }
            catch (IOException)
            {
                return null;
            }

            if (line is null)
            {
                return null;
            }

            var parsed = MessageValidator.Parse(line);
            Assert.True(parsed.IsValid, parsed.Error);
            return parsed.Message;
        }

        public void Dispose() => tcp.Dispose();
    }
}