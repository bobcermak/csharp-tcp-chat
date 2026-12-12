using System.Security.Cryptography;
using Client;
using Client.E2ee;
using Common;

namespace Tests;

public class E2eeCryptoTests
{
    private static ECDiffieHellman NewKey() => ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);

    private static byte[] Spki(ECDiffieHellman key) => key.PublicKey.ExportSubjectPublicKeyInfo();

    [Fact]
    public void BothSidesDeriveTheSameKey()
    {
        using var alice = NewKey();
        using var bob = NewKey();

        Assert.Equal(E2eeCrypto.DeriveKey(alice, Spki(bob)), E2eeCrypto.DeriveKey(bob, Spki(alice)));
        Assert.Equal(32, E2eeCrypto.DeriveKey(alice, Spki(bob)).Length);
    }

    [Fact]
    public void DifferentPeersGiveDifferentKeys()
    {
        using var alice = NewKey();
        using var bob = NewKey();
        using var carol = NewKey();

        Assert.NotEqual(E2eeCrypto.DeriveKey(alice, Spki(bob)), E2eeCrypto.DeriveKey(alice, Spki(carol)));
    }

    [Fact]
    public void EncryptThenDecryptReturnsText()
    {
        var key = RandomNumberGenerator.GetBytes(32);

        var payload = E2eeCrypto.Encrypt(key, "ad", "ahoj jak se máš 🐎");

        Assert.True(E2eeCrypto.TryDecrypt(key, "ad", payload, out var text));
        Assert.Equal("ahoj jak se máš 🐎", text);
        Assert.Equal(Limits.NonceSize, Convert.FromBase64String(payload.Nonce).Length);
        Assert.Equal(Limits.TagSize, Convert.FromBase64String(payload.Tag).Length);
    }

    [Fact]
    public void NonceIsFreshForEveryMessage()
    {
        var key = RandomNumberGenerator.GetBytes(32);

        var nonces = Enumerable.Range(0, 1000).Select(_ => E2eeCrypto.Encrypt(key, "ad", "x").Nonce).ToHashSet();

        Assert.Equal(1000, nonces.Count);
    }

    [Theory]
    [InlineData("ciphertext")]
    [InlineData("tag")]
    [InlineData("nonce")]
    [InlineData("ad")]
    [InlineData("key")]
    public void Ac010_2_TamperedMessageIsRejected(string part)
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var payload = E2eeCrypto.Encrypt(key, "id|a|b|0", "tajná zpráva");
        var ad = "id|a|b|0";

        switch (part)
        {
            case "ciphertext":
                payload = payload with { Ciphertext = Flip(payload.Ciphertext) };
                break;
            case "tag":
                payload = payload with { Tag = Flip(payload.Tag) };
                break;
            case "nonce":
                payload = payload with { Nonce = Flip(payload.Nonce) };
                break;
            case "ad":
                ad = "id|a|b|1";
                break;
            case "key":
                key = RandomNumberGenerator.GetBytes(32);
                break;
        }

        Assert.False(E2eeCrypto.TryDecrypt(key, ad, payload, out _));
    }

    [Fact]
    public void GarbageBase64IsRejectedWithoutException()
    {
        var key = RandomNumberGenerator.GetBytes(32);

        Assert.False(E2eeCrypto.TryDecrypt(key, "ad", new EncryptedPayload("AAAA", "AAAA", "AAAA"), out _));
    }

    [Fact]
    public void ImportRejectsKeysThatAreNotP256()
    {
        using var p384 = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP384);

        Assert.ThrowsAny<CryptographicException>(() => E2eeCrypto.ImportPeerKey(Convert.ToBase64String(Spki(p384))));
        Assert.ThrowsAny<Exception>(() => E2eeCrypto.ImportPeerKey("AAAA"));
    }

    [Fact]
    public void FingerprintIsSha256AndDisplayIsGroupedPrefix()
    {
        using var key = NewKey();
        var spki = Spki(key);
        var hex = Convert.ToHexStringLower(SHA256.HashData(spki));

        Assert.Equal(hex, E2eeCrypto.Fingerprint(spki));
        Assert.Equal(string.Join(' ', Enumerable.Range(0, 8).Select(i => hex.Substring(i * 4, 4))), E2eeCrypto.DisplayFingerprint(spki));
    }

    private static string Flip(string base64)
    {
        var bytes = Convert.FromBase64String(base64);
        bytes[0] ^= 1;
        return Convert.ToBase64String(bytes);
    }
}

