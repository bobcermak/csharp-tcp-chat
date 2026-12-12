using Common;

namespace Server;

internal sealed class PrivateRelay
{
    public Task HandleAsync(Session session, Message message)
    {
        session.Send(Message.ErrorText("Soukromé zprávy zatím nejsou k dispozici.", message.Id));
        return Task.CompletedTask;
    }
}