using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Common;

namespace Client;

internal sealed class ChatClient(ClientOptions options, ConsoleView view, TextReader input, TimeSpan? welcomeTimeout = null)
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan DefaultWelcomeTimeout = TimeSpan.FromSeconds(10);

    private readonly ECDiffieHellman _key = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private Stream? _stream;

    public string? Name { get; private set; }

    public string? Room { get; private set; }

    // Asks for a name, connects, logs in and runs the receive and input loops until either ends; returns the process exit code.
    public async Task<int> RunAsync()
    {
        if (options.Pin is not null)
        {
            view.Error("Upozornění: TLS zatím není hotové, spojení není šifrované a --pin se zatím nekontroluje.");
        }

        var name = await AskNameAsync();
        if (name is null)
        {
            return 1;
        }

        using var tcp = new TcpClient();
        try
        {
            using var timeout = new CancellationTokenSource(ConnectTimeout);
            await tcp.ConnectAsync(options.Host, options.Port, timeout.Token);
            _stream = tcp.GetStream();
            await SendAsync(Message.Create(MessageType.Hello) with
            {
                Content = name,
                PublicKey = Convert.ToBase64String(_key.PublicKey.ExportSubjectPublicKeyInfo()),
            });
        }
        catch (Exception e) when (e is SocketException or OperationCanceledException or IOException)
        {
            view.Error($"Nelze se připojit k {options.Host}:{options.Port}.");
            return 1;
        }

        var reader = new LineReader(_stream);
        if (!await WaitForWelcomeAsync(reader))
        {
            return 1;
        }

        var receive = ReceiveLoopAsync(reader);
        var typing = InputLoopAsync();
        var finished = await Task.WhenAny(receive, typing);
        if (finished == typing && await typing)
        {
            return 0;
        }

        view.Error("Spojení se serverem ztraceno.");
        return 1;
    }

    private async Task<string?> AskNameAsync()
    {
        while (true)
        {
            view.Prompt("Zadej jméno: ");
            var line = await Task.Run(input.ReadLine);
            if (line is null)
            {
                return null;
            }

            var name = line.Trim();
            if (MessageValidator.IsValidUserName(name))
            {
                return name;
            }

            view.Error($"Neplatné jméno {name}: 1 až {Limits.MaxNameLength} znaků, jen písmena bez diakritiky, číslice, _ a -.");
        }
    }

    private async Task<bool> WaitForWelcomeAsync(LineReader reader)
    {
        using var timeout = new CancellationTokenSource(welcomeTimeout ?? DefaultWelcomeTimeout);
        try
        {
            while (await reader.ReadLineAsync(timeout.Token) is { } line)
            {
                var message = Parse(line);
                if (message?.Type == MessageType.Welcome)
                {
                    Handle(message);
                    view.Info("Napiš /help pro seznam příkazů.");
                    return true;
                }

                if (message is not null)
                {
                    Handle(message);
                }

                if (message?.Type == MessageType.Error)
                {
                    return false;
                }
            }
        }
        catch (OperationCanceledException)
        {
            view.Error("Server neodpověděl na přihlášení.");
            return false;
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException)
        {
        }

        view.Error("Spojení se serverem ztraceno.");
        return false;
    }

    private async Task ReceiveLoopAsync(LineReader reader)
    {
        try
        {
            while (await reader.ReadLineAsync() is { } line)
            {
                if (Parse(line) is { } message)
                {
                    Handle(message);
                }
            }
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException)
        {
        }
    }

    private Message? Parse(string line)
    {
        var parsed = MessageValidator.Parse(line);
        if (parsed.Message is null)
        {
            view.Error($"Neplatná zpráva od serveru: {parsed.Error}");
        }

        return parsed.Message;
    }

    // Applies and shows one message; a failure here never ends the client, it only skips that message.
    private void Handle(Message message)
    {
        try
        {
            Apply(message);
            view.Show(message);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Console.Error.WriteLine($"Zprávu {message.Type} nejde zobrazit: {e.Message}");
        }
    }

    private void Apply(Message message)
    {
        switch (message.Type)
        {
            case MessageType.Welcome:
                Name = message.Content;
                break;
            case MessageType.NickChanged when string.Equals(message.Content, Name, StringComparison.OrdinalIgnoreCase):
                Name = message.Target;
                break;
            case MessageType.Context:
                Room = message.Target;
                break;
        }
    }

    // Reads commands until /quit or end of input (returns true) or until sending fails because the connection dropped (returns false).
    private async Task<bool> InputLoopAsync()
    {
        while (await Task.Run(input.ReadLine) is { } line)
        {
            var command = CommandParser.Parse(line);
            if (command.Kind == CommandKind.Quit)
            {
                return true;
            }

            var message = ToMessage(command);
            if (message is null)
            {
                continue;
            }

            try
            {
                await SendAsync(message);
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
                return false;
            }
        }

        return true;
    }

    private Message? ToMessage(Command command)
    {
        switch (command.Kind)
        {
            case CommandKind.Chat:
                return Message.Create(MessageType.Chat) with { Content = command.Text };
            case CommandKind.RoomChat:
                return Message.Create(MessageType.Chat) with { Target = command.Target, Content = command.Text };
            case CommandKind.List:
                return Message.Create(MessageType.List);
            case CommandKind.Nick:
                return Message.Create(MessageType.Nick) with { Content = command.Target };
            case CommandKind.Join:
                return Message.Create(MessageType.Join) with { Target = command.Target };
            case CommandKind.Leave:
                return Message.Create(MessageType.Leave);
            case CommandKind.Rooms:
                return Message.Create(MessageType.Rooms);
            case CommandKind.Help:
                view.Help();
                return null;
            case CommandKind.Invalid:
                view.Error(command.Text!);
                return null;
            case CommandKind.Private or CommandKind.PrivateWithReceipt or CommandKind.Fingerprint:
                view.Error("Soukromé zprávy zatím nejsou k dispozici.");
                return null;
            case CommandKind.Send:
                view.Error("Přenos souborů zatím není k dispozici.");
                return null;
            default:
                return null;
        }
    }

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