# Architektura projektu

Přehled toho, jak projekt funguje uvnitř. Soubor se načítá v každém sezení, proto je krátký. Podrobnosti popisují specy v `specs/`.

## Přehled

Solution `TcpChat.sln` má čtyři projekty: `Common` (protokol a sdílené typy), `Server` (konzolový server), `Client` (konzolový klient) a `Tests` (xUnit). Klient a server spolu mluví přes jedno TCP spojení zabalené do TLS. Každý řádek je jedna zpráva `Message` v JSON. Mimo solution je ukázkový nástroj `tools/Spy`: proxy, která vypisuje provoz mezi klienty a serverem (co vidí útočník na síti).

Server drží veškerý stav v paměti: uživatele, místnosti, historii a stav rate limitu. Každý klient má na serveru vlastní `Session` s frontou odchozích zpráv, do proudu zapisuje jen její writer. `Router` zprávy jen deleguje na samostatné třídy podle funkce, aby se dva lidé nepotkávali ve stejném souboru. Soukromé zprávy a jejich klíče řeší klienti mezi sebou, server přeposílá jen šifrovaný obsah.

```mermaid
flowchart LR
  subgraph Client
    CLI[ConsoleView + CommandParser] --> CC[ChatClient]
    CC --> PM[E2EE: PrivateMessenger, KeyStore]
    CC --> FT[Files: FileSender, FileReceiver]
  end
  subgraph Server
    CS[ChatServer + TLS] --> SES[Session: fronta, rate limit]
    SES --> RT[Router]
    RT --> RR[RoomRouter -> RoomManager + History]
    RT --> PR[PrivateRelay]
    RT --> FR[FileRelay]
    SES --> REG[UserRegistry]
  end
  CC <-- "TLS, JSON řádky (Common.Message)" --> CS
```

## Specy

Co který spec pokrývá a kde je jeho kód.

| Spec | Co pokrývá | Kód |
|---|---|---|
| [Protokol](specs/protocol.md) | Formát zprávy, typy a povinná pole, validace, rámování a limity. | `Common/` |
| [Spojení a uživatelé](specs/server-sessions.md) | Životní cyklus spojení, přihlášení, registr jmen, `/nick`, `/list`, odchozí fronta, odpojení, ochrana proti zahlcení, delegace v `Router`. | `Server/ChatServer.cs`, `Server/Session.cs`, `Server/UserRegistry.cs`, `Server/Router.cs` |
| [Veřejný chat, místnosti a historie](specs/rooms-history.md) | Doručení do veřejného chatu a místností, `/join`, `/leave`, `/rooms`, historie, oznámení o příchodu a odchodu. | `Server/RoomRouter.cs`, `Server/RoomManager.cs`, `Server/Room.cs`, `Server/History.cs` |
| [Rate limiting](specs/rate-limit.md) | Limit zpráv na uživatele, varování a ztlumení. | `Server/RateLimiter.cs` |
| [Klient](specs/client.md) | Argumenty, čtení vstupu, parsování příkazů, `/help`, bezpečné zobrazení zpráv. | `Client/Program.cs`, `Client/ClientOptions.cs`, `Client/ChatClient.cs`, `Client/CommandParser.cs`, `Client/ConsoleView.cs` |
| [TLS](specs/tls.md) | Certifikát serveru, `server.pin`, TLS handshake, pinning otisku. | `Server/Tls.cs`, `Client/Tls.cs` |
| [Soukromé zprávy a E2EE](specs/private-e2ee.md) | `/msg`, `/msgr`, výměna klíčů ECDH, AES-GCM, potvrzení o přečtení, `/fingerprint`, přeposílání na serveru. | `Client/E2ee/`, `Server/PrivateRelay.cs`, `Server/PendingReceipts.cs` |
| [Přenos souborů](specs/file-transfer.md) | `/send`, chunky 64 kB, SHA-256, bezpečné uložení do `downloads/`, přeposílání na serveru. | `Client/Files/`, `Server/FileRelay.cs` |

## Otevřené otázky

- Žádné.