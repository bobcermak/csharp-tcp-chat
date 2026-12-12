using Common;

namespace Server;

internal enum JoinResult
{
    Joined,
    AlreadyThere,
    NotLoggedIn,
}

internal sealed class RoomManager(int historySize = ServerOptions.DefaultHistorySize)
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Room> _rooms = [];

    public Room Public { get; } = new(string.Empty, historySize);

    public void EnterPublic(Session session)
    {
        lock (_lock)
        {
            EnterLocked(session, Public, afterLogin: true);
        }
    }

    public void Exit(Session session, bool disconnected)
    {
        lock (_lock)
        {
            ExitLocked(session, disconnected);
        }
    }

    // Moves the session from its current room into the named one, creating the room when it does not exist yet.
    public JoinResult Join(Session session, string name)
    {
        lock (_lock)
        {
            if (session.Room is not { } current)
            {
                return JoinResult.NotLoggedIn;
            }

            if (current.Name == name)
            {
                return JoinResult.AlreadyThere;
            }

            ExitLocked(session, disconnected: false);
            if (!_rooms.TryGetValue(name, out var room))
            {
                room = new Room(name, historySize);
                _rooms.Add(name, room);
            }

            EnterLocked(session, room, afterLogin: false);
            return JoinResult.Joined;
        }
    }

    public bool Leave(Session session)
    {
        lock (_lock)
        {
            if (session.Room is not { IsPublic: false })
            {
                return false;
            }

            ExitLocked(session, disconnected: false);
            EnterLocked(session, Public, afterLogin: false);
            return true;
        }
    }

    public string[] List()
    {
        lock (_lock)
        {
            return [.. _rooms.Values.OrderBy(r => r.Name, StringComparer.Ordinal).Select(r => $"{r.Name} ({r.Members.Count})")];
        }
    }

    public bool Broadcast(Session sender, Message chat)
    {
        lock (_lock)
        {
            if (sender.Room is not { } room || (chat.Target is not null && chat.Target != room.Name))
            {
                return false;
            }

            var delivered = new Message
            {
                Type = MessageType.Chat,
                Id = chat.Id,
                Sender = sender.Name,
                Target = room.IsPublic ? null : room.Name,
                Content = chat.Content,
            };
            room.History.Add(delivered);
            SendToMembers(room, delivered, except: null);
            return true;
        }
    }

    // Adds the member, sends it the new context and the room history, then announces the arrival to the others.
    private static void EnterLocked(Session session, Room room, bool afterLogin)
    {
        room.Members.Add(session);
        session.Room = room;
        session.Send(Message.Create(MessageType.Context) with { Target = room.IsPublic ? null : room.Name });
        foreach (var message in room.History.ToArray())
        {
            session.Send(message with { History = true });
        }

        var text = afterLogin ? $"{session.Name} se připojil/a." : $"{session.Name} přišel/přišla.";
        SendToMembers(room, Message.SystemText(text), except: session);
    }

    private void ExitLocked(Session session, bool disconnected)
    {
        if (session.Room is not { } room)
        {
            return;
        }

        room.Members.Remove(session);
        session.Room = null;
        if (!room.IsPublic && room.Members.Count == 0)
        {
            _rooms.Remove(room.Name);
            return;
        }

        var text = disconnected ? $"{session.Name} se odpojil/a." : $"{session.Name} odešel/odešla.";
        SendToMembers(room, Message.SystemText(text), except: null);
    }

    private static void SendToMembers(Room room, Message message, Session? except)
    {
        var bytes = Session.Encode(message);
        foreach (var member in room.Members)
        {
            if (member != except)
            {
                member.Send(bytes);
            }
        }
    }
}