public class KeyStoreTests
{
    [Fact]
    public void ReportsNewSameAndChangedKeys()
    {
        using var own = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var store = new KeyStore(own);
        var first = TestServer.NewPublicKey();

        Assert.Equal(KeyUpdate.New, store.Update("Bob", first));
        Assert.Equal(KeyUpdate.Same, store.Update("bob", first));
        Assert.Equal(KeyUpdate.Changed, store.Update("BOB", TestServer.NewPublicKey()));
        Assert.Equal("BOB", store.Find("bob")!.Name);
    }

    [Fact]
    public void RenameMovesKey()
    {
        using var own = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var store = new KeyStore(own);
        store.Update("bob", TestServer.NewPublicKey());

        store.Rename("BOB", "robert");

        Assert.Null(store.Find("bob"));
        Assert.Equal("robert", store.Find("Robert")!.Name);
    }
}

public sealed class PrivateMessengerTests : IDisposable
{
    private readonly ECDiffieHellman _aliceKey = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
    private readonly ECDiffieHellman _bobKey = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
    private readonly List<Message> _aliceSent = [];
    private readonly List<Message> _bobSent = [];
    private readonly SafeWriter _aliceOut = new();
    private readonly SafeWriter _bobOut = new();
    private readonly PrivateMessenger _alice;
    private readonly PrivateMessenger _bob;

    public PrivateMessengerTests()
    {
        _alice = new PrivateMessenger(new KeyStore(_aliceKey), Capture(_aliceSent), new ConsoleView(_aliceOut), TimeSpan.FromMilliseconds(300));
        _bob = new PrivateMessenger(new KeyStore(_bobKey), Capture(_bobSent), new ConsoleView(_bobOut), TimeSpan.FromMilliseconds(300));
    }

    [Fact]
    public async Task SendAsksForKeyThenEncryptsForThatKey()
    {
        await _alice.SendAsync("bob", "ahoj jak se máš");

        var request = Assert.Single(_aliceSent);
        Assert.Equal(MessageType.KeyRequest, request.Type);
        Assert.Equal("bob", request.Target);

        await _alice.HandleKeyAsync(KeyReply(request, "Bob", _bobKey));

        var message = _aliceSent[1];
        Assert.Equal(MessageType.Private, message.Type);
        Assert.Equal("Bob", message.Target);
        Assert.DoesNotContain("ahoj", message.ToJson());

        await DeliverToBobAsync(message);
        Assert.Contains("alice (soukromě): ahoj jak se máš", _bobOut.ToString());
    }

    [Fact]
    public async Task EveryMessageRequestsAFreshKey()
    {
        await _alice.SendAsync("bob", "jedna");
        await _alice.HandleKeyAsync(KeyReply(_aliceSent[0], "bob", _bobKey));
        await _alice.SendAsync("bob", "dvě");

        Assert.Equal(MessageType.KeyRequest, _aliceSent[2].Type);
    }

    [Fact]
    public async Task Ac010_3_ChangedKeyShowsWarningWithNewFingerprint()
    {
        await _alice.SendAsync("bob", "před");
        await _alice.HandleKeyAsync(KeyReply(_aliceSent[0], "bob", _bobKey));
        using var newBob = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);

        await _alice.SendAsync("bob", "po");
        await _alice.HandleKeyAsync(KeyReply(_aliceSent[2], "bob", newBob));

