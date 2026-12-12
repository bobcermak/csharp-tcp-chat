using System.Net;
using System.Net.Sockets;

namespace Server;

internal sealed class ChatServer(ServerOptions options)
{
    private readonly TcpListener _listener = new(IPAddress.Any, options.Port);

    public Router Router { get; } = new();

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
            var session = new Session(client.GetStream(), options.MaxLineBytes, Router, client.Client);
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