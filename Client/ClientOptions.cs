using Common;

namespace Client;

internal sealed record ClientOptions(string Host, int Port, string? Pin, long MaxFileBytes, string PinFile = Tls.DefaultPinFile)
{
    public const string DefaultHost = "127.0.0.1";
    public const int DefaultPort = 6464;
    public const string Usage = "Použití: Client [adresa] [port] [--pin <sha256>] [--max-file <bajty>]";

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
                    pin = i + 1 < args.Length ? Tls.NormalizePin(args[++i]) : null;
                    if (pin is null)
                    {
                        throw new ArgumentException("--pin potřebuje otisk SHA-256 jako 64 hex znaků.");
                    }

                    break;
                case "--max-file":
                    if (i + 1 >= args.Length || !long.TryParse(args[++i], out maxFile) || maxFile is <= 0 or > Limits.MaxMaxFileBytes)
                    {
                        throw new ArgumentException($"--max-file potřebuje počet bajtů od 1 do {Limits.MaxMaxFileBytes}.");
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