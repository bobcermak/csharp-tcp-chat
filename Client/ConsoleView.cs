using System.Globalization;
using System.Text;
using Common;

namespace Client;

internal enum Tone
{
    Normal,
    System,
    Error,
    Private,
    History,
}

internal sealed record OutputLine(string Text, Tone Tone);

internal sealed class ConsoleView(TextWriter? output = null)
{
    public const string HelpText = """
        Příkazy:
          text                     zpráva do aktuálního kontextu (veřejný chat nebo místnost)
          /msg jméno text          soukromá zpráva
          /msgr jméno text         soukromá zpráva s potvrzením o přečtení
          /msg #místnost text      zpráva do místnosti, ve které jsi
          /list                    připojení uživatelé
          /nick nové_jméno         změna jména
          /join #místnost          vstup do místnosti (vznikne, když neexistuje)
          /leave                   návrat do veřejného chatu
          /rooms                   seznam místností
          /send jméno cesta        poslání malého souboru (limit nastaví --max-file)
          /fingerprint jméno       otisky klíčů pro ověření mimo chat
          /help                    tato nápověda
          /quit                    ukončení klienta
        """;

    private readonly Lock _lock = new();

    // Removes characters that could fake output or move the cursor: C0/C1 controls (ESC, CR, LF), bidi and zero-width marks, line separators.
    public static string Sanitize(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }

        var clean = new StringBuilder(text.Length);
        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.Control or UnicodeCategory.Format
                or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator))
            {
                clean.Append(rune.ToString());
            }
        }

        return clean.ToString();
    }

    public static OutputLine? Format(Message message)
    {
        var line = message.Type switch
        {
            MessageType.Chat => new OutputLine(
                $"{(message.Target is null ? "" : $"[{message.Target}] ")}{message.Sender}: {message.Content}",
                message.History ? Tone.History : Tone.Normal),
            MessageType.System => new OutputLine(message.Content!, Tone.System),
            MessageType.Error => new OutputLine(message.Content!, Tone.Error),
            MessageType.Welcome => new OutputLine($"Přihlášen/a jako {message.Content}.", Tone.System),
            MessageType.List => new OutputLine($"Připojení uživatelé: {string.Join(", ", message.Items ?? [])}", Tone.System),
            MessageType.Rooms => new OutputLine(
                message.Items is { Length: > 0 } rooms ? $"Místnosti: {string.Join(", ", rooms)}" : "Žádné místnosti.",
                Tone.System),
            MessageType.NickChanged => new OutputLine($"{message.Content} je nyní {message.Target}.", Tone.System),
            MessageType.Context => new OutputLine(
                message.Target is null ? "Jsi ve veřejném chatu." : $"Jsi v místnosti {message.Target}.",
                Tone.System),
            _ => null,
        };
        return line is null ? null : line with { Text = Sanitize(line.Text) };
    }

    public static OutputLine FormatPrivate(string sender, string text) => new(Sanitize($"{sender} (soukromě): {text}"), Tone.Private);

    public void Show(Message message)
    {
        if (Format(message) is { } line)
        {
            Write(line);
        }
    }

    public void Info(string text) => Write(new OutputLine(Sanitize(text), Tone.System));

    public void Error(string text) => Write(new OutputLine(Sanitize(text), Tone.Error));

    public void Help() => Write(new OutputLine(HelpText, Tone.Normal));

    public void Prompt(string text)
    {
        lock (_lock)
        {
            (output ?? Console.Out).Write(text);
        }
    }

    public void Write(OutputLine line)
    {
        lock (_lock)
        {
            if (output is not null)
            {
                output.WriteLine(line.Text);
                return;
            }

            Console.ForegroundColor = line.Tone switch
            {
                Tone.System => ConsoleColor.Yellow,
                Tone.Error => ConsoleColor.Red,
                Tone.Private => ConsoleColor.Magenta,
                Tone.History => ConsoleColor.DarkGray,
                _ => Console.ForegroundColor,
            };
            Console.WriteLine(line.Text);
            Console.ResetColor();
        }
    }
}