using Common;

namespace Server;

internal sealed class PrivateRelay(UserRegistry users)
{
    // Answers key requests and forwards private messages unchanged; the encrypted fields are never read, stored or logged.
    public Task HandleAsync(Session session, Message message)
    {
        switch (message.Type)
        {
            case MessageType.KeyRequest:
                if (users.Find(message.Target!) is { Name: { } name, PublicKey: { } key })
                {
                    session.Send(Message.Create(MessageType.Key) with { Content = name, PublicKey = key, RefId = message.Id });
                }
                else
                {
                    NotConnected(session, message);
                }

                break;
            case MessageType.Private:
                if (users.Find(message.Target!) is { Name: { } recipientName } recipient)
                {
                    recipient.Send(message with { Target = recipientName });
                }
                else
                {
                    NotConnected(session, message);
                }

                break;
        }

        return Task.CompletedTask;
    }

    private static void NotConnected(Session session, Message message) =>
        session.Send(Message.ErrorText($"Uživatel {message.Target} není připojen.", message.Id));
}