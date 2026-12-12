namespace Server;

internal sealed class Room(string name, int historySize = 0)
{
    public string Name { get; } = name;

    public bool IsPublic => Name.Length == 0;

    public HashSet<Session> Members { get; } = [];

    public History History { get; } = new(historySize);
}