        var output = _aliceOut.ToString();
        Assert.Contains("bob má nový klíč", output);
        Assert.Contains(E2eeCrypto.DisplayFingerprint(newBob.PublicKey.ExportSubjectPublicKeyInfo()), output);
        Assert.Equal(MessageType.Private, _aliceSent[3].Type);
    }

    [Fact]
    public async Task Ac010_2_TamperedIncomingMessageIsDroppedWithWarning()
    {
        var message = await AliceEncryptsAsync("tajné");
        var bytes = Convert.FromBase64String(message.Ciphertext!);
        bytes[0] ^= 1;

        await DeliverToBobAsync(message with { Ciphertext = Convert.ToBase64String(bytes) });

        Assert.DoesNotContain("tajné", _bobOut.ToString());
        Assert.Contains("nejde ověřit", _bobOut.ToString());
    }

    [Fact]
    public async Task ReplayedMessageIsShownOnce()
    {
        var message = await AliceEncryptsAsync("jen jednou");

        await DeliverToBobAsync(message);
        await _bob.HandleIncomingAsync(message with { Sender = "alice" });

        Assert.Single(_bobOut.ToString().Split("jen jednou")[1..]);
    }

    [Fact]
    public async Task ReceiverRefreshesStaleSenderKeyOnce()
    {
        var first = await AliceEncryptsAsync("první");
        await DeliverToBobAsync(first);
        using var newAlice = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var reconnected = new PrivateMessenger(new KeyStore(newAlice), Capture(_aliceSent), new ConsoleView(new SafeWriter()));
        _aliceSent.Clear();
        await reconnected.SendAsync("bob", "druhá");
        await reconnected.HandleKeyAsync(KeyReply(_aliceSent[0], "bob", _bobKey));
        _bobSent.Clear();

        await _bob.HandleIncomingAsync(_aliceSent[1] with { Sender = "alice" });
        var refresh = Assert.Single(_bobSent);
        Assert.Equal(MessageType.KeyRequest, refresh.Type);
        await _bob.HandleKeyAsync(KeyReply(refresh, "alice", newAlice));

        Assert.Contains("alice (soukromě): druhá", _bobOut.ToString());
        Assert.Contains("alice má nový klíč", _bobOut.ToString());
    }

    [Fact]
    public async Task MissingKeyTimesOutAndNothingIsSent()
    {
        await _alice.SendAsync("bob", "nikdy");

        await _aliceOut.WaitForAsync("Zpráva pro bob se neodeslala: klíč nepřišel");
        Assert.Single(_aliceSent);
    }

    [Fact]
    public async Task ErrorForKeyRequestDropsPendingMessage()
    {
        await _alice.SendAsync("nikdo", "text");

        _alice.HandleError(Message.ErrorText("Uživatel nikdo není připojen.", _aliceSent[0].Id));
        await Task.Delay(500);

        Assert.DoesNotContain("nepřišel", _aliceOut.ToString());
        Assert.Single(_aliceSent);
    }

    [Fact]
    public async Task JunkPrivateMessagesDoNotFloodKeyRequests()
    {
        await DeliverToBobAsync(await AliceEncryptsAsync("platná"));
        _bobSent.Clear();
        var junk = (await AliceEncryptsAsync("x")) with { Sender = "alice" };

        for (var i = 0; i < 30; i++)
        {
            await _bob.HandleIncomingAsync(junk with { Id = Message.NewId(), Ciphertext = Convert.ToBase64String(new byte[8]) });
        }

        Assert.Single(_bobSent);
        await _bob.HandleKeyAsync(KeyReply(_bobSent[0], "alice", _aliceKey));
        for (var i = 0; i < 30; i++)
        {
            await _bob.HandleIncomingAsync(junk with { Id = Message.NewId(), Ciphertext = Convert.ToBase64String(new byte[8]) });
        }

        Assert.Single(_bobSent);
    }

    [Fact]
    public async Task KeyForDifferentUserIsRejected()
    {
        using var mallory = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        await _alice.SendAsync("bob", "tajné");

        await _alice.HandleKeyAsync(KeyReply(_aliceSent[0], "mallory", mallory));

        Assert.Single(_aliceSent);
        Assert.Contains("Server poslal klíč uživatele mallory místo bob", _aliceOut.ToString());
    }

    [Fact]
    public async Task UnsolicitedKeyIsIgnored()
    {
        await _alice.HandleKeyAsync(Message.Create(MessageType.Key) with
        {
            Content = "bob",
            PublicKey = Convert.ToBase64String(_bobKey.PublicKey.ExportSubjectPublicKeyInfo()),
            RefId = Message.NewId(),
        });

        await _alice.SendAsync("bob", "x");
        Assert.Equal(MessageType.KeyRequest, Assert.Single(_aliceSent).Type);
    }

    [Fact]
    public async Task ConcurrentMessagesToSameUserShareOneKeyRequest()
    {
        await _alice.SendAsync("bob", "jedna");
        await _alice.SendAsync("BOB", "dvě");

        Assert.Single(_aliceSent);
        await _alice.HandleKeyAsync(KeyReply(_aliceSent[0], "bob", _bobKey));

        Assert.Equal([MessageType.KeyRequest, MessageType.Private, MessageType.Private], _aliceSent.Select(m => m.Type));
    }

    [Fact]
    public async Task FailedSendLeavesNoPendingTimeout()
    {
        var output = new SafeWriter();
        var broken = new PrivateMessenger(new KeyStore(_aliceKey), _ => throw new IOException("down"), new ConsoleView(output), TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAsync<IOException>(() => broken.SendAsync("bob", "x"));
        await Task.Delay(400);

        Assert.DoesNotContain("nepřišel", output.ToString());
    }

    [Fact]
    public async Task SenderGoneBeforeKeyIsReported()
    {
        var message = await AliceEncryptsAsync("pozdě");
        _bobSent.Clear();

        await _bob.HandleIncomingAsync(message with { Sender = "alice" });
        _bob.HandleError(Message.ErrorText("Uživatel alice není připojen.", _bobSent[0].Id));

        Assert.Contains("Soukromou zprávu od alice nejde přečíst", _bobOut.ToString());
    }

    [Fact]
    public async Task InvalidKeyFromServerShowsErrorAndSendsNothing()
    {
        await _alice.SendAsync("bob", "text");

        await _alice.HandleKeyAsync(Message.Create(MessageType.Key) with { Content = "bob", PublicKey = "AAAA", RefId = _aliceSent[0].Id });

        Assert.Contains("Neplatný klíč uživatele bob", _aliceOut.ToString());
        Assert.Single(_aliceSent);
    }

    [Fact]
    public async Task FingerprintShowsBothFingerprints()
    {
        await _alice.ShowFingerprintAsync("bob");
        await _alice.HandleKeyAsync(KeyReply(_aliceSent[0], "bob", _bobKey));

        var output = _aliceOut.ToString();
        Assert.Contains(E2eeCrypto.DisplayFingerprint(_bobKey.PublicKey.ExportSubjectPublicKeyInfo()), output);
        Assert.Contains(E2eeCrypto.DisplayFingerprint(_aliceKey.PublicKey.ExportSubjectPublicKeyInfo()), output);
    }

    public void Dispose()
    {
        _aliceKey.Dispose();
        _bobKey.Dispose();
    }

    private static Func<Message, Task> Capture(List<Message> sent) => message =>
    {
        lock (sent)
        {
            sent.Add(message);
        }

        return Task.CompletedTask;
    };

    [Fact]
    public async Task ReceiptIsSentOnceAfterShowingAndSenderShowsItOnce()
    {
        var message = await AliceEncryptsAsync("přečti", requestReceipt: true);
        Assert.True(message.RequestReceipt);

        await DeliverToBobAsync(message);
        var receipt = Assert.Single(_bobSent, m => m.Type == MessageType.Receipt);
        Assert.Equal(("alice", message.Id), (receipt.Target, receipt.RefId));
        await DeliverToBobAsync(message);
        Assert.DoesNotContain(_bobSent, m => m.Type == MessageType.Receipt);

        _alice.HandleReceipt(receipt with { Sender = "bob" });
        _alice.HandleReceipt(receipt with { Sender = "bob" });
        _alice.HandleReceipt(receipt with { Sender = "bob", RefId = Message.NewId() });
        Assert.Single(_aliceOut.ToString().Split('\n'), l => l.Contains("přečetl"));
        Assert.Contains("bob si přečetl/a zprávu (přečti)", _aliceOut.ToString());
    }

    [Fact]
    public async Task FlippedReceiptFlagFailsDecryptionAndSendsNoReceipt()
    {
        var message = await AliceEncryptsAsync("tajné");

        await DeliverToBobAsync(message with { RequestReceipt = true });

        Assert.DoesNotContain("tajné", _bobOut.ToString());
        Assert.DoesNotContain(_bobSent, m => m.Type == MessageType.Receipt);
    }

    [Fact]
    public async Task AutomaticReceiptsAreCappedAt10PerSecond()
    {
        var receipts = 0;
        foreach (var i in Enumerable.Range(0, 15))
        {
            await DeliverToBobAsync(await AliceEncryptsAsync($"zpráva {i}", requestReceipt: true));
            receipts += _bobSent.Count(m => m.Type == MessageType.Receipt);
        }

        Assert.Contains("zpráva 14", _bobOut.ToString());
        Assert.Equal(10, receipts);
    }

    [Fact]
    public async Task ReceiptPreviewDoesNotSplitEmoji()
    {
        var text = new string('a', 29) + "😀 konec";
        var message = await AliceEncryptsAsync(text, requestReceipt: true);

        _alice.HandleReceipt(Message.Create(MessageType.Receipt) with { Sender = "bob", Target = "alice", RefId = message.Id });

        Assert.Contains($"({new string('a', 29)}…)", _aliceOut.ToString());
    }

    private static Message KeyReply(Message request, string name, ECDiffieHellman key) =>
        Message.Create(MessageType.Key) with
        {
            Content = name,
            PublicKey = Convert.ToBase64String(key.PublicKey.ExportSubjectPublicKeyInfo()),
            RefId = request.Id,
        };

    private async Task<Message> AliceEncryptsAsync(string text, bool requestReceipt = false)
    {
        _aliceSent.Clear();
        await _alice.SendAsync("bob", text, requestReceipt);
        await _alice.HandleKeyAsync(KeyReply(_aliceSent[0], "bob", _bobKey));
        return _aliceSent[1];
    }

    private async Task DeliverToBobAsync(Message message)
    {
        _bobSent.Clear();
        await _bob.HandleIncomingAsync(message with { Sender = "alice" });
        if (_bobSent.Count == 1 && _bobSent[0].Type == MessageType.KeyRequest)
        {
            await _bob.HandleKeyAsync(KeyReply(_bobSent[0], "alice", _aliceKey));
        }
    }
}