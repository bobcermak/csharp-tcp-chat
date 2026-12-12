using Common;

namespace Server;

internal sealed class RoomManager
{
    private readonly Lock _lock = new();

    public Room Public { get; } = new(string.Empty);

    public void EnterPublic(Session session) => Enter(session, Public, afterLogin: true);

    // Adds the session to the room, tells it its new context and announces the arrival to the other members, all under one lock.
    public void Enter(Session session, Room room, bool afterLogin)
    {
        lock (_lock)
        {
            room.Members.Add(session);
            session.Room = room;
            session.Send(Message.Create(MessageType.Context) with { Target = room.IsPublic ? null : room.Name });
            var text = afterLogin ? $"{session.Name} se připojil/a." : $"{session.Name} přišel/přišla.";
            SendToMembers(room, Message.SystemText(text), except: session);
        }
    }

    public void Exit(Session session, bool disconnected)
    {
        lock (_lock)
        {
            if (session.Room is not { } room)
            {
                return;
            }

            room.Members.Remove(session);
            session.Room = null;
            var text = disconnected ? $"{session.Name} se odpojil/a." : $"{session.Name} odešel/odešla.";
            SendToMembers(room, Message.SystemText(text), except: null);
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

            SendToMembers(room, chat with { Target = room.IsPublic ? null : room.Name }, except: null);
            return true;
        }
    }

    private static void SendToMembers(Room room, Message message, Session? except)
    {
        var bytes = Session.Encode(message);
        foreach (var member in room.Members.ToArray())
        {
            if (member != except)
            {
                member.Send(bytes);
            }
        }
    }
}