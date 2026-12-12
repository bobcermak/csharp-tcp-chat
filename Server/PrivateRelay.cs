using Common;

namespace Server;

internal sealed class PrivateRelay
{
    public Task HandleAsync(Session session, Message message)
    {
        session.Send(Message.ErrorText("Private messages are not available yet.", message.Id));
        return Task.CompletedTask;
    }
}