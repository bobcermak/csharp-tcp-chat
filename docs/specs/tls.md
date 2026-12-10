# TLS

Šifrovaný transport mezi klientem a serverem: certifikát serveru, handshake a pinning otisku. Nepatří sem šifrování obsahu soukromých zpráv (private-e2ee).

Stav: schváleno. Vazby: (doplní úkoly).
Kód: `Server/Tls.cs`, `Client/Tls.cs`. Požadavky: FR-008.

## Jak funguje

Server:
- Při startu hledá certifikát v `--cert` (výchozí `server.pfx` v pracovním adresáři).
- Když soubor neexistuje, vygeneruje self-signed certifikát (RSA 2048, `CN=TcpChat`, platnost 1 rok) přes `CertificateRequest`, uloží ho jako PFX a vypíše výrazné varování „Vygenerován nový certifikát, klienti potřebují nový otisk“.
- Certifikát vždy načte ze souboru přes `X509CertificateLoader.LoadPkcs12FromFile` (i hned po vygenerování), protože SChannel na Windows s certifikátem s klíčem jen v paměti nefunguje spolehlivě.
- Při každém startu vypíše SHA-256 otisk a zapíše ho do `server.pin` v pracovním adresáři.
- Pro každé spojení zabalí `NetworkStream` do `SslStream` a zavolá `AuthenticateAsServerAsync` (TLS 1.2 nebo 1.3, bez klientského certifikátu) s timeoutem 10 s.

Klient:
- Otisk bere z `--pin`, jinak ze souboru `server.pin` v pracovním adresáři. Když nemá ani jedno, nepřipojí se a vypíše, kde otisk najít (výpis serveru, `server.pin`).
- `SslStream` s vlastním `RemoteCertificateValidationCallback`: ignoruje chyby řetězce a jména (self-signed) a přijme certifikát, jen když se jeho SHA-256 otisk (`GetCertHash(HashAlgorithmName.SHA256)`) shoduje s pinem (hex bez ohledu na velikost písmen a dvojtečky). Nikdy nepřijme certifikát bez shody (žádné TOFU).
- Nad `SslStream` běží protokol beze změny.

## Data

- `server.pfx` (privátní klíč, bez hesla, výukový projekt) a `server.pin` (otisk) v pracovním adresáři serveru. Oba v `.gitignore`.
- Klient nic neukládá.

## Stavy

Spojení: `TCP` → `TLS handshake` → `zabezpečeno` (pak protokol) nebo `odmítnuto`.

## Chyby a výpadky

- Nesouhlasný otisk: klient handshake ukončí, vypíše očekávaný a skutečný otisk a skončí, nic neposlal.
- Chybějící pin: klient se nepřipojí.
- Klient bez TLS nebo neúspěšný handshake na serveru: server zavře jen to spojení.
- Poškozený PFX: server se nespustí s chybou a soubor nepřepíše.

## Konfigurace

- Server: `--cert <cesta>` (výchozí `server.pfx` v pracovním adresáři).
- Klient: `--pin <sha256>`, výchozí obsah `server.pin` v pracovním adresáři.