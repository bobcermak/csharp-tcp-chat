using Common;

namespace Server;

internal sealed class FileRelay
{
    public Task HandleAsync(Session session, Message message)
    {
        session.Send(Message.ErrorText("Přenos souborů zatím není k dispozici.", message.Id));
        return Task.CompletedTask;
    }
}