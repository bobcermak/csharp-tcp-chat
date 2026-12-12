using Common;

namespace Client;

internal enum CommandKind
{
    None,
    Invalid,
    Chat,
    RoomChat,
    Private,
    PrivateWithReceipt,
    List,
    Nick,
    Join,
    Leave,
    Rooms,
    Send,
    Fingerprint,
    Help,
    Quit,
}

internal sealed record Command(CommandKind Kind, string? Target = null, string? Text = null);

internal static class CommandParser
{
    private static readonly string TooLong = $"Zpráva je delší než {Limits.MaxContentLength} znaků.";

    // Turns one input line into a command; splits only as many arguments as the command needs so message text stays whole.
    public static Command Parse(string? input)
    {
        var line = input?.Trim() ?? "";
        if (line.Length == 0)
        {
            return new Command(CommandKind.None);
        }

        if (line[0] != '/')
        {
            return line.Length > Limits.MaxContentLength ? Invalid(TooLong) : new Command(CommandKind.Chat, Text: line);
        }

        var (name, rest) = Split(line[1..]);
        return name.ToLowerInvariant() switch
        {
            "msg" => Message(rest, receipt: false),
            "msgr" => Message(rest, receipt: true),
            "list" => new Command(CommandKind.List),
            "leave" => new Command(CommandKind.Leave),
            "rooms" => new Command(CommandKind.Rooms),
            "help" => new Command(CommandKind.Help),
            "quit" => new Command(CommandKind.Quit),
            "nick" => Nick(rest),
            "join" => Join(rest),
            "send" => Send(rest),
            "fingerprint" => Fingerprint(rest),
            _ => Invalid($"Neznámý příkaz /{name}. Napiš /help."),
        };
    }

    private static Command Message(string args, bool receipt)
    {
        var usage = receipt ? "Použití: /msgr jméno text" : "Použití: /msg jméno text nebo /msg #místnost text";
        var (target, text) = Split(args);
        if (target.Length == 0 || text.Length == 0)
        {
            return Invalid(usage);
        }

        if (text.Length > Limits.MaxContentLength)
        {
            return Invalid(TooLong);
        }

        if (target.StartsWith('#'))
        {
            if (receipt)
            {
                return Invalid("Potvrzení o přečtení jde jen u soukromé zprávy. " + usage);
            }

            var room = target.ToLowerInvariant();
            return MessageValidator.IsValidRoomName(room) ? new Command(CommandKind.RoomChat, room, text) : InvalidRoom(target);
        }

        return MessageValidator.IsValidUserName(target)
            ? new Command(receipt ? CommandKind.PrivateWithReceipt : CommandKind.Private, target, text)
            : InvalidUser(target);
    }

    private static Command Nick(string args)
    {
        var (name, extra) = Split(args);
        if (name.Length == 0 || extra.Length > 0)
        {
            return Invalid("Použití: /nick nové_jméno");
        }

        return MessageValidator.IsValidUserName(name) ? new Command(CommandKind.Nick, name) : InvalidUser(name);
    }

    private static Command Join(string args)
    {
        var (name, extra) = Split(args);
        if (name.Length == 0 || extra.Length > 0)
        {
            return Invalid("Použití: /join #místnost");
        }

        var room = (name.StartsWith('#') ? name : "#" + name).ToLowerInvariant();
        return MessageValidator.IsValidRoomName(room) ? new Command(CommandKind.Join, room) : InvalidRoom(name);
    }

    private static Command Send(string args)
    {
        var (target, path) = Split(args);
        if (target.Length == 0 || path.Length == 0)
        {
            return Invalid("Použití: /send jméno cesta_k_souboru");
        }

        return MessageValidator.IsValidUserName(target) ? new Command(CommandKind.Send, target, path) : InvalidUser(target);
    }

    private static Command Fingerprint(string args)
    {
        var (target, extra) = Split(args);
        if (target.Length == 0 || extra.Length > 0)
        {
            return Invalid("Použití: /fingerprint jméno");
        }

        return MessageValidator.IsValidUserName(target) ? new Command(CommandKind.Fingerprint, target) : InvalidUser(target);
    }

    private static (string Head, string Tail) Split(string text)
    {
        text = text.TrimStart();
        var space = text.IndexOfAny([' ', '\t']);
        return space < 0 ? (text, "") : (text[..space], text[(space + 1)..].Trim());
    }

    private static Command Invalid(string message) => new(CommandKind.Invalid, Text: message);

    private static Command InvalidUser(string name) =>
        Invalid($"Neplatné jméno {name}: 1 až {Limits.MaxNameLength} znaků, jen písmena bez diakritiky, číslice, _ a -.");

    private static Command InvalidRoom(string name) =>
        Invalid($"Neplatný název místnosti {name}: # a 1 až {Limits.MaxNameLength} znaků, jen malá písmena, číslice a -.");
}