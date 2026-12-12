using Common;

namespace Server;

internal sealed record ServerOptions(int Port, int MaxLineBytes)
{
    public const int DefaultPort = 6464;

    // Parses "[port] [--max-line <bytes>]"; throws ArgumentException with a message for the user.
    public static ServerOptions Parse(string[] args)
    {
        int? port = null;
        var maxLine = Limits.DefaultMaxLineBytes;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg == "--max-line")
            {
                if (i + 1 >= args.Length || !int.TryParse(args[++i], out maxLine)
                    || maxLine is < Limits.MinMaxLineBytes or > Limits.MaxMaxLineBytes)
                {
                    throw new ArgumentException($"--max-line needs a number of bytes from {Limits.MinMaxLineBytes} to {Limits.MaxMaxLineBytes}.");
                }
            }
            else if (arg.StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"Unknown option {arg}.");
            }
            else if (port is null && int.TryParse(arg, out var value) && value is > 0 and <= 65535)
            {
                port = value;
            }
            else
            {
                throw new ArgumentException($"Invalid argument {arg}. Usage: Server [port] [--max-line <bytes>]");
            }
        }

        return new ServerOptions(port ?? DefaultPort, maxLine);
    }
}