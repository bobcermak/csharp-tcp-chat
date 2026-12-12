using System.Text;
using Client;

Console.OutputEncoding = Encoding.UTF8;
if (Console.IsInputRedirected)
{
    Console.InputEncoding = Encoding.UTF8;
}

ClientOptions options;
try
{
    options = ClientOptions.Parse(args);
}
catch (ArgumentException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}

var client = new ChatClient(options, new ConsoleView(), Console.In);
return await client.RunAsync();