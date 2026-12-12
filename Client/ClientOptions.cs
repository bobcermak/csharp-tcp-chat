using System.Text.RegularExpressions;
using Common;

namespace Client;

internal sealed partial record ClientOptions(string Host, int Port, string? Pin, long MaxFileBytes)
{
    public const string DefaultHost = "127.0.0.1";
    public const int DefaultPort = 6464;
    public const string Usage = "Použití: Client [adresa] [port] [--pin <sha256>] [--max-file <bajty>]";

    [GeneratedRegex(@"\A[0-9a-f]{64}\z")]
    private static partial Regex PinPattern();

    // Parses "[host] [port] [--pin <sha256>] [--max-file <bytes>]"; throws ArgumentException with a message for the user.
    public static ClientOptions Parse(string[] args)
    {
        var positional = new List<string>();
        string? pin = null;
        var maxFile = Limits.DefaultMaxFileBytes;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--pin":
                    pin = i + 1 < args.Length ? args[++i].Replace(":", "").ToLowerInvariant() : null;
                    if (pin is null || !PinPattern().IsMatch(pin))
                    {
                        throw new ArgumentException("--pin potřebuje otisk SHA-256 jako 64 hex znaků.");
                    }

                    break;
                case "--max-file":
                    if (i + 1 >= args.Length || !long.TryParse(args[++i], out maxFile) || maxFile <= 0)
                    {
                        throw new ArgumentException("--max-file potřebuje kladný počet bajtů.");
                    }

                    break;
                default:
                    if (args[i].StartsWith("--", StringComparison.Ordinal) || positional.Count == 2)
                    {
                        throw new ArgumentException($"Neplatný argument {args[i]}. {Usage}");
                    }

                    positional.Add(args[i]);
                    break;
            }
        }

        var port = DefaultPort;
        if (positional.Count > 1 && (!int.TryParse(positional[1], out port) || port is <= 0 or > 65535))
        {
            throw new ArgumentException($"Neplatný port {positional[1]}. {Usage}");
        }

        return new ClientOptions(positional.Count > 0 ? positional[0] : DefaultHost, port, pin, maxFile);
    }
}