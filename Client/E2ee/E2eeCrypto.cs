using System.Security.Cryptography;
using System.Text;
using Common;

namespace Client.E2ee;

internal sealed record EncryptedPayload(string Nonce, string Ciphertext, string Tag);

internal static class E2eeCrypto
{
    private const string P256Oid = "1.2.840.10045.3.1.7";
    private static readonly string[] P256Names = ["nistP256", "ECDH_P256", "ECDSA_P256", "secp256r1"];
    private static readonly byte[] Info = Encoding.UTF8.GetBytes("TcpChat-E2EE-v1");

    // Decodes a peer's SubjectPublicKeyInfo and checks it is a complete key on the named curve P-256; throws CryptographicException otherwise.
    public static byte[] ImportPeerKey(string base64)
    {
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(base64);
        }
        catch (FormatException e)
        {
            throw new CryptographicException("Public key is not base64.", e);
        }

        using var key = ECDiffieHellman.Create();
        key.ImportSubjectPublicKeyInfo(bytes, out var read);
        var curve = key.ExportParameters(includePrivateParameters: false).Curve;
        if (read != bytes.Length || !curve.IsNamed || (curve.Oid?.Value != P256Oid && !P256Names.Contains(curve.Oid?.FriendlyName)))
        {
            throw new CryptographicException("Public key is not ECDH P-256.");
        }

        return bytes;
    }

    // ECDH shared secret turned into an AES-256 key by HKDF-SHA256; the salt is both public keys sorted, so it does not depend on names.
    public static byte[] DeriveKey(ECDiffieHellman own, byte[] peerPublicKey)
    {
        using var peer = ECDiffieHellman.Create();
        peer.ImportSubjectPublicKeyInfo(peerPublicKey, out _);
        var secret = own.DeriveRawSecretAgreement(peer.PublicKey);
        try
        {
            var ownPublicKey = own.PublicKey.ExportSubjectPublicKeyInfo();
            var ordered = new[] { ownPublicKey, peerPublicKey }.Order(Comparer<byte[]>.Create((x, y) => x.AsSpan().SequenceCompareTo(y))).ToArray();
            return HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, 32, [.. ordered[0], .. ordered[1]], Info);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    public static string Fingerprint(byte[] publicKey) => Convert.ToHexStringLower(SHA256.HashData(publicKey));

    public static string DisplayFingerprint(byte[] publicKey)
    {
        var hex = Fingerprint(publicKey)[..32];
        return string.Join(' ', Enumerable.Range(0, 8).Select(i => hex.Substring(i * 4, 4)));
    }

    public static string AssociatedData(string id, string senderFingerprint, string recipientFingerprint, bool requestReceipt) =>
        $"{id}|{senderFingerprint}|{recipientFingerprint}|{(requestReceipt ? 1 : 0)}";

    public static EncryptedPayload Encrypt(byte[] key, string associatedData, string text)
    {
        var nonce = RandomNumberGenerator.GetBytes(Limits.NonceSize);
        var plaintext = Encoding.UTF8.GetBytes(text);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[Limits.TagSize];
        using var aes = new AesGcm(key, Limits.TagSize);
        aes.Encrypt(nonce, plaintext, ciphertext, tag, Encoding.UTF8.GetBytes(associatedData));
        return new EncryptedPayload(Convert.ToBase64String(nonce), Convert.ToBase64String(ciphertext), Convert.ToBase64String(tag));
    }

    public static bool TryDecrypt(byte[] key, string associatedData, EncryptedPayload payload, out string text)
    {
        text = "";
        try
        {
            var nonce = Convert.FromBase64String(payload.Nonce);
            var ciphertext = Convert.FromBase64String(payload.Ciphertext);
            var tag = Convert.FromBase64String(payload.Tag);
            if (nonce.Length != Limits.NonceSize || tag.Length != Limits.TagSize)
            {
                return false;
            }

            var plaintext = new byte[ciphertext.Length];
            using var aes = new AesGcm(key, Limits.TagSize);
            aes.Decrypt(nonce, ciphertext, tag, plaintext, Encoding.UTF8.GetBytes(associatedData));
            text = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(plaintext);
            return true;
        }
        catch (Exception e) when (e is CryptographicException or FormatException or ArgumentException)
        {
            return false;
        }
    }
}