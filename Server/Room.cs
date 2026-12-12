namespace Server;

internal sealed class Room(string name)
{
    public string Name { get; } = name;

    public bool IsPublic => Name.Length == 0;

    public HashSet<Session> Members { get; } = [];
}