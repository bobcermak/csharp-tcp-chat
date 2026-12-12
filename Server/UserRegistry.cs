using Common;

namespace Server;

internal enum RenameResult
{
    Renamed,
    Taken,
    Unchanged,
    NotRegistered,
}

internal sealed class UserRegistry
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Session> _users = new(StringComparer.OrdinalIgnoreCase);

    public bool TryAdd(string name, Session session, Message? welcome = null)
    {
        lock (_lock)
        {
            if (!_users.TryAdd(name, session))
            {
                return false;
            }

            session.Name = name;
            if (welcome is not null)
            {
                session.Send(welcome);
            }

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

    public (Session Session, string Name)? FindWithName(string name)
    {
        lock (_lock)
        {
            return _users.TryGetValue(name, out var session) ? (session, session.Name!) : null;
        }
    }

    public string[] Names()
    {
        lock (_lock)
        {
            return [.. _users.Keys.Order(StringComparer.OrdinalIgnoreCase)];
        }
    }

    // Renames the session and, on success, announces it to every logged-in user while still holding the lock.
    public RenameResult TryRename(Session session, string newName, Func<string, string, byte[]>? announce = null)
    {
        lock (_lock)
        {
            if (session.Name is not { } oldName || !_users.TryGetValue(oldName, out var self) || self != session)
            {
                return RenameResult.NotRegistered;
            }

            if (string.Equals(oldName, newName, StringComparison.Ordinal))
            {
                return RenameResult.Unchanged;
            }

            if (_users.TryGetValue(newName, out var owner) && owner != session)
            {
                return RenameResult.Taken;
            }

            _users.Remove(oldName);
            _users.Add(newName, session);
            session.Name = newName;
            if (announce is not null)
            {
                var bytes = announce(oldName, newName);
                foreach (var user in _users.Values)
                {
                    user.Send(bytes);
                }
            }

            return RenameResult.Renamed;
        }
    }
}