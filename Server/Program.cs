using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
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

X509Certificate2 certificate;
try
{
    certificate = Tls.Prepare(options.CertPath, Tls.PinFileName, Console.Out);
}
catch (Exception e) when (e is CryptographicException or IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine($"Certifikát {options.CertPath} nejde použít: {e.Message}");
    return 1;
}

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stop.Cancel();
};

var server = new ChatServer(options, certificate);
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