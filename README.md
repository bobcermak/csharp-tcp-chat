<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset=".github/readme/banner-dark.svg">
  <img src=".github/readme/banner-light.svg" alt="TCP Chat: a C# console chat with rooms, history and end-to-end encrypted private messages" width="100%">
</picture>

<br>

A console chat in C# over TCP and TLS. The server and clients exchange public messages, end-to-end encrypted private messages and small files, and users can join rooms. Built as a school project at PSLIB (P4A, group 10) on top of the starter [pslib-studium/CSharpTcpChat](https://github.com/pslib-studium/CSharpTcpChat).

<a href="https://dotnet.microsoft.com/download/dotnet/9.0"><img src="https://img.shields.io/badge/.NET-9.0-512BD4?style=flat-square&logo=dotnet&logoColor=white" alt=".NET 9"></a>
<img src="https://img.shields.io/badge/C%23-console%20apps-512BD4?style=flat-square" alt="C# console apps">
<img src="https://img.shields.io/badge/tests-xUnit-5C2D91?style=flat-square" alt="xUnit tests">
<img src="https://img.shields.io/badge/E2EE-ECDH%20%2B%20AES--GCM-2EA043?style=flat-square" alt="E2EE with ECDH and AES-GCM">
<img src="https://img.shields.io/badge/transport-TLS-2EA043?style=flat-square" alt="TLS transport">

