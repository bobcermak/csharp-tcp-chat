using System.Net;
using System.Net.Sockets;
using System.Text;

// Usage: Spy [listenPort] [serverHost] [serverPort]; clients connect to listenPort, everything passing through is printed.
var listenPort = args.Length > 0 ? int.Parse(args[0]) : 6465;
var serverHost = args.Length > 1 ? args[1] : "127.0.0.1";
var serverPort = args.Length > 2 ? int.Parse(args[2]) : 6464;
Console.OutputEncoding = Encoding.UTF8;

var listener = new TcpListener(IPAddress.Loopback, listenPort);
listener.Start();
Console.WriteLine($"Špion poslouchá na portu {listenPort} a přeposílá na {serverHost}:{serverPort}. Klienty připoj na port {listenPort}.");
var printLock = new object();
var connection = 0;

while (true)
{
    var client = await listener.AcceptTcpClientAsync();
    var id = ++connection;
    _ = Task.Run(() => RelayAsync(client, id));
}

async Task RelayAsync(TcpClient client, int id)
{
    using var c = client;
    using var server = new TcpClient();
    try
    {
        await server.ConnectAsync(serverHost, serverPort);
    }
    catch (SocketException e)
    {
        Print($"#{id}", ConsoleColor.Red, $"server {serverHost}:{serverPort} není dostupný: {e.Message}");
        return;
    }

    await Task.WhenAny(
        PumpAsync(c.GetStream(), server.GetStream(), $"#{id} klient -> server", ConsoleColor.Cyan),
        PumpAsync(server.GetStream(), c.GetStream(), $"#{id} server -> klient", ConsoleColor.Yellow));
}

// Copies bytes unchanged in one direction and prints every block it has seen.
async Task PumpAsync(NetworkStream from, NetworkStream to, string label, ConsoleColor color)
{
    var buffer = new byte[64 * 1024];
    try
    {
        int read;
        while ((read = await from.ReadAsync(buffer)) > 0)
        {
            await to.WriteAsync(buffer.AsMemory(0, read));
            Print(label, color, Describe(buffer.AsSpan(0, read)));
        }

        to.Socket.Shutdown(SocketShutdown.Send);
    }
    catch (Exception e) when (e is IOException or SocketException or ObjectDisposedException)
    {
    }
}

// Shows readable text as it is and anything else (TLS) as its size and first bytes in hex, so it cannot break the terminal.
string Describe(ReadOnlySpan<byte> data)
{
    const int previewBytes = 24;
    var text = Encoding.UTF8.GetString(data).TrimEnd('\r', '\n');
    if (!text.Any(c => c == '�' || (char.IsControl(c) && c is not ('\r' or '\n' or '\t'))))
    {
        return text;
    }

    var preview = Convert.ToHexString(data[..Math.Min(previewBytes, data.Length)]);
    return $"[nečitelná data, {data.Length} B] {preview}{(data.Length > previewBytes ? "..." : "")}";
}

void Print(string label, ConsoleColor color, string line)
{
    lock (printLock)
    {
        Console.ForegroundColor = color;
        Console.Write($"{DateTime.Now:HH:mm:ss.fff} {label}: ");
        Console.ResetColor();
        Console.WriteLine(line);
    }
}