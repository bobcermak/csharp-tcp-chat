using Common;

namespace Server;

internal sealed class PrivateRelay(UserRegistry users, TimeProvider? time = null)
{
    private readonly PendingReceipts _receipts = new(time ?? TimeProvider.System);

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
                    if (message.RequestReceipt)
                    {
                        _receipts.Add(message.Id!, session, recipient);
                    }
                }
                else
                {
                    NotConnected(session, message);
                }

                break;
            case MessageType.Receipt:
                if (_receipts.TryConsume(message.RefId!, session) is { } original)
                {
                    original.Send(new Message
                    {
                        Type = MessageType.Receipt,
                        Id = message.Id,
                        Sender = session.Name,
                        Target = original.Name,
                        RefId = message.RefId,
                    });
                }

                break;
        }

        return Task.CompletedTask;
    }

    public void Disconnected(Session session) => _receipts.Forget(session);

    private static void NotConnected(Session session, Message message) =>
        session.Send(Message.ErrorText($"Uživatel {message.Target} není připojen.", message.Id));
}