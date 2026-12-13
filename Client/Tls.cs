using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;

namespace Client;

internal sealed class PinMismatchException(string expected, string actual)
    : AuthenticationException($"Certifikát serveru nesouhlasí s otiskem. Očekávaný: {expected}, skutečný: {actual}.")
{
    public string Expected { get; } = expected;

    public string Actual { get; } = actual;
}

internal static partial class Tls
{
    public const string DefaultPinFile = "server.pin";

    [GeneratedRegex(@"\A[0-9a-f]{64}\z")]
    private static partial Regex PinPattern();

    // Returns the pin as 64 lowercase hex characters without colons, or null when the text is not a SHA-256 fingerprint.
    public static string? NormalizePin(string text)
    {
        var pin = text.Trim().Replace(":", "").ToLowerInvariant();
        return PinPattern().IsMatch(pin) ? pin : null;
    }

    // Picks the pin from the option, otherwise from the pin file; returns null with a reason for the user when there is none.
    public static (string? Pin, string? Error) ResolvePin(string? optionPin, string pinFile)
    {
        if (optionPin is not null)
        {
            return NormalizePin(optionPin) is { } normalized
                ? (normalized, null)
                : (null, "--pin potřebuje otisk SHA-256 jako 64 hex znaků.");
        }

        string text;
        try
        {
            text = File.ReadAllText(pinFile);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return (null, $"Chybí otisk certifikátu serveru ({pinFile} nenalezen). Server ho vypisuje při startu a zapisuje do {DefaultPinFile} ve své složce: spusť klienta s --pin <sha256>, nebo ze složky se souborem {DefaultPinFile}.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return (null, $"Soubor {pinFile} nejde přečíst: {e.Message}");
        }

        return NormalizePin(text) is { } pin
            ? (pin, null)
            : (null, $"Soubor {pinFile} neobsahuje platný otisk SHA-256 (64 hex znaků).");
    }

    // Wraps the connection in TLS as the client and accepts only a server certificate whose SHA-256 fingerprint equals the pin.
    public static async Task<SslStream> AuthenticateAsync(Stream inner, string host, string pin, CancellationToken cancellationToken)
    {
        string? actual = null;
        var ssl = new SslStream(inner, leaveInnerStreamOpen: false);
        try
        {
            await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = host,
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                CertificateRevocationCheckMode = X509RevocationMode.NoCheck,
                RemoteCertificateValidationCallback = (_, certificate, _, _) =>
                {
                    if (certificate is null)
                    {
                        return false;
                    }

                    actual = Convert.ToHexStringLower(certificate.GetCertHash(HashAlgorithmName.SHA256));
                    return actual == pin;
                },
            }, cancellationToken);
            return ssl;
        }
        catch (AuthenticationException) when (actual is not null && actual != pin)
        {
            await ssl.DisposeAsync();
            throw new PinMismatchException(pin, actual);
        }
        catch
        {
            await ssl.DisposeAsync();
            throw;
        }
    }
}