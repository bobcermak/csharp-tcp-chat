# TLS

Šifrovaný transport mezi klientem a serverem: certifikát serveru, handshake a pinning otisku. Nepatří sem šifrování obsahu soukromých zpráv (private-e2ee).

Stav: platí. Vazby: žádné.
Kód: `Server/Tls.cs`, `Client/Tls.cs`. Požadavky: FR-008.

## Jak funguje

Server:
- Při startu hledá certifikát v `--cert` (výchozí `server.pfx` v pracovním adresáři).
- Když soubor neexistuje, vygeneruje self-signed certifikát (RSA 2048, SHA-256, `CN=TcpChat`, použití „server authentication“, platnost 1 rok) přes `CertificateRequest`, uloží ho jako PFX (existující soubor nikdy nepřepíše) a vypíše varování „VAROVÁNÍ: Vygenerován nový certifikát …, klienti potřebují nový otisk.“
- Certifikát vždy načte ze souboru přes `X509CertificateLoader.LoadPkcs12FromFile` (i hned po vygenerování), protože SChannel na Windows s certifikátem s klíčem jen v paměti nefunguje spolehlivě.
- Při každém startu vypíše SHA-256 otisk (64 malých hex znaků) a zapíše ho do `server.pin` v pracovním adresáři, i když `--cert` ukazuje jinam.
- Pro každé spojení zabalí `NetworkStream` do `SslStream` a zavolá `AuthenticateAsServerAsync` (TLS 1.2 nebo 1.3, bez klientského certifikátu, bez kontroly revokace) s timeoutem 10 s. Teprve po handshaku vzniká `Session` (spec server-sessions).
- Při zavírání relace pošle TLS `close_notify` (nejvýš po dobu lingeru, po přerušeném zápisu vůbec) a pak FIN.

Klient:
- Otisk bere z `--pin`, jinak ze souboru `server.pin` v pracovním adresáři. Oba zdroje normalizuje stejně (okrajové mezery a dvojtečky pryč, malá písmena, musí být 64 hex znaků). Když nemá platný otisk, nepřipojí se, ani se neptá na jméno, a vypíše, kde otisk najít (výpis serveru, `server.pin`, `--pin`).
- Po TCP spojení provede `AuthenticateAsClientAsync` (TLS 1.2 nebo 1.3, timeout 10 s) s vlastním `RemoteCertificateValidationCallback`: ignoruje chyby řetězce a jména (self-signed) a přijme certifikát, jen když se jeho SHA-256 otisk (`GetCertHash(HashAlgorithmName.SHA256)`) shoduje s pinem. Nikdy nepřijme certifikát bez shody (žádné TOFU). `hello` posílá až po úspěšném handshaku.
- Nad `SslStream` běží protokol beze změny.

## Data

- `server.pfx` (privátní klíč, bez hesla, výukový projekt) a `server.pin` (otisk) v pracovním adresáři serveru. Oba v `.gitignore`.
- Klient nic neukládá.

## Stavy

Spojení: `TCP` → `TLS handshake` → `zabezpečeno` (pak protokol) nebo `odmítnuto`.

## Chyby a výpadky

- Nesouhlasný otisk: klient handshake ukončí, vypíše „Certifikát serveru nesouhlasí s otiskem. Očekávaný: …, skutečný: …“ a skončí s kódem 1, nic neposlal.
- Chybějící pin nebo neplatný obsah `server.pin`: klient se nepřipojí a skončí s kódem 1.
- Server neodpoví na handshake do 10 s nebo handshake selže jinak: klient vypíše, že zabezpečené spojení nejde navázat, a skončí s kódem 1.
- Klient bez TLS, neúspěšný handshake nebo timeout handshaku na serveru: server vypíše důvod do konzole a zavře jen to spojení, ostatní klienti pokračují.
- Poškozený PFX, PFX bez privátního klíče nebo nezapisovatelný `server.pin`: server vypíše chybu, skončí s kódem 1 a PFX nepřepíše.

## Konfigurace

- Server: `--cert <cesta>` (výchozí `server.pfx` v pracovním adresáři).
- Klient: `--pin <sha256>` (64 hex znaků, dvojtečky se ignorují), výchozí obsah `server.pin` v pracovním adresáři.