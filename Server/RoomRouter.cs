using Common;

namespace Server;

internal sealed class RoomRouter
{
    public Task HandleAsync(Session session, Message message)
    {
        session.Send(Message.ErrorText("Rooms are not available yet.", message.Id));
        return Task.CompletedTask;
    }
}