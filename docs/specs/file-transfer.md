# Přenos souborů

Posílání malých souborů jednomu uživateli po chuncích s kontrolou SHA-256. Nepatří sem šifrování (soubory nejsou E2EE, jen TLS, viz DECISIONS) ani zprávy do místností.

Stav: schváleno. Vazby: (doplní úkoly).
Kód: `Client/Files/FileSender.cs`, `Client/Files/FileReceiver.cs`, `Client/Files/SafeFileName.cs`, `Server/FileRelay.cs`. Požadavky: FR-011.

## Jak funguje

Odesílatel (`/send B cesta`):
1. Ověří, že soubor existuje a má nejvýš limit (výchozí 1 MB), jinak chyba a nic nepošle.
2. Spočítá SHA-256 celého souboru, `chunkCount = ceil(velikost / 64 kB)` (prázdný soubor = 0 chunků), vygeneruje `fileId` (Guid).
3. Pošle `fileStart` (`target`, `fileId`, `fileName` jen název bez cesty, `fileSize`, `sha256`, `chunkCount`), pak `fileChunk` s `chunkIndex` 0..n-1 a `data` (base64), nakonec `fileEnd`.
4. Čeká na `fileResult` od příjemce nebo serveru, nejdéle 30 s. Když přijde `fileResult` s chybou dřív, přestane posílat chunky.

Server (`FileRelay`):
- `fileStart`: příjemce musí být připojen, `fileSize` nejvýš limit serveru, `chunkCount` odpovídá velikosti, odesílatel smí mít najednou nejvýš 1 rozpracovaný přenos. Zaeviduje přenos (fileId → odesílatel, příjemce, ohlášená velikost, přijaté bajty, čas poslední aktivity) a přepošle. Jinak `fileResult` s chybou odesílateli.
- `fileChunk`, `fileEnd`: přenos musí existovat a patřit odesílateli, součet dekódovaných bajtů nesmí přesáhnout `fileSize`. Jinak zprávu zahodí; když přenos existuje, zruší ho. Platné přepošle.
- `fileResult` od příjemce: přepošle odesílateli a přenos odeviduje.
- Zrušení přenosu (chyba, odpojení strany, 30 s bez aktivity): odeviduje ho a oběma stranám, které jsou připojené, pošle `fileResult` s `ok = false` a důvodem.

Příjemce (`FileReceiver`):
1. `fileStart`: když `fileSize` přesahuje jeho limit nebo už vyčerpal strop příjmu (20 souborů nebo 20 MB za běh klienta), hned odpoví `fileResult` s chybou. Jinak vytvoří buffer v paměti a zobrazí „A posílá soubor x (N kB)“. Přijímá automaticky.
2. `fileChunk`: uloží chunk podle indexu, duplicitní nebo mimo rozsah = chyba přenosu.
3. `fileEnd`: zkontroluje, že má všechny chunky a SHA-256. Při úspěchu uloží soubor do `downloads/`:
   - `SafeFileName`: `Path.GetFileName`, odstranění neplatných a řídicích znaků, oříznutí teček a mezer na konci, rezervované názvy Windows (`CON`, `NUL`, `COM1`...) dostanou prefix `_`, prázdný název → `file`.
   - Zápis přes `FileMode.CreateNew`. Když soubor existuje, zkouší `x (1).ext`, `x (2).ext`...
   - Ověří, že výsledná plná cesta leží uvnitř `downloads/`.
   - Pošle `fileResult` ok a zobrazí cestu.
4. Chyba (chybějící chunk, nesouhlasný SHA-256, timeout 30 s bez chunku): nic neuloží, pošle `fileResult` s chybou a zobrazí ji.

## Data

- Server: rozpracované přenosy (jen metadata a počet bajtů, ne obsah), v paměti.
- Příjemce: buffer rozpracovaného souboru v paměti, hotové soubory ve `downloads/` v pracovním adresáři klienta, počítadlo přijatých souborů a bajtů.

## Stavy

Přenos: `ohlášen` → `přenáší se` → `ověřen a uložen` | `zrušen` (chyba, odmítnutí, timeout, odpojení).

## Chyby a výpadky

Viz kroky výše. Rozpracovaný soubor se nikdy nezapíše na disk. Odesílatel po chybě vypíše důvod.

## Konfigurace

- Limit velikosti souboru: výchozí 1 MB, server i klient `--max-file <bajty>`. Rozdílné hodnoty jsou dovolené: přísnější strana přenos odmítne s chybou.
- Strop příjmu na klienta: 20 souborů nebo 20 MB za běh (konstanta).
- Velikost chunku 64 kB (konstanta v `Common/Limits.cs`).
- Složka pro příjem: `downloads/` v pracovním adresáři klienta.