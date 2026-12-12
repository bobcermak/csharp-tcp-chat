using Client;

const int DefaultPort = 6464;

var host = args.Length > 0 ? args[0] : "127.0.0.1";
var port = DefaultPort;
if (args.Length > 1 && (!int.TryParse(args[1], out port) || port is <= 0 or > 65535))
{
    Console.Error.WriteLine("Usage: Client [host] [port]");
    return 1;
}

var client = new ChatClient(host, port);
await client.RunAsync();
return 0;