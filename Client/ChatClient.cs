using System.Globalization;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Common;

namespace Client;

internal sealed class ChatClient(string host, int port)
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);

    private readonly ECDiffieHellman _key = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private Stream? _stream;

    // Connects, logs in with hello and runs the receive and input loops until either of them ends.
    public async Task RunAsync()
    {
        Console.Write("Enter your username: ");
        var name = Console.ReadLine()?.Trim();
        if (!MessageValidator.IsValidUserName(name))
        {
            Console.WriteLine("Username must be 1-32 characters: letters, digits, _ or -.");
            return;
        }

        using var tcp = new TcpClient();
        try
        {
            using var timeout = new CancellationTokenSource(ConnectTimeout);
            await tcp.ConnectAsync(host, port, timeout.Token);
        }
        catch (Exception e) when (e is SocketException or OperationCanceledException)
        {
            Console.WriteLine($"Cannot connect to {host}:{port}.");
            return;
        }

        _stream = tcp.GetStream();
        try
        {
            await SendAsync(Message.Create(MessageType.Hello) with
            {
                Content = name,
                PublicKey = Convert.ToBase64String(_key.PublicKey.ExportSubjectPublicKeyInfo()),
            });
        }
        catch (IOException)
        {
            Console.WriteLine($"Cannot connect to {host}:{port}.");
            return;
        }

        var receive = ReceiveLoopAsync(new LineReader(_stream));
        var input = InputLoopAsync();
        await Task.WhenAny(receive, input);
        Console.WriteLine("Disconnected from server.");
    }

    private async Task ReceiveLoopAsync(LineReader reader)
    {
        try
        {
            while (await reader.ReadLineAsync() is { } line)
            {
                var parsed = MessageValidator.Parse(line);
                if (parsed.Message is null)
                {
                    Console.WriteLine($"[warning] Invalid message from server: {parsed.Error}");
                    continue;
                }

                Show(parsed.Message);
            }
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException)
        {
        }

        Console.WriteLine("Connection to the server lost.");
    }

    private async Task InputLoopAsync()
    {
        while (await Task.Run(Console.ReadLine) is { } input)
        {
            input = input.Trim();
            if (input.Length == 0)
            {
                continue;
            }

            if (input == "/quit")
            {
                return;
            }

            var message = input == "/list"
                ? Message.Create(MessageType.List)
                : Message.Create(MessageType.Chat) with { Content = input };
            try
            {
                await SendAsync(message);
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
                return;
            }
        }
    }

    private static void Show(Message message)
    {
        var text = message.Type switch
        {
            MessageType.Chat => $"{Clean(message.Sender)}: {Clean(message.Content)}",
            MessageType.List => $"Online: {Clean(string.Join(", ", message.Items ?? []))}",
            MessageType.Welcome => $"Logged in as {Clean(message.Content)}.",
            MessageType.Error => $"[error] {Clean(message.Content)}",
            _ => $"[{message.Type}] {Clean(message.Content)}",
        };
        Console.WriteLine(text);
    }

    private static string Clean(string? text) =>
        string.Concat((text ?? "").Where(c => !char.IsControl(c) && char.GetUnicodeCategory(c) != UnicodeCategory.Format));

    private async Task SendAsync(Message message)
    {
        await _writeLock.WaitAsync();
        try
        {
            await _stream!.WriteAsync(Utf8.GetBytes(message.ToJson() + "\n"));
        }
        finally
        {
            _writeLock.Release();
        }
    }
}