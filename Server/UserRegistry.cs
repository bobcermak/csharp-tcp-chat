namespace Server;

internal sealed class UserRegistry
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Session> _users = new(StringComparer.OrdinalIgnoreCase);

    public bool TryAdd(string name, Session session)
    {
        lock (_lock)
        {
            if (!_users.TryAdd(name, session))
            {
                return false;
            }

            session.Name = name;
            return true;
        }
    }

    public void Remove(Session session)
    {
        lock (_lock)
        {
            if (session.Name is { } name && _users.TryGetValue(name, out var registered) && registered == session)
            {
                _users.Remove(name);
            }
        }
    }

    public Session? Find(string name)
    {
        lock (_lock)
        {
            return _users.GetValueOrDefault(name);
        }
    }

    public string[] Names()
    {
        lock (_lock)
        {
            return [.. _users.Keys.Order(StringComparer.OrdinalIgnoreCase)];
        }
    }
}