using System.Net;
using System.Net.Sockets;

namespace Server;

internal sealed record ServerContext(UserRegistry Users, RoomManager Rooms, Router Router, SessionLimits Limits, int MaxLineBytes, TimeProvider Time, RateLimitSettings Rate);

internal sealed class ChatServer
{
    private readonly TcpListener _listener;
    private readonly ServerContext _context;

    public ChatServer(ServerOptions options, SessionLimits? limits = null, TimeProvider? time = null)
    {
        _listener = new TcpListener(IPAddress.Any, options.Port);
        var users = new UserRegistry();
        var rooms = new RoomManager(options.HistorySize);
        var router = new Router(new RoomRouter(rooms), new PrivateRelay(users, time), new FileRelay());
        _context = new ServerContext(users, rooms, router, limits ?? SessionLimits.Default, options.MaxLineBytes, time ?? TimeProvider.System, options.Rate);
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

            var session = new Session(client.GetStream(), _context, client.Client);
            await session.RunAsync(cancellationToken);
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