[Getting started](#-getting-started) • [Features](#-features) • [How it works](#-how-it-works) • [What an attacker sees](#-what-an-attacker-on-the-network-sees) • [Documentation](#-documentation)

</div>

---

<p align="center">
  <img src=".github/readme/terminal.svg" alt="Two clients in terminals: alice sends bob a private message with a read receipt, bob reads it and alice gets the receipt" width="100%">
</p>

> [!NOTE]
> The client's user interface and the project documentation in `docs/` are in Czech. The code, comments and this README are in English.

## ✨ Features

| Feature | Command | Status |
|---|---|---|
| Public chat with join and leave announcements | text without a slash | ✅ |
| List of connected users | `/list` | ✅ |
| Private messages encrypted between clients (ECDH P-256, AES-GCM), the server only sees ciphertext | `/msg name text` | ✅ |
| Read receipts for private messages | `/msgr name text` | ✅ |
| Key verification by comparing fingerprints out of band | `/fingerprint name` | ✅ |
| Changing your nickname on the fly, the server rejects taken names | `/nick new` | ✅ |
| Rooms, messages go only to members, an empty room disappears | `/join #x`, `/leave`, `/rooms`, `/msg #x text` | ✅ |
| History of the last 50 messages after login and after joining a room | automatic | ✅ |
| Rate limiting: 5 messages/s, then a warning and a 10 s mute | automatic | ✅ |
| TLS with a self-signed certificate and fingerprint pinning | `server.pin`, `--pin` | ✅ |
| File transfer up to 1 MB in 64 kB chunks with a SHA-256 check, saved to `downloads/` | `/send name path` | ✅ |

The server is the single source of truth about users, names and rooms, and malformed input from a client never crashes the server or disconnects anyone else.

## 🚀 Getting started

You need the [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0).

Run every command from the repository root (the folder with `TcpChat.sln`). `dotnet run` keeps the working directory you start it from, and the server and client share the certificate fingerprint through it.

```powershell
dotnet build
dotnet run --project Server
dotnet run --project Client
```

Start the server once and a client in each additional terminal. Without arguments the server listens on port `6464` and the client connects to `127.0.0.1 6464`. The client asks for a name (1 to 32 characters: ASCII letters, digits, `_` and `-`). Run the tests with `dotnet test`.

### Certificate and fingerprint (`server.pin`)

The connection is encrypted with TLS. On first start the server generates a self-signed certificate `server.pfx` and warns that clients need the new fingerprint. On every start it prints the SHA-256 fingerprint of the certificate (64 hex characters) and writes it to `server.pin`. Both files are created in the server's working directory and are listed in `.gitignore`.

The client accepts only a certificate with this fingerprint and rejects any other before it sends anything:

- **Same directory as the server:** the client reads the fingerprint from `server.pin` itself, `dotnet run --project Client` is enough.
- **Different directory or another machine:** pass the fingerprint from the server's output (or its `server.pin`) with `--pin`, for example `dotnet run --project Client -- 192.168.1.20 6464 --pin 3f9a…` (all 64 characters, colons are ignored).

Without a fingerprint the client does not connect and says where to find one. When the fingerprint does not match, it prints the expected and the actual fingerprint and exits. Deleting `server.pfx` makes the server create a new certificate with a new fingerprint on the next start.

> [!TIP]
> If `dotnet` reports error `MSB4062` (`System.Runtime, Version=10.0.0.0`) in VS Code with the C# Dev Kit extension, the extension enables a build step in the terminal that needs .NET 10. In each new terminal run `$env:EnableProjectDataOnBuild = "false"` first, or install the .NET 10 SDK (`winget install Microsoft.DotNet.SDK.10`). The projects still target .NET 9.

### Client commands

| Command | What it does |
|---|---|
| `text` | message to the current context (public chat or room) |
| `/msg name text` | private message |
| `/msgr name text` | private message with a read receipt |
| `/msg #room text` | message to a room you are in |
| `/list` | connected users |
| `/nick new_name` | change your name |
| `/join #room` | join a room (created if it does not exist) |
| `/leave` | go back to the public chat |
| `/rooms` | list of rooms with member counts |
| `/send name path` | send a file up to 1 MB, the recipient finds it in `downloads/` in their working directory |
| `/fingerprint name` | key fingerprints for out-of-band verification |
| `/help` | help |
| `/quit` | quit the client |

## ⚙️ Configuration

Everything is set with command-line arguments, the project does not read environment variables.

**Server:** `dotnet run --project Server -- [port] [options]`

| Argument | Default | Range | Meaning |
|---|---|---|---|
| `port` | `6464` | 1 to 65535 | port the server listens on |
| `--cert <path>` | `server.pfx` | | PFX certificate, generated if it does not exist |
| `--max-line <bytes>` | `262144` | 131072 to 16777216 | maximum length of one message line |
| `--history <count>` | `50` | 0 to 200 | number of history messages per room |
| `--rate <messages/s>` | `5` | 1 to 40 | message limit per second per user |
| `--warn-window <s>` | `30` | 1 to 3600 | window in which a second violation mutes |
| `--mute <s>` | `10` | 1 to 3600 | mute duration |
| `--max-file <bytes>` | `1048576` | 1 to 2097152 | file size limit for transfers |

**Client:** `dotnet run --project Client -- [address] [port] [options]`

| Argument | Default | Meaning |
|---|---|---|
| `address` | `127.0.0.1` | server address |
| `port` | `6464` | server port |
| `--pin <sha256>` | contents of `server.pin` | server certificate fingerprint, 64 hex characters |
| `--max-file <bytes>` | `1048576` | file size limit for `/send`, 1 to 2097152 |

## 🧩 How it works

The client and server send one message per line over TLS: JSON serialized from `Common.Message`, where the `type` field says what kind of message it is. Each client has its own `Session` on the server with a queue of outgoing messages. Users, rooms and history live in shared objects in memory only and are gone after a server restart. Private messages are encrypted between clients, the server only relays ciphertext. Files travel through the server in chunks and the recipient saves them only when the SHA-256 matches.

```mermaid
flowchart LR
  subgraph Client
    CLI[ConsoleView + CommandParser] --> CC[ChatClient]
    CC --> PM[E2EE: PrivateMessenger, KeyStore]
    CC --> FT[Files: FileSender, FileReceiver]
  end
  subgraph Server
    CS[ChatServer + TLS] --> SES[Session: queue, rate limit]
    SES --> RT[Router]
    RT --> RR[RoomRouter -> RoomManager + History]
    RT --> PR[PrivateRelay]
    RT --> FR[FileRelay]
    SES --> REG[UserRegistry]
  end
  CC <-- "TLS, JSON lines (Common.Message)" --> CS
```

The details are in the specs (in Czech):

| Spec | What it covers |
|---|---|
| [Protocol](docs/specs/protocol.md) | message format, types, validation, limits |
| [Connections and users](docs/specs/server-sessions.md) | login, names, `/nick`, `/list`, queue, flood protection |
| [Public chat, rooms and history](docs/specs/rooms-history.md) | delivery, `/join`, `/leave`, `/rooms`, history |
| [Rate limiting](docs/specs/rate-limit.md) | message limit, warning, mute |
| [Private messages and E2EE](docs/specs/private-e2ee.md) | key exchange, encryption, receipts, fingerprints |
| [Client](docs/specs/client.md) | arguments, commands, safe display |
| [TLS](docs/specs/tls.md) | certificate, fingerprint pinning |
| [File transfer](docs/specs/file-transfer.md) | chunks, SHA-256, safe saving |

## 🕵️ What an attacker on the network sees

The [`tools/Spy`](tools/Spy/Program.cs) tool sits between the clients and the server, forwards everything unchanged and prints every captured block. Because the connection uses TLS, the spy sees only unreadable encrypted bytes (it prints their size and the first bytes in hex), neither the public chat nor the names. The client still gets through because the certificate belongs to the server and the fingerprint matches. If the spy presented its own certificate, the client would refuse the connection.

```powershell
dotnet run --project Server
dotnet run --project tools/Spy -- 6465 127.0.0.1 6464
dotnet run --project Client -- 127.0.0.1 6465
```

Connect the clients you want to watch to the spy's port (`6465`). A client connected directly to `6464` bypasses it. The spy is not part of `TcpChat.sln` or the tests.

## 🛠️ Stack

<p>
  <img src="https://img.shields.io/badge/C%23-.NET%209-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" alt="C# and .NET 9">
  <img src="https://img.shields.io/badge/xUnit-tests-5C2D91?style=for-the-badge" alt="xUnit">
</p>

Only the .NET standard library: `System.Net.Sockets` (TCP), `System.Text.Json` (protocol), `System.Security.Cryptography` (ECDH, HKDF, AES-GCM, SHA-256) and `System.Net.Security` (TLS). No database and no third-party packages in the application.

## 📁 Project structure

```text
Common/        protocol: Message, MessageType, MessageValidator, LineReader, Limits
Server/        server: ChatServer, Tls, Session, Router, UserRegistry, RoomManager,
               History, PrivateRelay, PendingReceipts, RateLimiter, FileRelay
Client/        client: ChatClient, Tls, CommandParser, ConsoleView, ClientOptions
  E2ee/        private message encryption: E2eeCrypto, KeyStore, PrivateMessenger
  Files/       file transfer: FileSender, FileReceiver, SafeFileName
Tests/         xUnit tests (unit and integration tests against a server on localhost)
tools/Spy/     demo eavesdropper on the traffic between client and server
docs/          requirements, architecture, specs, decisions, tasks (in Czech)
prompts/       AI prompts, one folder per author (in Czech)
TcpChat.sln    solution: Common, Server, Client, Tests
```

## 👥 Authors

- **Bohuslav Čermák:** project base and protocol, login, public chat and `/list`, client, E2EE private messages, `/nick`, rooms and history, read receipts, rate limiting, the first version of the README and `tools/Spy`.
- **Filip Patrman:** TLS and `server.pin`, file transfer, finishing the README and manual verification.

Details are in the individual tasks in [`docs/TASKS.md`](docs/TASKS.md). Each author's AI prompts are in their own folder in [`prompts/`](prompts/README.md).

## 📚 Documentation

The documentation is in Czech.

- [`CLAUDE.md`](CLAUDE.md): rules and commands for working on the project.
- [`docs/REQUIREMENTS.md`](docs/REQUIREMENTS.md): what the project must do.
- [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md): overview and list of specs.
- [`docs/specs/`](docs/specs/): how the parts, features and flows of the project work.
- [`docs/DECISIONS.md`](docs/DECISIONS.md): reasons behind decisions.
- [`docs/TASKS.md`](docs/TASKS.md): tasks and who did them.

## 🤖 Working with Claude Code

The project uses an [agentic workflow](https://github.com/bobcermak/agentic-workflow). It lives entirely in `.claude/` (skills, agents, rules, templates), so it works right after cloning without installing anything. `/update-workflow` pulls in a newer version of the workflow.

Restore third-party skills with `npx skills install`.