using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Server;

internal static class Tls
{
    public const string DefaultCertPath = "server.pfx";
    public const string PinFileName = "server.pin";
    public static readonly TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(10);

    // Loads the certificate (generating it first when the file is missing), prints its fingerprint and writes it to the pin file.
    public static X509Certificate2 Prepare(string certPath, string pinPath, TextWriter log)
    {
        if (!File.Exists(certPath))
        {
            Generate(certPath);
            log.WriteLine($"VAROVÁNÍ: Vygenerován nový certifikát {certPath}, klienti potřebují nový otisk.");
        }

        var certificate = Load(certPath);
        try
        {
            var pin = Fingerprint(certificate);
            log.WriteLine($"Otisk certifikátu (SHA-256): {pin}");
            File.WriteAllText(pinPath, pin);
            log.WriteLine($"Otisk zapsán do {pinPath}.");
            return certificate;
        }
        catch
        {
            certificate.Dispose();
            throw;
        }
    }

    public static string Fingerprint(X509Certificate certificate) => Convert.ToHexStringLower(certificate.GetCertHash(HashAlgorithmName.SHA256));

    public static void Generate(string certPath)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=TcpChat", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, critical: true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], critical: false));
        var now = DateTimeOffset.UtcNow;
        using var certificate = request.CreateSelfSigned(now.AddMinutes(-5), now.AddYears(1));
        using var file = new FileStream(certPath, FileMode.CreateNew, FileAccess.Write);
        file.Write(certificate.Export(X509ContentType.Pfx));
    }

    // Always loads from the file, because SChannel on Windows does not reliably use a key that exists only in memory.
    public static X509Certificate2 Load(string certPath)
    {
        var certificate = X509CertificateLoader.LoadPkcs12FromFile(certPath, null);
        if (!certificate.HasPrivateKey)
        {
            certificate.Dispose();
            throw new CryptographicException($"Certifikát {certPath} nemá privátní klíč.");
        }

        return certificate;
    }

    public static SslStreamCertificateContext CreateContext(X509Certificate2 certificate) => SslStreamCertificateContext.Create(certificate, null, offline: true);

    // Wraps a client connection in TLS as the server; throws when the handshake fails or takes longer than the timeout.
    public static async Task<SslStream> AuthenticateAsync(Stream inner, SslStreamCertificateContext context, CancellationToken cancellationToken)
    {
        var ssl = new SslStream(inner, leaveInnerStreamOpen: false);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(HandshakeTimeout);
            await ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificateContext = context,
                ClientCertificateRequired = false,
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                CertificateRevocationCheckMode = X509RevocationMode.NoCheck,
            }, timeout.Token);
            return ssl;
        }
        catch
        {
            await ssl.DisposeAsync();
            throw;
        }
    }
}