using System.Security.Cryptography;

namespace Client.E2ee;

internal enum KeyUpdate
{
    New,
    Same,
    Changed,
}

internal sealed record PeerKey(string Name, byte[] PublicKey, string Fingerprint, byte[] AesKey);

internal sealed class KeyStore(ECDiffieHellman own)
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, PeerKey> _keys = new(StringComparer.OrdinalIgnoreCase);

    public byte[] OwnPublicKey { get; } = own.PublicKey.ExportSubjectPublicKeyInfo();

    public string OwnFingerprint => E2eeCrypto.Fingerprint(OwnPublicKey);

    // Stores the peer's current key under its canonical name and derives the shared AES key; throws CryptographicException for an invalid key.
    public KeyUpdate Update(string name, string base64PublicKey)
    {
        var publicKey = E2eeCrypto.ImportPeerKey(base64PublicKey);
        lock (_lock)
        {
            var previous = _keys.GetValueOrDefault(name);
            if (previous is not null && previous.PublicKey.AsSpan().SequenceEqual(publicKey))
            {
                _keys.Remove(name);
                _keys[name] = previous with { Name = name };
                return KeyUpdate.Same;
            }

            _keys.Remove(name);
            _keys[name] = new PeerKey(name, publicKey, E2eeCrypto.Fingerprint(publicKey), E2eeCrypto.DeriveKey(own, publicKey));
            return previous is null ? KeyUpdate.New : KeyUpdate.Changed;
        }
    }

    public PeerKey? Find(string name)
    {
        lock (_lock)
        {
            return _keys.GetValueOrDefault(name);
        }
    }

    public void Rename(string oldName, string newName)
    {
        lock (_lock)
        {
            if (_keys.Remove(oldName, out var key))
            {
                _keys[newName] = key with { Name = newName };
            }
        }
    }
}