using Common;

namespace Server;

internal sealed record ServerOptions(int Port, int MaxLineBytes, int HistorySize = ServerOptions.DefaultHistorySize)
{
    public const int DefaultPort = 6464;
    public const int DefaultHistorySize = 50;
    public const int MaxHistorySize = 200;

    // Parses "[port] [--max-line <bytes>] [--history <count>]"; throws ArgumentException with a message for the user.
    public static ServerOptions Parse(string[] args)
    {
        int? port = null;
        var maxLine = Limits.DefaultMaxLineBytes;
        var history = DefaultHistorySize;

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
            else if (arg == "--history")
            {
                if (i + 1 >= args.Length || !int.TryParse(args[++i], out history) || history is < 0 or > MaxHistorySize)
                {
                    throw new ArgumentException($"--history needs a number of messages from 0 to {MaxHistorySize}.");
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
                throw new ArgumentException($"Invalid argument {arg}. Usage: Server [port] [--max-line <bytes>] [--history <count>]");
            }
        }

        return new ServerOptions(port ?? DefaultPort, maxLine, history);
    }
}