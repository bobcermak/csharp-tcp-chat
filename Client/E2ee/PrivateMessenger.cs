using System.Diagnostics;
using System.Security.Cryptography;
using Common;

namespace Client.E2ee;

internal sealed class PrivateMessenger(KeyStore keys, Func<Message, Task> send, ConsoleView view, TimeSpan? keyTimeout = null)
{
    private const int ReplayWindow = 1000;
    private const int MaxActionsPerRequest = 20;
    private static readonly TimeSpan DefaultKeyTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan RefreshCooldown = TimeSpan.FromSeconds(2);

    private readonly Lock _lock = new();
    private readonly Dictionary<string, KeyWait> _waits = [];
    private readonly Dictionary<string, string> _requestByTarget = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, long> _lastRefresh = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SeenIds> _seen = new(StringComparer.OrdinalIgnoreCase);

    public Task SendAsync(string target, string text) => RequestKeyAsync(new PendingSend(target, text));

    public Task ShowFingerprintAsync(string target) => RequestKeyAsync(new PendingFingerprint(target));

    // Accepts only a key that answers our own request for that user, warns when it changed, then finishes the actions that waited for it.
    public async Task HandleKeyAsync(Message key)
    {
        if (key.RefId is null || Take(key.RefId) is not { } wait)
        {
            return;
        }

        var name = key.Content!;
        if (!string.Equals(name, wait.Target, StringComparison.OrdinalIgnoreCase))
        {
            view.Error($"Server poslal klíč uživatele {name} místo {wait.Target}, nic se neodeslalo.");
            Report(wait.Actions, "server poslal cizí klíč");
            return;
        }

        KeyUpdate update;
        try
        {
            update = keys.Update(name, key.PublicKey!);
        }
        catch (CryptographicException)
        {
            view.Error($"Neplatný klíč uživatele {name}.");
            Report(wait.Actions, "neplatný klíč");
            return;
        }

        var peer = keys.Find(name)!;
        if (update == KeyUpdate.Changed)
        {
            view.Error($"{peer.Name} má nový klíč (znovu připojen?), ověř otisk /fingerprint {peer.Name}. Nový otisk: {E2eeCrypto.DisplayFingerprint(peer.PublicKey)}");
        }

        var fingerprintShown = false;
        foreach (var action in wait.Actions)
        {
            switch (action)
            {
                case PendingSend toSend:
                    await SendEncryptedAsync(peer, toSend.Text);
                    break;
                case PendingFingerprint when !fingerprintShown:
                    fingerprintShown = true;
                    view.Info($"Otisk {peer.Name}: {E2eeCrypto.DisplayFingerprint(peer.PublicKey)}");
                    view.Info($"Tvůj otisk: {E2eeCrypto.DisplayFingerprint(keys.OwnPublicKey)}");
                    break;
                case PendingDecrypt toDecrypt:
                    await ShowIncomingAsync(peer, toDecrypt.Message, canRefreshKey: false);
                    break;
            }
        }
    }

    public void HandleError(Message error)
    {
        if (error.RefId is not null && Take(error.RefId) is { } wait)
        {
            Report(wait.Actions.OfType<PendingDecrypt>(), "uživatel už není připojen");
        }
    }

    // Decrypts and shows an incoming private message; asks for the sender's key when it is unknown, and refreshes it when decryption fails.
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

        if (canRefreshKey && MayRefresh(peer.Name))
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

    // Joins the request already in flight for the target, or sends a new one; the timeout starts only after the request was really sent.
    private async Task RequestKeyAsync(Pending action)
    {
        Message? request = null;
        var overflow = false;
        lock (_lock)
        {
            if (_requestByTarget.TryGetValue(action.Target, out var id) && _waits.TryGetValue(id, out var wait))
            {
                overflow = wait.Actions.Count >= MaxActionsPerRequest;
                if (!overflow)
                {
                    wait.Actions.Add(action);
                }
            }
            else
            {
                request = Message.Create(MessageType.KeyRequest) with { Target = action.Target };
                _waits[request.Id!] = new KeyWait(action.Target, [action]);
                _requestByTarget[action.Target] = request.Id!;
            }
        }

        if (overflow)
        {
            Report(action is PendingDecrypt ? [] : [action], "příliš mnoho čekajících zpráv");
            return;
        }

        if (request is null)
        {
            return;
        }

        try
        {
            await send(request);
        }
        catch
        {
            Take(request.Id!);
            throw;
        }

        _ = ExpireAsync(request.Id!);
    }

    private async Task ExpireAsync(string requestId)
    {
        await Task.Delay(keyTimeout ?? DefaultKeyTimeout);
        if (Take(requestId) is { } wait)
        {
            Report(wait.Actions, "klíč nepřišel");
        }
    }

    private bool MayRefresh(string sender)
    {
        lock (_lock)
        {
            if (_requestByTarget.ContainsKey(sender))
            {
                return true;
            }

            var now = Stopwatch.GetTimestamp();
            if (_lastRefresh.TryGetValue(sender, out var last) && Stopwatch.GetElapsedTime(last, now) < RefreshCooldown)
            {
                return false;
            }

            _lastRefresh[sender] = now;
            return true;
        }
    }

    private void Report(IEnumerable<Pending> actions, string reason)
    {
        var texts = actions.Select(action => action switch
        {
            PendingSend s => $"Zpráva pro {s.Target} se neodeslala: {reason}.",
            PendingFingerprint f => $"Otisk {f.Target} nejde zobrazit: {reason}.",
            PendingDecrypt d => $"Soukromou zprávu od {d.Target} nejde přečíst: {reason}.",
            _ => null,
        });
        foreach (var text in texts.OfType<string>().Distinct())
        {
            view.Error(text);
        }
    }

    private KeyWait? Take(string requestId)
    {
        lock (_lock)
        {
            if (!_waits.Remove(requestId, out var wait))
            {
                return null;
            }

            if (_requestByTarget.TryGetValue(wait.Target, out var id) && id == requestId)
            {
                _requestByTarget.Remove(wait.Target);
            }

            return wait;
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

    private sealed record KeyWait(string Target, List<Pending> Actions);

    private sealed record SeenIds(HashSet<string> Ids, Queue<string> Order);
}