using System.Globalization;
using System.Text;

namespace Client.Files;

internal static class SafeFileName
{
    public const int MaxLength = 200;
    private const string Fallback = "file";
    private const string WindowsInvalid = "<>:\"/\\|?*";
    private const int MaxExtensionLength = 20;

    private static readonly HashSet<string> Reserved = new(
        [
            "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$",
            .. "0123456789¹²³".SelectMany(digit => new[] { $"COM{digit}", $"LPT{digit}" }),
        ],
        StringComparer.OrdinalIgnoreCase);

    // Turns a name from another user into a plain file name that is valid on Windows and cannot point outside the target folder.
    public static string Clean(string? name)
    {
        var raw = name ?? "";
        raw = raw[(raw.LastIndexOfAny(['/', '\\']) + 1)..];

        var clean = new StringBuilder(raw.Length);
        foreach (var rune in raw.EnumerateRunes())
        {
            if (!IsUnsafe(rune))
            {
                clean.Append(rune.ToString());
            }
        }

        var result = clean.ToString().TrimStart(' ').TrimEnd('.', ' ');
        if (result.Length == 0)
        {
            return Fallback;
        }

        result = Shorten(result);
        var stem = result.Split('.')[0].TrimEnd(' ');
        return Reserved.Contains(stem) ? "_" + result : result;
    }

    private static bool IsUnsafe(Rune rune) =>
        (rune.IsAscii && WindowsInvalid.Contains((char)rune.Value))
        || Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format
            or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;

    private static string Shorten(string name)
    {
        if (name.Length <= MaxLength)
        {
            return name;
        }

        var extension = Path.GetExtension(name);
        if (extension.Length > MaxExtensionLength)
        {
            extension = "";
        }

        var stem = name[..^extension.Length];
        var keep = MaxLength - extension.Length;
        if (char.IsHighSurrogate(stem[keep - 1]))
        {
            keep--;
        }

        return stem[..keep].TrimEnd('.', ' ') + extension;
    }
}