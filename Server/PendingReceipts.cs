namespace Server;

// Remembers which private messages asked for a read receipt, so only their real recipient can confirm them, once and in time.
internal sealed class PendingReceipts(TimeProvider time)
{
    public const int MaxPerSender = 100;
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);

    private readonly Lock _lock = new();
    private readonly LinkedList<Entry> _byAge = new();
    private readonly Dictionary<string, Entry> _byId = [];
    private readonly Dictionary<Session, LinkedList<Entry>> _bySender = [];

    public void Add(string messageId, Session sender, Session recipient)
    {
        lock (_lock)
        {
            RemoveExpired();
            if (_byId.ContainsKey(messageId))
            {
                return;
            }

            if (!_bySender.TryGetValue(sender, out var own))
            {
                own = new LinkedList<Entry>();
                _bySender[sender] = own;
            }

            if (own.Count >= MaxPerSender)
            {
                Remove(own.First!.Value);
            }

            var entry = new Entry(messageId, sender, recipient, time.GetUtcNow() + Lifetime);
            entry.AgeNode = _byAge.AddLast(entry);
            entry.SenderNode = own.AddLast(entry);
            _byId[messageId] = entry;
        }
    }

    // Returns the session that sent the message when the receipt comes from its recipient; the entry is used up.
    public Session? TryConsume(string messageId, Session from)
    {
        lock (_lock)
        {
            RemoveExpired();
            if (!_byId.TryGetValue(messageId, out var entry) || entry.Recipient != from)
            {
                return null;
            }

            Remove(entry);
            return entry.Sender;
        }
    }

    public void Forget(Session session)
    {
        lock (_lock)
        {
            foreach (var entry in _byAge.Where(e => e.Sender == session || e.Recipient == session).ToArray())
            {
                Remove(entry);
            }
        }
    }

    private void RemoveExpired()
    {
        var now = time.GetUtcNow();
        while (_byAge.First is { Value: var oldest } && oldest.Expires <= now)
        {
            Remove(oldest);
        }
    }

    private void Remove(Entry entry)
    {
        _byId.Remove(entry.Id);
        _byAge.Remove(entry.AgeNode!);
        var own = _bySender[entry.Sender];
        own.Remove(entry.SenderNode!);
        if (own.Count == 0)
        {
            _bySender.Remove(entry.Sender);
        }
    }

    private sealed record Entry(string Id, Session Sender, Session Recipient, DateTimeOffset Expires)
    {
        public LinkedListNode<Entry>? AgeNode { get; set; }

        public LinkedListNode<Entry>? SenderNode { get; set; }
    }
}