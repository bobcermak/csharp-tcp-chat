# TCP Chat

Konzolový chat v C# nad TCP: server a klienti si vyměňují textové zprávy, soukromé zprávy, místnosti a malé soubory. Nepatří sem GUI, webový klient, databáze ani uživatelské účty s heslem.

Architektura projektu: viz @docs/ARCHITECTURE.md

## Produkt
Školní projekt (PSLIB, P4A, skupina 10): rozšíření základu pslib-studium/CSharpTcpChat o funkce ze zadání. Dělají ho dva lidé, Bohuslav Čermák a Filip Patrman, a zadání vyžaduje záznam, kdo co udělal. Výstup je funkční server, konzolový klient a README se spuštěním.

## Principy
- Server je jediný zdroj pravdy o připojených uživatelích, jménech a místnostech. Klient nic z toho nepředpokládá.
- Server nikdy nevidí obsah E2EE soukromých zpráv, jen přeposílá zašifrovaný blob.
- Chybný nebo neznámý vstup od klienta nesmí shodit server ani odpojit ostatní.
- Adresa a port se zadávají argumenty příkazové řádky (server: port, výchozí 6464; klient: adresa a port, výchozí 127.0.0.1 6464). Nic z prostředí není napevno v kódu.
- Každý úkol má v `Poznámky` v docs/TASKS.md, kdo ho udělal.

## Klíčová rozhodnutí (neměnit bez domluvy)
- Protokol: jedna zpráva = jeden řádek JSON (UTF-8) serializovaný ze `Common.Message`. Druh zprávy určuje pole `Type`, ne text v `Content`.
- Klient zpracovává příkazy (`/msg`, `/list`, `/nick`, `/join`...) a posílá serveru typované zprávy.
- Stav serveru je jen v paměti procesu. Historie zpráv (posledních 50, veřejné a místnosti) se po restartu ztrácí.
- Projekt `Definitions` ze základu nepřebíráme.

## Názvosloví
- Uživatel: připojený klient s jedinečným jménem (nick).
- Whisper / soukromá zpráva: zpráva jednomu uživateli (`/msg jméno text`).
- Místnost (room): pojmenovaný kanál `#jméno`, broadcast jde jen jejím členům.
- Read receipt: potvrzení, které příjemce soukromé zprávy pošle zpět odesílateli po jejím zobrazení.
- Mute: dočasné ztišení uživatele po překročení rate limitu.
- Chunk: kus souboru (max 64 kB) při přenosu souboru, soubor se ověřuje SHA-256.

## Rizika
- Dva klienti současně zapisují do stejného `StreamWriter` nebo mění sdílený stav (nick, místnosti), zprávy se pomíchají nebo se ztratí uživatel.
- Klient se odpojí uprostřed zápisu nebo přenosu souboru a server spadne nebo nechá v paměti viset jeho stav.
- Změna jména (`/nick`) na existující nebo prázdné jméno, nebo souběžné přejmenování na stejné jméno.
- Klient posílá velké nebo neplatné řádky JSON (bez limitu délky), server zahltí paměť nebo vyhodí výjimku.
- Rate limit se dá obejít (např. přes soukromé zprávy, soubory nebo místnosti) nebo naopak blokuje systémové zprávy.
- TLS: klient přijme jakýkoli certifikát, nebo naopak self-signed nejde vůbec ověřit.
- E2EE: server nebo útočník podvrhne veřejný klíč (bez ověření otisku), nebo se nonce v AES-GCM použije dvakrát.
- Přenos souboru: chybějící nebo přeházené chunky, nesouhlasný SHA-256, soubor zapsaný mimo cílovou složku (cesta v názvu).
- Dva lidé upravují souběžně `ChatServer.cs` nebo `Message.cs` a vznikají konflikty.

## Stack
- C#, .NET 9, konzolové aplikace, solution `Common`, `Server`, `Client`, `Tests`.
- Jen standardní knihovna .NET (`System.Net.Sockets`, `System.Text.Json`, `System.Net.Security` pro TLS, `System.Security.Cryptography` pro ECDH, AES-GCM a SHA-256).
- Testy: xUnit.
- Běží lokálně na Windows, server na portu 6464.

## Příkazy
- Build: `dotnet build`
- Testy: `dotnet test`
- Typy: `dotnet build` (kompilátor, nullable zapnuté)
- Lint a formát: `dotnet format --verify-no-changes`
- Server: `dotnet run --project Server -- 6464`
- Klient: `dotnet run --project Client -- 127.0.0.1 6464`

## Styl kódu
- Výchozí styl dodávají pravidla workflow (komentáře jen jednořádkové nad velkými funkcemi, soubor bez prázdného řádku a znaku konce řádku na konci, importy oddělené od kódu prázdným řádkem). Sem patří jen odchylky a nástroje projektu: formátování `dotnet format`, jinak bez odchylek.

## Jazyk
- Kód a komentáře: angličtina.
- Dokumentace: čeština.