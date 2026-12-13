using Common;

namespace Server;

internal sealed class Router(RoomRouter rooms, PrivateRelay privates, FileRelay files)
{
    public Task RouteAsync(Session session, Message message) => message.Type switch
    {
        MessageType.List => session.HandleListAsync(message),
        MessageType.Nick => session.HandleNickAsync(message),
        MessageType.Chat or MessageType.Join or MessageType.Leave or MessageType.Rooms => rooms.HandleAsync(session, message),
        MessageType.Private or MessageType.Receipt or MessageType.KeyRequest => privates.HandleAsync(session, message),
        MessageType.FileStart or MessageType.FileChunk or MessageType.FileEnd or MessageType.FileResult => files.HandleAsync(session, message),
        _ => Reject(session, message),
    };

    public void Disconnected(Session session)
    {
        privates.Disconnected(session);
        files.Disconnected(session);
    }

    private static Task Reject(Session session, Message message)
    {
        var text = message.Type == MessageType.Hello ? "Už jsi přihlášen/a." : $"Zprávu typu {message.Type} klient posílat nemůže.";
        session.Send(Message.ErrorText(text, message.Id));
        return Task.CompletedTask;
    }
}