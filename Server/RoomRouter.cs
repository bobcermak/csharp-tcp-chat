using Common;

namespace Server;

internal sealed class RoomRouter(RoomManager rooms)
{
    public Task HandleAsync(Session session, Message message)
    {
        switch (message.Type)
        {
            case MessageType.Chat:
                if (!rooms.Broadcast(session, message))
                {
                    session.Send(Message.ErrorText($"Nejsi v místnosti {message.Target}.", message.Id));
                }

                break;
            case MessageType.Join:
                switch (rooms.Join(session, message.Target!))
                {
                    case JoinResult.AlreadyThere:
                        session.Send(Message.SystemText($"Už jsi v místnosti {message.Target}.") with { RefId = message.Id });
                        break;
                    case JoinResult.NotLoggedIn:
                        session.Send(Message.ErrorText("Nejsi přihlášen/a.", message.Id));
                        break;
                }

                break;
            case MessageType.Leave:
                if (!rooms.Leave(session))
                {
                    session.Send(Message.ErrorText("Nejsi v žádné místnosti, jsi ve veřejném chatu.", message.Id));
                }

                break;
            case MessageType.Rooms:
                session.Send(Message.Create(MessageType.Rooms) with { Items = rooms.List() });
                break;
        }

        return Task.CompletedTask;
    }
}