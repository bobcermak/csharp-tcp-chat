using Common;

namespace Server;

internal sealed class FileRelay
{
    public Task HandleAsync(Session session, Message message)
    {
        session.Send(Message.ErrorText("File transfer is not available yet.", message.Id));
        return Task.CompletedTask;
    }
}