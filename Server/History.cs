using Common;

namespace Server;

internal sealed class History(int capacity)
{
    private readonly Queue<Message> _messages = new();

    public void Add(Message message)
    {
        if (capacity == 0)
        {
            return;
        }

        if (_messages.Count == capacity)
        {
            _messages.Dequeue();
        }

        _messages.Enqueue(message);
    }

    public Message[] ToArray() => [.. _messages];
}