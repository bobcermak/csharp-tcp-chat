using System.Collections.Concurrent;

namespace Tests;

internal sealed class ScriptedInput : TextReader
{
    private readonly BlockingCollection<string> _lines = [];

    public void Add(string line) => _lines.Add(line);

    public override string? ReadLine() => _lines.TryTake(out var line, TimeSpan.FromSeconds(10)) ? line : null;
}

internal sealed class SafeWriter : StringWriter
{
    private readonly Lock _lock = new();

    public override void Write(string? value)
    {
        lock (_lock)
        {
            base.Write(value);
        }
    }

    public override void WriteLine(string? value)
    {
        lock (_lock)
        {
            base.WriteLine(value);
        }
    }

    public override string ToString()
    {
        lock (_lock)
        {
            return base.ToString();
        }
    }

    public async Task WaitForAsync(string text, double seconds = 5)
    {
        for (var i = 0; i < seconds * 20 && !ToString().Contains(text); i++)
        {
            await Task.Delay(50);
        }

        Assert.Contains(text, ToString());
    }
}