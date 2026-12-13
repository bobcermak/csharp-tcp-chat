using Common;

namespace Server;

internal sealed class FileRelay(UserRegistry users, long maxFileBytes, TimeProvider? time = null, TimeSpan? idleTimeout = null)
{
    public static readonly TimeSpan DefaultIdleTimeout = TimeSpan.FromSeconds(30);

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly TimeSpan _idleTimeout = idleTimeout ?? DefaultIdleTimeout;
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Transfer> _transfers = [];
    private ITimer? _sweepTimer;

    // Checks and forwards file messages between sender and recipient; only metadata and byte counts are kept, never the content.
    public Task HandleAsync(Session session, Message message)
    {
        switch (message.Type)
        {
            case MessageType.FileStart:
                Start(session, message);
                break;
            case MessageType.FileChunk or MessageType.FileEnd:
                Forward(session, message);
                break;
            case MessageType.FileResult:
                Finish(session, message);
                break;
        }

        return Task.CompletedTask;
    }

    public void Disconnected(Session session)
    {
        lock (_lock)
        {
            foreach (var transfer in _transfers.Values.Where(t => t.Sender == session || t.Recipient == session).ToArray())
            {
                Cancel(transfer, transfer.Sender == session ? "Odesílatel se odpojil." : "Příjemce se odpojil.");
            }
        }
    }

    // Cancels transfers that had no activity for the idle timeout; runs from a timer that exists only while transfers do.
    public void Sweep()
    {
        lock (_lock)
        {
            var now = _time.GetUtcNow();
            foreach (var transfer in _transfers.Values.Where(t => now - t.LastActivity >= _idleTimeout).ToArray())
            {
                Cancel(transfer, $"Přenos vypršel ({_idleTimeout.TotalSeconds:0.#} s bez aktivity).");
            }

            if (_transfers.Count == 0)
            {
                _sweepTimer?.Dispose();
                _sweepTimer = null;
            }
        }
    }

    // Registers the transfer before re-checking the recipient, so a recipient closing meanwhile is either seen here or cancelled by Disconnected.
    private void Start(Session session, Message message)
    {
        if (users.FindWithName(message.Target!) is not (var recipient, var recipientName))
        {
            Reject(session, message, $"Uživatel {message.Target} není připojen.");
            return;
        }

        if (message.FileSize > maxFileBytes)
        {
            Reject(session, message, $"Soubor má {message.FileSize} B, server povoluje nejvýš {maxFileBytes} B.");
            return;
        }

        lock (_lock)
        {
            if (_transfers.Values.Any(t => t.Sender == session))
            {
                Reject(session, message, "Už posíláš jiný soubor, počkej na jeho dokončení.");
                return;
            }

            if (_transfers.ContainsKey(message.FileId!))
            {
                Reject(session, message, "Přenos s tímto fileId už probíhá.");
                return;
            }

            var transfer = new Transfer(message.FileId!, session, recipient, message.FileSize!.Value) { LastActivity = _time.GetUtcNow() };
            _transfers[transfer.FileId] = transfer;
            if (recipient.State != SessionState.LoggedIn)
            {
                Cancel(transfer, "Příjemce se odpojil.");
                return;
            }

            var period = TimeSpan.FromTicks(Math.Min(TimeSpan.FromSeconds(1).Ticks, _idleTimeout.Ticks / 2));
            _sweepTimer ??= _time.CreateTimer(static relay => ((FileRelay)relay!).Sweep(), this, period, period);
            recipient.Send(message with { Target = recipientName });
        }
    }

    private void Forward(Session session, Message message)
    {
        lock (_lock)
        {
            if (!_transfers.TryGetValue(message.FileId!, out var transfer) || transfer.Sender != session)
            {
                return;
            }

            if (message.Type == MessageType.FileChunk)
            {
                transfer.ReceivedBytes += DecodedLength(message.Data!);
                if (transfer.ReceivedBytes > transfer.Size)
                {
                    Cancel(transfer, "Odesílatel poslal víc dat, než ohlásil.");
                    return;
                }
            }

            transfer.LastActivity = _time.GetUtcNow();
            transfer.Recipient.Send(message);
        }
    }

    private void Finish(Session session, Message message)
    {
        lock (_lock)
        {
            if (!_transfers.TryGetValue(message.FileId!, out var transfer) || transfer.Recipient != session)
            {
                return;
            }

            _transfers.Remove(transfer.FileId);
            transfer.Sender.Send(message with { Target = transfer.Sender.Name });
        }
    }

    private void Cancel(Transfer transfer, string reason)
    {
        _transfers.Remove(transfer.FileId);
        var result = Session.Encode(Message.Create(MessageType.FileResult) with { FileId = transfer.FileId, Ok = false, Content = reason });
        transfer.Sender.Send(result);
        if (transfer.Recipient != transfer.Sender)
        {
            transfer.Recipient.Send(result);
        }
    }

    private static void Reject(Session session, Message message, string reason) =>
        session.Send(Message.Create(MessageType.FileResult) with { FileId = message.FileId, Ok = false, Content = reason, RefId = message.Id });

    private static long DecodedLength(string base64)
    {
        var padding = base64.EndsWith("==", StringComparison.Ordinal) ? 2 : base64.EndsWith('=') ? 1 : 0;
        return base64.Length / 4 * 3 - padding;
    }

    private sealed record Transfer(string FileId, Session Sender, Session Recipient, long Size)
    {
        public long ReceivedBytes { get; set; }

        public DateTimeOffset LastActivity { get; set; }
    }
}