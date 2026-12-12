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
                if (users.FindWithName(message.Target!) is ({ PublicKey: { } key }, var name))
                {
                    session.Send(Message.Create(MessageType.Key) with { Content = name, PublicKey = key, RefId = message.Id });
                }
                else
                {
                    NotConnected(session, message);
                }

                break;
            case MessageType.Private:
                if (users.FindWithName(message.Target!) is (var recipient, var recipientName))
                {
                    recipient.Send(new Message
                    {
                        Type = MessageType.Private,
                        Id = message.Id,
                        Sender = session.Name,
                        Target = recipientName,
                        Nonce = message.Nonce,
                        Ciphertext = message.Ciphertext,
                        Tag = message.Tag,
                        RequestReceipt = message.RequestReceipt,
                    });
                }
                else
                {
                    NotConnected(session, message);
                }

                break;
            case MessageType.Receipt:
                session.Send(Message.ErrorText("Potvrzení o přečtení zatím není k dispozici.", message.Id));
                break;
        }

        return Task.CompletedTask;
    }

    private static void NotConnected(Session session, Message message) =>
        session.Send(Message.ErrorText($"Uživatel {message.Target} není připojen.", message.Id));
}