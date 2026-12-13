# Přenos souborů

Posílání malých souborů jednomu uživateli po chuncích s kontrolou SHA-256. Nepatří sem šifrování (soubory nejsou E2EE, jen TLS, viz DECISIONS) ani zprávy do místností.

Stav: platí. Vazby: žádné.
Kód: `Client/Files/FileSender.cs`, `Client/Files/FileReceiver.cs`, `Client/Files/SafeFileName.cs`, `Server/FileRelay.cs`. Požadavky: FR-011.

## Jak funguje

Odesílatel (`/send B cesta`):
1. Cestu může dát do uvozovek. Ověří, že soubor existuje a má nejvýš limit (výchozí 1 MB), jinak chyba a nic nepošle.
2. Spočítá SHA-256 celého souboru, `chunkCount = ceil(velikost / 64 kB)` (prázdný soubor = 0 chunků), vygeneruje `fileId` (Guid).
3. Vypíše „Posílám soubor x (N kB) uživateli B.“ a pošle `fileStart` (`target`, `fileId`, `fileName` jen název bez cesty, `fileSize`, `sha256`, `chunkCount`), pak `fileChunk` s `chunkIndex` 0..n-1 a `data` (base64), nakonec `fileEnd`. Posílá bez prodlev. Proto je `--max-file` shora omezený (viz Konfigurace).
4. Neblokuje další příkazy a čeká na `fileResult` od příjemce nebo serveru, nejdéle 30 s od `fileEnd`. Když přijde `fileResult` s chybou nebo `error` či `system` s `refId` jeho `fileStart` (varování nebo ztlumení od rate limitu, neplatná zpráva) dřív, přestane posílat chunky a vypíše „Soubor x se neposlal, server přenos nepřijal.“. Výsledek vypíše jako „Soubor x doručen uživateli B.“ nebo „Soubor x se nepodařilo poslat: důvod“, timeout jako „Uživatel B nepotvrdil soubor x do 30 s.“.

Server (`FileRelay`):
- `fileStart` počítá rate limit. Zahozený `fileStart` dostane jen odpověď limiteru (spec rate-limit). Když ji limiter neposílá (zbytek dávky po varování, ztlumení nejvýš jedna odpověď za sekundu), odesílatel pošle chunky, server je zahodí jako zprávy neexistujícího přenosu a odesílatel po 30 s vypíše, že příjemce nepotvrdil.
- `fileStart`: příjemce musí být připojen, `fileSize` nejvýš limit serveru, `chunkCount` odpovídá velikosti (validátor), odesílatel smí mít najednou nejvýš 1 rozpracovaný přenos a `fileId` nesmí být obsazené. Zaeviduje přenos (fileId → odesílatel, příjemce, ohlášená velikost, přijaté bajty, čas poslední aktivity) a přepošle s `sender` odesílatele. Jinak `fileResult` s chybou a `refId` odesílateli. Stav příjemce kontroluje až po zaevidování pod stejným zámkem jako odpojení, takže příjemce, který se právě odpojuje, přenos hned zruší, nebo ho zruší úklid jeho odpojení.
- `fileChunk`, `fileEnd`: přenos musí existovat a patřit odesílateli, jinak zprávu zahodí (cizí klient tak nemůže zrušit cizí přenos). Když součet dekódovaných bajtů přesáhne `fileSize`, přenos zruší. Platné přepošle příjemci.
- `fileResult` od příjemce: přepošle odesílateli (s `sender` příjemce) a přenos odeviduje. `fileResult` od kohokoli jiného zahodí.
- Zrušení přenosu (víc dat, odpojení strany, 30 s bez aktivity): odeviduje ho a oběma stranám, které jsou připojené, pošle `fileResult` s `ok = false` a důvodem („Odesílatel se odpojil.“, „Příjemce se odpojil.“, „Přenos vypršel (30 s bez aktivity).“, „Odesílatel poslal víc dat, než ohlásil.“). Neaktivní přenosy kontroluje časovač každou sekundu, běží jen dokud nějaký přenos existuje.

