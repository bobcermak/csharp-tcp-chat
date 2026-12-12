using System.Security.Cryptography;
using Common;

namespace Client.E2ee;

internal sealed class PrivateMessenger(KeyStore keys, Func<Message, Task> send, ConsoleView view, TimeSpan? keyTimeout = null)
{
    private const int ReplayWindow = 1000;
    private static readonly TimeSpan DefaultKeyTimeout = TimeSpan.FromSeconds(5);

    private readonly Lock _lock = new();
    private readonly Dictionary<string, Pending> _pending = [];
    private readonly Dictionary<string, SeenIds> _seen = new(StringComparer.OrdinalIgnoreCase);

    public Task SendAsync(string target, string text) => RequestKeyAsync(new PendingSend(target, text));

    public Task ShowFingerprintAsync(string target) => RequestKeyAsync(new PendingFingerprint(target));

    // Stores the key from the server, warns when it changed, and finishes whatever was waiting for it (send, fingerprint, decrypt).
    public async Task HandleKeyAsync(Message key)
    {
        var pending = key.RefId is null ? null : Take(key.RefId);
        var name = key.Content!;
        KeyUpdate update;
        try
        {
            update = keys.Update(name, key.PublicKey!);
        }
        catch (CryptographicException)
        {
            view.Error($"Neplatný klíč uživatele {name}, nic se neodeslalo.");
            return;
        }

        var peer = keys.Find(name)!;
        if (update == KeyUpdate.Changed)
        {
            view.Error($"{peer.Name} má nový klíč (znovu připojen?), ověř otisk /fingerprint {peer.Name}. Nový otisk: {E2eeCrypto.DisplayFingerprint(peer.PublicKey)}");
        }

        switch (pending)
        {
            case PendingSend toSend:
                await SendEncryptedAsync(peer, toSend.Text);
                break;
            case PendingFingerprint:
                view.Info($"Otisk {peer.Name}: {E2eeCrypto.DisplayFingerprint(peer.PublicKey)}");
                view.Info($"Tvůj otisk: {E2eeCrypto.DisplayFingerprint(keys.OwnPublicKey)}");
                break;
            case PendingDecrypt toDecrypt:
                await ShowIncomingAsync(peer, toDecrypt.Message, canRefreshKey: false);
                break;
        }
    }

    public void HandleError(Message error)
    {
        if (error.RefId is not null)
        {
            Take(error.RefId);
        }
    }

    // Decrypts and shows an incoming private message; asks for the sender's key when it is unknown, and once more when decryption fails.
    public async Task HandleIncomingAsync(Message message)
    {
        if (message.Sender is not { } sender || WasSeen(sender, message.Id!))
        {
            return;
        }

        if (keys.Find(sender) is { } peer)
        {
            await ShowIncomingAsync(peer, message, canRefreshKey: true);
        }
        else
        {
            await RequestKeyAsync(new PendingDecrypt(sender, message));
        }
    }

    public void HandleNickChanged(string oldName, string newName)
    {
        keys.Rename(oldName, newName);
        lock (_lock)
        {
            if (_seen.Remove(oldName, out var seen))
            {
                _seen[newName] = seen;
            }
        }
    }

    private async Task ShowIncomingAsync(PeerKey peer, Message message, bool canRefreshKey)
    {
        var associatedData = E2eeCrypto.AssociatedData(message.Id!, peer.Fingerprint, keys.OwnFingerprint, message.RequestReceipt);
        var payload = new EncryptedPayload(message.Nonce!, message.Ciphertext!, message.Tag!);
        if (E2eeCrypto.TryDecrypt(peer.AesKey, associatedData, payload, out var text))
        {
            if (MarkSeen(peer.Name, message.Id!))
            {
                view.Write(ConsoleView.FormatPrivate(peer.Name, text));
            }

            return;
        }

        if (canRefreshKey)
        {
            await RequestKeyAsync(new PendingDecrypt(peer.Name, message));
            return;
        }

        view.Error($"Soukromou zprávu od {peer.Name} nejde ověřit (pozměněná nebo jiný klíč), zahozena.");
    }

    private async Task SendEncryptedAsync(PeerKey peer, string text)
    {
        var id = Message.NewId();
        var associatedData = E2eeCrypto.AssociatedData(id, keys.OwnFingerprint, peer.Fingerprint, requestReceipt: false);
        var payload = E2eeCrypto.Encrypt(peer.AesKey, associatedData, text);
        await send(new Message
        {
            Type = MessageType.Private,
            Id = id,
            Target = peer.Name,
            Nonce = payload.Nonce,
            Ciphertext = payload.Ciphertext,
            Tag = payload.Tag,
        });
    }

    private async Task RequestKeyAsync(Pending pending)
    {
        var request = Message.Create(MessageType.KeyRequest) with { Target = pending.Target };
        lock (_lock)
        {
            _pending[request.Id!] = pending;
        }

        _ = ExpireAsync(request.Id!);
        await send(request);
    }

    private async Task ExpireAsync(string requestId)
    {
        await Task.Delay(keyTimeout ?? DefaultKeyTimeout);
        var text = Take(requestId) switch
        {
            PendingSend s => $"Klíč uživatele {s.Target} nepřišel, zpráva se neodeslala.",
            PendingFingerprint f => $"Klíč uživatele {f.Target} nepřišel.",
            PendingDecrypt d => $"Klíč uživatele {d.Target} nepřišel, jeho soukromou zprávu nejde přečíst.",
            _ => null,
        };
        if (text is not null)
        {
            view.Error(text);
        }
    }

    private Pending? Take(string requestId)
    {
        lock (_lock)
        {
            return _pending.Remove(requestId, out var pending) ? pending : null;
        }
    }

    private bool WasSeen(string sender, string id)
    {
        lock (_lock)
        {
            return _seen.TryGetValue(sender, out var seen) && seen.Ids.Contains(id);
        }
    }

    private bool MarkSeen(string sender, string id)
    {
        lock (_lock)
        {
            if (!_seen.TryGetValue(sender, out var seen))
            {
                seen = new SeenIds([], new Queue<string>());
                _seen[sender] = seen;
            }

            if (!seen.Ids.Add(id))
            {
                return false;
            }

            seen.Order.Enqueue(id);
            if (seen.Order.Count > ReplayWindow)
            {
                seen.Ids.Remove(seen.Order.Dequeue());
            }

            return true;
        }
    }

    private abstract record Pending(string Target);

    private sealed record PendingSend(string Target, string Text) : Pending(Target);

    private sealed record PendingFingerprint(string Target) : Pending(Target);

    private sealed record PendingDecrypt(string Target, Message Message) : Pending(Target);

    private sealed record SeenIds(HashSet<string> Ids, Queue<string> Order);
}