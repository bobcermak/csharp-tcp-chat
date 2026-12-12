using System.Net.Sockets;
using Server;

ServerOptions options;
try
{
    options = ServerOptions.Parse(args);
}
catch (ArgumentException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stop.Cancel();
};

var server = new ChatServer(options);
try
{
    await server.RunAsync(stop.Token);
}
catch (SocketException e)
{
    Console.Error.WriteLine($"Cannot listen on port {options.Port}: {e.Message}");
    return 1;
}

return 0;