Příjemce (`FileReceiver`):
1. `fileStart`: když `fileSize` přesahuje jeho limit nebo by překročil strop příjmu (20 souborů nebo 20 MB za běh klienta), hned odpoví `fileResult` s chybou. Do stropu se počítají uložené a rozpracované soubory, neúspěšný přenos svůj podíl vrátí. Jinak vytvoří buffer v paměti a zobrazí „A posílá soubor x (N kB).“. Přijímá automaticky.
2. `fileChunk`: uloží chunk podle indexu. Duplicitní, mimo rozsah nebo se špatnou velikostí (každý chunk kromě posledního má přesně 64 kB) = chyba přenosu.
3. `fileEnd`: zkontroluje, že má všechny chunky a SHA-256. Při úspěchu uloží soubor do `downloads/`:
   - `SafeFileName`: vezme jen část za posledním `/` nebo `\` (na každém systému), odstraní znaky neplatné ve Windows (`<>:"/\|?*`) a znaky kategorií Control, Format a oddělovače, ořízne mezery na začátku a tečky a mezery na konci, název delší než 200 znaků zkrátí se zachovanou příponou. Rezervované názvy Windows (`CON`, `PRN`, `AUX`, `NUL`, `CONIN$`, `CONOUT$`, `COM0`–`COM9`, `LPT0`–`LPT9`, `COM¹`–`COM³`, `LPT¹`–`LPT³`, i s příponou) dostanou prefix `_`, prázdný název → `file`.
   - Zápis přes `FileMode.CreateNew`. Když soubor existuje, zkouší `x (1).ext`, `x (2).ext`...
   - Ověří, že výsledná plná cesta leží uvnitř `downloads/`.
   - Pošle `fileResult` ok a zobrazí „Soubor x od A uložen do cesta.“.
4. Chyba (chybějící chunk, nesouhlasný SHA-256, timeout 30 s bez chunku, chyba zápisu): nic neuloží, pošle `fileResult` s chybou a zobrazí ji.
5. `fileResult` od serveru k přijímanému souboru (zrušení, například odpojení odesílatele): zahodí buffer, nic neuloží a zobrazí „Přenos souboru x od A zrušen: důvod“.

Klient předá každý `fileResult` příjemci i odesílateli, každý reaguje jen na svůj `fileId` (při poslání sobě samému tak zrušení vidí obě strany). Časové limity obou stran kontroluje časovač klienta každou sekundu.

## Data

- Server: rozpracované přenosy (jen metadata a počet bajtů, ne obsah), v paměti.
- Příjemce: buffer rozpracovaného souboru v paměti, hotové soubory ve `downloads/` v pracovním adresáři klienta, počítadlo přijatých souborů a bajtů.

## Stavy

Přenos: `ohlášen` → `přenáší se` → `ověřen a uložen` | `zrušen` (chyba, odmítnutí, timeout, odpojení).

## Chyby a výpadky

Viz kroky výše. Rozpracovaný soubor se nikdy nezapíše na disk. Odesílatel po chybě vypíše důvod.

## Konfigurace

- Limit velikosti souboru: výchozí 1 MB, server i klient `--max-file <bajty>` od 1 B do 2 MB (`Limits.MaxMaxFileBytes`). Horní mez drží celý přenos (nejvýš 32 chunků, `fileStart` a `fileEnd`, asi 3 MB v base64) pod stropem proti zahlcení 50 řádků/s a pod limitem odchozí fronty 4 MB (server-sessions). Rozdílné hodnoty jsou dovolené: přísnější strana přenos odmítne s chybou.
- Časové limity: 30 s bez aktivity na serveru (`SessionLimits.FileIdleTimeout`), 30 s bez chunku u příjemce, 30 s na `fileResult` u odesílatele.
- Strop příjmu na klienta: 20 souborů nebo 20 MB za běh (konstanta).
- Velikost chunku 64 kB (konstanta v `Common/Limits.cs`).
- Složka pro příjem: `downloads/` v pracovním adresáři klienta.