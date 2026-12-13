using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;

namespace Server;

internal sealed record ServerContext(UserRegistry Users, RoomManager Rooms, Router Router, SessionLimits Limits, int MaxLineBytes, TimeProvider Time, RateLimitSettings Rate);

internal sealed class ChatServer
{
    private readonly TcpListener _listener;
    private readonly ServerContext _context;
    private readonly SslStreamCertificateContext _certificate;

    public ChatServer(ServerOptions options, X509Certificate2 certificate, SessionLimits? limits = null, TimeProvider? time = null)
    {
        _certificate = Tls.CreateContext(certificate);
        _listener = new TcpListener(IPAddress.Any, options.Port);
        var users = new UserRegistry();
        var rooms = new RoomManager(options.HistorySize);
        limits ??= SessionLimits.Default;
        var files = new FileRelay(users, options.MaxFileBytes, time, limits.FileIdleTimeout);
        var router = new Router(new RoomRouter(rooms), new PrivateRelay(users, time), files);
        _context = new ServerContext(users, rooms, router, limits, options.MaxLineBytes, time ?? TimeProvider.System, options.Rate);
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public void Start() => _listener.Start();

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        Start();
        Console.WriteLine($"Server listening on port {Port}.");
        await AcceptClientsAsync(cancellationToken);
    }

    // Accepts connections until cancelled; every client runs in its own task so one failure never reaches the others.
    public async Task AcceptClientsAsync(CancellationToken cancellationToken)
    {
        var sessions = new List<Task>();
        try
        {
            while (true)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync(cancellationToken);
                }
                catch (SocketException e)
                {
                    Console.WriteLine($"Accepting a connection failed: {e.Message}");
                    continue;
                }

                sessions.RemoveAll(task => task.IsCompleted);
                sessions.Add(Task.Run(() => HandleClientAsync(client, cancellationToken), CancellationToken.None));
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _listener.Stop();
            await Task.WhenAll(sessions);
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
    {
        try
        {
            client.NoDelay = true;
            if (_context.Limits.SendBufferSize is { } sendBuffer)
            {
                client.SendBufferSize = sendBuffer;
            }

            var stream = await Tls.AuthenticateAsync(client.GetStream(), _certificate, cancellationToken);
            var session = new Session(stream, _context, client.Client);
            await session.RunAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("TLS handshake timed out, connection closed.");
        }
        catch (AuthenticationException e)
        {
            Console.WriteLine($"TLS handshake failed, connection closed: {e.Message}");
        }
        catch (Exception e)
        {
            Console.WriteLine($"Connection failed: {e.Message}");
        }
        finally
        {
            client.Dispose();
        }
    }
}