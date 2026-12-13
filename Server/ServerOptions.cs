using Common;

namespace Server;

internal sealed record ServerOptions(int Port, int MaxLineBytes, int HistorySize = ServerOptions.DefaultHistorySize)
{
    public const int DefaultPort = 6464;
    public const int DefaultHistorySize = 50;
    public const int MaxHistorySize = 200;
    public const int MaxRate = 40;
    public const int MaxSeconds = 3600;

    public RateLimitSettings Rate { get; init; } = RateLimitSettings.Default;

    public string CertPath { get; init; } = Tls.DefaultCertPath;

    public long MaxFileBytes { get; init; } = Limits.DefaultMaxFileBytes;

    // Parses "[port] [--cert <path>] [--max-line <bytes>] [--history <count>] [--rate <n>] [--warn-window <s>] [--mute <s>] [--max-file <bytes>]"; throws ArgumentException with a message for the user.
    public static ServerOptions Parse(string[] args)
    {
        int? port = null;
        var maxLine = Limits.DefaultMaxLineBytes;
        var history = DefaultHistorySize;
        var rate = RateLimitSettings.Default;
        var cert = Tls.DefaultCertPath;
        var maxFile = Limits.DefaultMaxFileBytes;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg == "--cert")
            {
                if (i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]))
                {
                    throw new ArgumentException("--cert needs a path to a PFX file.");
                }

                cert = args[++i];
            }
            else if (arg == "--max-line")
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
            else if (arg == "--rate")
            {
                rate = rate with { PerSecond = ReadNumber(args, ref i, arg, MaxRate) };
            }
            else if (arg == "--warn-window")
            {
                rate = rate with { WarnWindow = TimeSpan.FromSeconds(ReadNumber(args, ref i, arg, MaxSeconds)) };
            }
            else if (arg == "--mute")
            {
                rate = rate with { Mute = TimeSpan.FromSeconds(ReadNumber(args, ref i, arg, MaxSeconds)) };
            }
            else if (arg == "--max-file")
            {
                if (i + 1 >= args.Length || !long.TryParse(args[++i], out maxFile) || maxFile is <= 0 or > Limits.MaxMaxFileBytes)
                {
                    throw new ArgumentException($"--max-file needs a number of bytes from 1 to {Limits.MaxMaxFileBytes}.");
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
                throw new ArgumentException($"Invalid argument {arg}. Usage: Server [port] [--cert <path>] [--max-line <bytes>] [--history <count>] [--rate <n>] [--warn-window <s>] [--mute <s>] [--max-file <bytes>]");
            }
        }

        return new ServerOptions(port ?? DefaultPort, maxLine, history) { Rate = rate, CertPath = cert, MaxFileBytes = maxFile };
    }

    private static int ReadNumber(string[] args, ref int i, string name, int max)
    {
        if (i + 1 >= args.Length || !int.TryParse(args[++i], out var value) || value is < 1 || value > max)
        {
            throw new ArgumentException($"{name} needs a number from 1 to {max}.");
        }

        return value;
    }
}