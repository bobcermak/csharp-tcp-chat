using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;
using Client.E2ee;
using Client.Files;
using Common;

namespace Client;

internal sealed class ChatClient(ClientOptions options, ConsoleView view, TextReader input, TimeSpan? welcomeTimeout = null, TimeSpan? handshakeTimeout = null, string? downloadsDirectory = null)
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan DefaultWelcomeTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan DefaultHandshakeTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan SweepPeriod = TimeSpan.FromSeconds(1);

    private readonly ECDiffieHellman _key = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private Stream? _stream;
    private PrivateMessenger? _messenger;
    private FileSender? _fileSender;
    private FileReceiver? _fileReceiver;

    public string? Name { get; private set; }

    public string? Room { get; private set; }

    // Asks for a name, connects, logs in and runs the receive and input loops until either ends; returns the process exit code.
    public async Task<int> RunAsync()
    {
        var (pin, pinError) = Tls.ResolvePin(options.Pin, options.PinFile);
        if (pin is null)
        {
            view.Error(pinError!);
            return 1;
        }

        _messenger = new PrivateMessenger(new KeyStore(_key), SendAsync, view);
        _fileSender = new FileSender(SendAsync, view, options.MaxFileBytes);
        _fileReceiver = new FileReceiver(SendAsync, view, downloadsDirectory ?? Path.Combine(Environment.CurrentDirectory, "downloads"), options.MaxFileBytes);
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
        }
        catch (Exception e) when (e is SocketException or OperationCanceledException or IOException)
        {
            view.Error($"Nelze se připojit k {options.Host}:{options.Port}.");
            return 1;
        }

        try
        {
            using var timeout = new CancellationTokenSource(handshakeTimeout ?? DefaultHandshakeTimeout);
            _stream = await Tls.AuthenticateAsync(tcp.GetStream(), options.Host, pin, timeout.Token);
        }
        catch (PinMismatchException e)
        {
            view.Error(e.Message);
            return 1;
        }
        catch (Exception e) when (e is AuthenticationException or OperationCanceledException or IOException)
        {
            view.Error($"Zabezpečené spojení (TLS) se serverem {options.Host}:{options.Port} se nepodařilo navázat.");
            return 1;
        }

        try
        {
            await SendAsync(Message.Create(MessageType.Hello) with
            {
                Content = name,
                PublicKey = Convert.ToBase64String(_key.PublicKey.ExportSubjectPublicKeyInfo()),
            });
        }
        catch (Exception e) when (e is SocketException or OperationCanceledException or IOException)
        {
            view.Error("Spojení se serverem ztraceno.");
            return 1;
        }

        var reader = new LineReader(_stream);
        if (!await WaitForWelcomeAsync(reader))
        {
            return 1;
        }

        using var sweep = new Timer(_ => SweepFiles(), null, SweepPeriod, SweepPeriod);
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
                    await HandleAsync(message);
                    view.Info("Napiš /help pro seznam příkazů.");
                    return true;
                }

                if (message is not null)
                {
                    await HandleAsync(message);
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
                    await HandleAsync(message);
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
    private async Task HandleAsync(Message message)
    {
        try
        {
            await ApplyAsync(message);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Console.Error.WriteLine($"Zprávu {message.Type} nejde zobrazit: {e.Message}");
        }
    }

    private async Task ApplyAsync(Message message)
    {
        switch (message.Type)
        {
            case MessageType.Welcome:
                Name = message.Content;
                break;
            case MessageType.NickChanged:
                if (string.Equals(message.Content, Name, StringComparison.OrdinalIgnoreCase))
                {
                    Name = message.Target;
                }

                _messenger!.HandleNickChanged(message.Content!, message.Target!);
                break;
            case MessageType.Context:
                Room = message.Target;
                break;
            case MessageType.Error:
                _messenger!.HandleError(message);
                _fileSender!.HandleReply(message);
                break;
            case MessageType.System:
                _fileSender!.HandleReply(message);
                break;
            case MessageType.FileStart or MessageType.FileChunk or MessageType.FileEnd:
                await _fileReceiver!.HandleAsync(message);
                return;
            case MessageType.FileResult:
                await _fileReceiver!.HandleResultAsync(message);
                _fileSender!.HandleResult(message);
                return;
            case MessageType.Key:
                await _messenger!.HandleKeyAsync(message);
                return;
            case MessageType.Private:
                await _messenger!.HandleIncomingAsync(message);
                return;
            case MessageType.Receipt:
                _messenger!.HandleReceipt(message);
                return;
        }

        view.Show(message);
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

            try
            {
                await ExecuteAsync(command);
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
                return false;
            }
        }

        return true;
    }

    private async Task ExecuteAsync(Command command)
    {
        switch (command.Kind)
        {
            case CommandKind.Private:
                await _messenger!.SendAsync(command.Target!, command.Text!);
                return;
            case CommandKind.PrivateWithReceipt:
                await _messenger!.SendAsync(command.Target!, command.Text!, requestReceipt: true);
                return;
            case CommandKind.Fingerprint:
                await _messenger!.ShowFingerprintAsync(command.Target!);
                return;
            case CommandKind.Send:
                await _fileSender!.SendAsync(command.Target!, command.Text!);
                return;
        }

        if (ToMessage(command) is { } message)
        {
            await SendAsync(message);
        }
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
            default:
                return null;
        }
    }

    private async void SweepFiles()
    {
        try
        {
            _fileSender!.Sweep();
            await _fileReceiver!.SweepAsync();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Console.Error.WriteLine($"Kontrola přenosů souborů selhala: {e.Message}");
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