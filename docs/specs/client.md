# Klient

Konzolový klient: argumenty, připojení, čtení vstupu, parsování příkazů a bezpečné zobrazení zpráv. Nepatří sem šifrování (private-e2ee), soubory (file-transfer) a TLS (tls), klient je jen volá.

Stav: platí. Vazby: žádné.
Kód: `Client/Program.cs`, `Client/ClientOptions.cs`, `Client/ChatClient.cs`, `Client/CommandParser.cs`, `Client/ConsoleView.cs`. Požadavky: FR-001 až FR-005, FR-009, FR-012.

## Jak funguje

1. Argumenty čte `ClientOptions`: `[host] [port] [--pin <sha256>] [--max-file <bajty>]` (výchozí 127.0.0.1 6464). `--pin` je 64 hex znaků, dvojtečky se ignorují. Neplatný argument: hláška s použitím a kód 1. Otisk certifikátu bere z `--pin`, jinak ze souboru `server.pin` v pracovním adresáři (spec tls). Bez platného otisku se ani neptá na jméno a skončí s kódem 1.
2. Zeptá se na jméno a opakuje dotaz, dokud jméno neodpovídá pravidlům (spec protocol). Připojí se (timeout 5 s), provede TLS handshake s kontrolou otisku (spec tls, timeout 10 s), pošle `hello` se jménem a veřejným klíčem. Čeká nejvýš 10 s na `welcome` (odtud vlastní kanonické jméno) nebo `error`. `error`, konec spojení nebo timeout: chyba a konec s kódem 1.
3. Dva souběžné tasky: čtení zpráv ze serveru a čtení konzole. Konec kteréhokoli ukončí klienta: `/quit` nebo konec vstupu s kódem 0, ztráta spojení (i neúspěšný zápis) s „Spojení se serverem ztraceno.“ a kódem 1. Klient sleduje vlastní jméno (`welcome`, `nickChanged`) a aktuální kontext (`context`).
4. `CommandParser` (čistá funkce, testovatelná) rozdělí vstup jen na potřebný počet částí, takže text zprávy zůstane celý:
   - bez `/`: `chat` do aktuálního kontextu,
   - `/msg jméno text`, `/msgr jméno text`: soukromá zpráva (spec private-e2ee),
   - `/msg #room text`: `chat` s `target = #room`,
   - `/list`, `/nick nové`, `/join #room`, `/leave`, `/rooms`,
   - `/send jméno cesta` (spec file-transfer), `/fingerprint jméno` (spec private-e2ee),
   - `/help`: vypíše všechny příkazy, `/quit`: ukončí klienta.
   - Neznámý příkaz, chybějící nebo nadbytečné argumenty, neplatné jméno či místnost a text delší než 2000 znaků: červená chyba s nápovědou, nic se neposílá. Název příkazu nerozlišuje velikost písmen, `/join room` doplní `#` a místnost převede na malá písmena.
   - `/msg jméno`, `/msgr` a `/fingerprint` předá `PrivateMessenger` (spec private-e2ee), `/send` předá `FileSender` a zprávy `fileStart`, `fileChunk`, `fileEnd` a `fileResult` od serveru `FileReceiver` a `FileSender` (spec file-transfer).
5. Zobrazení (`ConsoleView`): chat jako „A: text“, `system` žlutě, `error` červeně, soukromé zprávy purpurově jako „A (soukromě): text“, historie šedě, zprávy z místnosti s prefixem `[#room]`. Seznamy jako „Připojení uživatelé: …“ a „Místnosti: …“ (prázdný „Žádné místnosti.“), `nickChanged` jako „A je nyní Alice.“, `context` jako „Jsi v místnosti #x.“ nebo „Jsi ve veřejném chatu.“. Z každého textu od serveru (obsah, jména, názvy souborů) se před výpisem odstraní znaky kategorií Control, Format a oddělovače řádků a odstavců, po celých znacích Unicode včetně znaků mimo BMP (C0 a C1 včetně ESC, CR a LF, bidi, zero-width, tagy). Jiný uživatel tak nemůže podvrhnout systémovou zprávu ani měnit barvy.
6. Zápis na konzoli je pod zámkem, aby se výpisy z obou tasků nepromíchaly. Výstup je v UTF-8, přesměrovaný vstup (roura, soubor) se čte jako UTF-8. `ConsoleView` umí psát i do `TextWriter` bez barev, kvůli testům.

## Data

Vlastní kanonické jméno (aktualizuje se po `nickChanged`), aktuální kontext (podle `context`). Nic se neukládá na disk kromě přijatých souborů.

## Stavy

`připojuje se` → `čeká na welcome` → `přihlášen` → `odpojen`.

## Chyby a výpadky

- Server nedostupný nebo timeout: chyba a konec.
- Spojení spadne: „Spojení se serverem ztraceno“ a konec (bez automatického znovupřipojení).
- Neplatná zpráva od serveru: varování, pokračuje. Žádná výjimka ze zpracování jedné zprávy neukončí klienta, zpráva se jen přeskočí.

## Konfigurace

Argumenty `[host] [port] [--pin <sha256>] [--max-file <bajty>]`, výchozí 127.0.0.1 6464, pin ze `server.pin`, limit souboru 1 MB.