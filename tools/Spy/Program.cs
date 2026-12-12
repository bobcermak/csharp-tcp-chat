using System.Net;
using System.Net.Sockets;
using System.Text;

// Usage: Spy [listenPort] [serverHost] [serverPort]; clients connect to listenPort, every line passing through is printed.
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

// Copies bytes unchanged in one direction and prints every complete line it has seen.
async Task PumpAsync(NetworkStream from, NetworkStream to, string label, ConsoleColor color)
{
    var pending = new List<byte>();
    var buffer = new byte[64 * 1024];
    try
    {
        int read;
        while ((read = await from.ReadAsync(buffer)) > 0)
        {
            await to.WriteAsync(buffer.AsMemory(0, read));
            for (var i = 0; i < read; i++)
            {
                if (buffer[i] == (byte)'\n')
                {
                    Print(label, color, Encoding.UTF8.GetString(pending.ToArray()));
                    pending.Clear();
                }
                else
                {
                    pending.Add(buffer[i]);
                }
            }
        }

        to.Socket.Shutdown(SocketShutdown.Send);
    }
    catch (Exception e) when (e is IOException or SocketException or ObjectDisposedException)
    {
    }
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