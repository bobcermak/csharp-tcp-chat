<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset=".github/readme/banner-dark.svg">
  <img src=".github/readme/banner-light.svg" alt="TCP Chat: konzolový chat v C# s místnostmi, historií a šifrovanými soukromými zprávami" width="100%">
</picture>

<br>

Konzolový chat v C# nad TCP a TLS. Server a klienti si posílají veřejné zprávy, šifrované soukromé zprávy a malé soubory a pracují s místnostmi. Školní projekt PSLIB (P4A, skupina 10), rozšíření základu [pslib-studium/CSharpTcpChat](https://github.com/pslib-studium/CSharpTcpChat).

<a href="https://dotnet.microsoft.com/download/dotnet/9.0"><img src="https://img.shields.io/badge/.NET-9.0-512BD4?style=flat-square&logo=dotnet&logoColor=white" alt=".NET 9"></a>
<img src="https://img.shields.io/badge/C%23-konzolové%20aplikace-512BD4?style=flat-square" alt="C# konzolové aplikace">
<img src="https://img.shields.io/badge/testy-xUnit-5C2D91?style=flat-square" alt="Testy xUnit">
<img src="https://img.shields.io/badge/E2EE-ECDH%20%2B%20AES--GCM-2EA043?style=flat-square" alt="E2EE ECDH a AES-GCM">
<img src="https://img.shields.io/badge/PSLIB-P4A-6E7781?style=flat-square" alt="PSLIB P4A">

