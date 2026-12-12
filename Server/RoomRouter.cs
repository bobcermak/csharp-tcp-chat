using Common;

namespace Server;

internal sealed class RoomRouter(RoomManager rooms)
{
    public Task HandleAsync(Session session, Message message)
    {
        if (message.Type == MessageType.Chat)
        {
            if (!rooms.Broadcast(session, message))
            {
                session.Send(Message.ErrorText($"Nejsi v místnosti {message.Target}.", message.Id));
            }
        }
        else
        {
            session.Send(Message.ErrorText("Místnosti zatím nejsou k dispozici.", message.Id));
        }

        return Task.CompletedTask;
    }
}