using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Common;

namespace Tests;

internal sealed class RecordingProxy : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly int _target;
    private readonly CancellationTokenSource _stop = new();
    private readonly List<string> _lines = [];
    private readonly X509Certificate2 _certificate;
    private readonly Task _accept;

    // Terminates TLS on both sides like a server would, so the recorded lines are exactly what the server sees.
    public RecordingProxy(int target, X509Certificate2? certificate = null)
    {
        _target = target;
        _certificate = certificate ?? TestTls.Server;
        _listener.Start();
        _accept = AcceptAsync();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public IReadOnlyList<string> Lines
    {
        get
        {
            lock (_lines)
            {
                return [.. _lines];
            }
        }
    }

    private async Task AcceptAsync()
    {
        try
        {
            using var client = await _listener.AcceptTcpClientAsync(_stop.Token);
            await using var clientTls = await TestTls.AcceptAsync(client.GetStream(), _certificate, _stop.Token);
            using var server = new TcpClient();
            await server.ConnectAsync(IPAddress.Loopback, _target, _stop.Token);
            await using var serverTls = await TestTls.ConnectAsync(server.GetStream(), TestTls.ServerPin, _stop.Token);
            await Task.WhenAny(PumpAsync(clientTls, serverTls), PumpAsync(serverTls, clientTls));
        }
        catch (Exception e) when (e is OperationCanceledException or IOException or SocketException or System.Security.Authentication.AuthenticationException)
        {
        }
    }

    private async Task PumpAsync(Stream from, Stream to)
    {
        var reader = new LineReader(from);
        while (await reader.ReadLineAsync(_stop.Token) is { } line)
        {
            lock (_lines)
            {
                _lines.Add(line);
            }

            await to.WriteAsync(Encoding.UTF8.GetBytes(line + "\n"), _stop.Token);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        await _accept;
    }
}