[Spuštění](#-spuštění) • [Funkce](#-funkce) • [Jak to funguje](#-jak-to-funguje) • [Co vidí útočník](#-co-vidí-útočník-na-síti) • [Dokumentace](#-dokumentace)

</div>

---

<p align="center">
  <img src=".github/readme/terminal.svg" alt="Dva klienti v terminálu: alice pošle bobovi soukromou zprávu s potvrzením o přečtení, bob ji uvidí a alice dostane potvrzení" width="100%">
</p>

## ✨ Funkce

| Funkce | Příkaz | Stav |
|---|---|---|
| Veřejný chat s oznámením příchodu a odchodu | text bez lomítka | ✅ |
| Seznam připojených uživatelů | `/list` | ✅ |
| Soukromá zpráva šifrovaná mezi klienty (ECDH P-256, AES-GCM), server vidí jen šifru | `/msg jméno text` | ✅ |
| Potvrzení o přečtení soukromé zprávy | `/msgr jméno text` | ✅ |
| Ověření klíčů porovnáním otisků mimo chat | `/fingerprint jméno` | ✅ |
| Změna jména za běhu, obsazené jméno server odmítne | `/nick nové` | ✅ |
| Místnosti, zprávy jen pro členy, prázdná místnost zaniká | `/join #x`, `/leave`, `/rooms`, `/msg #x text` | ✅ |
| Historie posledních 50 zpráv po přihlášení a vstupu do místnosti | automaticky | ✅ |
| Rate limiting: 5 zpráv/s, pak varování a ztlumení na 10 s | automaticky | ✅ |
| TLS se self-signed certifikátem a pinningem otisku | `server.pin`, `--pin` | ✅ |
| Přenos souboru do 1 MB po chuncích 64 kB s kontrolou SHA-256, uložení do `downloads/` | `/send jméno cesta` | ✅ |

Server je jediný zdroj pravdy o uživatelích, jménech a místnostech a chybný vstup od klienta neshodí server ani neodpojí ostatní.

## 🚀 Spuštění

Potřebuješ [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0).

Všechny příkazy spouštěj z kořene repozitáře (složka s `TcpChat.sln`). `dotnet run` nechává pracovní adresář tam, odkud ho spustíš, a server s klientem si přes něj předávají otisk certifikátu.

```powershell
dotnet build
dotnet run --project Server
dotnet run --project Client
```

Server spusť jednou, klienta v každém dalším terminálu. Bez argumentů poslouchá server na portu `6464` a klient se připojí na `127.0.0.1 6464`. Klient se zeptá na jméno (1 až 32 znaků: písmena bez diakritiky, číslice, `_` a `-`). Testy spustíš příkazem `dotnet test`.

### Certifikát a otisk (`server.pin`)

Spojení je šifrované TLS. Při prvním startu server vygeneruje self-signed certifikát `server.pfx` a vypíše varování, že klienti potřebují nový otisk. Při každém startu vypíše SHA-256 otisk certifikátu (64 hex znaků) a zapíše ho do `server.pin`. Oba soubory vznikají v pracovním adresáři serveru a jsou v `.gitignore`.

Klient přijme jen certifikát s tímto otiskem, jiný odmítne dřív, než cokoli pošle:

- **Stejný adresář jako server:** klient si otisk přečte ze `server.pin` sám, stačí `dotnet run --project Client`.
- **Jiný adresář nebo jiný počítač:** otisk z výpisu serveru (nebo z jeho `server.pin`) předej v `--pin`, třeba `dotnet run --project Client -- 192.168.1.20 6464 --pin 3f9a…` (celých 64 znaků, dvojtečky se ignorují).

Když klient otisk nemá, nepřipojí se a napíše, kde ho najít. Když otisk nesouhlasí, vypíše očekávaný i skutečný otisk a skončí. Smazáním `server.pfx` server při dalším startu vytvoří nový certifikát s novým otiskem.

> [!TIP]
> Když ve VS Code s rozšířením C# Dev Kit hlásí `dotnet` chybu `MSB4062` (`System.Runtime, Version=10.0.0.0`), rozšíření v terminálu zapíná krok, který potřebuje .NET 10. V každém novém terminálu nejdřív spusť `$env:EnableProjectDataOnBuild = "false"`, nebo doinstaluj .NET 10 SDK (`winget install Microsoft.DotNet.SDK.10`). Projekty dál cílí na .NET 9.

### Příkazy klienta

| Příkaz | Co dělá |
|---|---|
| `text` | zpráva do aktuálního kontextu (veřejný chat nebo místnost) |
| `/msg jméno text` | soukromá zpráva |
| `/msgr jméno text` | soukromá zpráva s potvrzením o přečtení |
| `/msg #místnost text` | zpráva do místnosti, ve které jsi |
| `/list` | připojení uživatelé |
| `/nick nové_jméno` | změna jména |
| `/join #místnost` | vstup do místnosti (vznikne, když neexistuje) |
| `/leave` | návrat do veřejného chatu |
| `/rooms` | seznam místností s počtem členů |
| `/send jméno cesta` | poslání souboru do 1 MB, příjemce ho najde ve složce `downloads/` ve svém pracovním adresáři |
| `/fingerprint jméno` | otisky klíčů pro ověření mimo chat |
| `/help` | nápověda |
| `/quit` | ukončení klienta |

## ⚙️ Konfigurace

Všechno se nastavuje argumenty příkazové řádky, proměnné prostředí projekt nepoužívá.

**Server:** `dotnet run --project Server -- [port] [volby]`

| Argument | Výchozí | Rozsah | Význam |
|---|---|---|---|
| `port` | `6464` | 1 až 65535 | port, na kterém server poslouchá |
| `--cert <cesta>` | `server.pfx` | | certifikát PFX, když neexistuje, server ho vygeneruje |
| `--max-line <bajty>` | `262144` | 131072 až 16777216 | maximální délka jednoho řádku zprávy |
| `--history <počet>` | `50` | 0 až 200 | počet zpráv historie na místnost |
| `--rate <zprávy/s>` | `5` | 1 až 40 | limit zpráv za sekundu na uživatele |
| `--warn-window <s>` | `30` | 1 až 3600 | okno, ve kterém druhé překročení ztlumí |
| `--mute <s>` | `10` | 1 až 3600 | délka ztlumení |
| `--max-file <bajty>` | `1048576` | 1 až 2097152 | limit velikosti přenášeného souboru |

**Klient:** `dotnet run --project Client -- [adresa] [port] [volby]`

| Argument | Výchozí | Význam |
|---|---|---|
| `adresa` | `127.0.0.1` | adresa serveru |
| `port` | `6464` | port serveru |
| `--pin <sha256>` | obsah `server.pin` | otisk certifikátu serveru, 64 hex znaků |
| `--max-file <bajty>` | `1048576` | limit velikosti souboru pro `/send`, 1 až 2097152 |

## 🧩 Jak to funguje

Klient a server si přes TLS posílají jednu zprávu na jeden řádek: JSON serializovaný z `Common.Message`, druh zprávy určuje pole `type`. Každý klient má na serveru vlastní `Session` s frontou odchozích zpráv. Uživatelé, místnosti a historie jsou ve sdílených objektech jen v paměti, po restartu serveru zmizí. Soukromé zprávy šifrují klienti mezi sebou, server přeposílá jen šifrovaný obsah. Soubory jdou přes server po chuncích a příjemce je uloží, jen když sedí SHA-256.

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

Podrobnosti popisují specy:

| Spec | Co pokrývá |
|---|---|
| [Protokol](docs/specs/protocol.md) | formát zprávy, typy, validace, limity |
| [Spojení a uživatelé](docs/specs/server-sessions.md) | přihlášení, jména, `/nick`, `/list`, fronta, ochrana proti zahlcení |
| [Veřejný chat, místnosti a historie](docs/specs/rooms-history.md) | doručování, `/join`, `/leave`, `/rooms`, historie |
| [Rate limiting](docs/specs/rate-limit.md) | limit zpráv, varování, ztlumení |
| [Soukromé zprávy a E2EE](docs/specs/private-e2ee.md) | výměna klíčů, šifrování, potvrzení, otisky |
| [Klient](docs/specs/client.md) | argumenty, příkazy, bezpečné zobrazení |
| [TLS](docs/specs/tls.md) | certifikát, pinning otisku |
| [Přenos souborů](docs/specs/file-transfer.md) | chunky, SHA-256, bezpečné uložení |

## 🕵️ Co vidí útočník na síti

Nástroj [`tools/Spy`](tools/Spy/Program.cs) stojí mezi klienty a serverem, všechno přeposílá beze změny a každý řádek vypíše. Protože spojení je v TLS, špion vidí jen nečitelné šifrované bajty, ani veřejný chat, ani jména. Klient přes něj projde, protože certifikát patří serveru a otisk sedí. Kdyby špion podstrčil vlastní certifikát, klient spojení odmítne.

```powershell
dotnet run --project Server
dotnet run --project tools/Spy -- 6465 127.0.0.1 6464
dotnet run --project Client -- 127.0.0.1 6465
```

Klienty, které chceš sledovat, připoj na port špiona (`6465`). Klient připojený přímo na `6464` jde kolem něj. Špion není součástí `TcpChat.sln` ani testů.

## 🛠️ Stack

<p>
  <img src="https://img.shields.io/badge/C%23-.NET%209-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" alt="C# a .NET 9">
  <img src="https://img.shields.io/badge/xUnit-testy-5C2D91?style=for-the-badge" alt="xUnit">
</p>

Jen standardní knihovna .NET: `System.Net.Sockets` (TCP), `System.Text.Json` (protokol), `System.Security.Cryptography` (ECDH, HKDF, AES-GCM, SHA-256) a `System.Net.Security` (TLS). Žádná databáze, žádné balíčky třetích stran v aplikaci.

## 📁 Struktura projektu

```text
Common/        protokol: Message, MessageType, MessageValidator, LineReader, Limits
Server/        server: ChatServer, Tls, Session, Router, UserRegistry, RoomManager,
               History, PrivateRelay, PendingReceipts, RateLimiter, FileRelay
Client/        klient: ChatClient, Tls, CommandParser, ConsoleView, ClientOptions
  E2ee/        šifrování soukromých zpráv: E2eeCrypto, KeyStore, PrivateMessenger
  Files/       přenos souborů: FileSender, FileReceiver, SafeFileName
Tests/         xUnit testy (unit i integrační se serverem na localhostu)
tools/Spy/     ukázkový odposlech provozu mezi klientem a serverem
docs/          požadavky, architektura, specy, rozhodnutí, úkoly
prompts/       prompty pro AI, složka pro každého autora
TcpChat.sln    solution: Common, Server, Client, Tests
```

## 👥 Autoři

- **Bohuslav Čermák:** základ projektu a protokol, přihlášení, veřejný chat a `/list`, klient, soukromé zprávy s E2EE, `/nick`, místnosti a historie, potvrzení o přečtení, rate limiting, první verze README a `tools/Spy`.
- **Filip Patrman:** TLS a `server.pin`, přenos souborů, dokončení README a ruční ověření spuštění.

Podrobně je to u jednotlivých úkolů v [`docs/TASKS.md`](docs/TASKS.md). Prompty pro AI má každý ve vlastní složce v [`prompts/`](prompts/README.md).

## 📚 Dokumentace

- [`CLAUDE.md`](CLAUDE.md): pravidla a příkazy pro práci v projektu.
- [`docs/REQUIREMENTS.md`](docs/REQUIREMENTS.md): co projekt musí umět.
- [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md): přehled a seznam speců.
- [`docs/specs/`](docs/specs/): jak fungují části projektu, funkce a toky.
- [`docs/DECISIONS.md`](docs/DECISIONS.md): důvody rozhodnutí.
- [`docs/TASKS.md`](docs/TASKS.md): úkoly a kdo je udělal.

## 🤖 Práce s Claude Code

Projekt používá [agentic workflow](https://github.com/bobcermak/agentic-workflow). Je celé v `.claude/` (skills, agenti, pravidla, šablony), takže po naklonování funguje bez instalace. Novou verzi workflow převezme `/update-workflow`.

Skills třetích stran obnovíš příkazem `npx skills install`.