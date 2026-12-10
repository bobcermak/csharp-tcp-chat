# Klient

Konzolový klient: argumenty, připojení, čtení vstupu, parsování příkazů a bezpečné zobrazení zpráv. Nepatří sem šifrování (private-e2ee), soubory (file-transfer) a TLS (tls), klient je jen volá.

Stav: schváleno. Vazby: (doplní úkoly).
Kód: `Client/Program.cs`, `Client/ChatClient.cs`, `Client/CommandParser.cs`, `Client/ConsoleView.cs`. Požadavky: FR-001 až FR-005, FR-009, FR-012.

## Jak funguje

1. Argumenty: `[host] [port] [--pin <sha256>] [--max-file <bajty>]` (výchozí 127.0.0.1 6464). Otisk certifikátu bere z `--pin`, jinak ze souboru `server.pin` v pracovním adresáři (spec tls).
2. Zeptá se na jméno, připojí se (timeout 5 s), provede TLS, pošle `hello` se jménem a veřejným klíčem. Čeká na `welcome` (odtud vlastní kanonické jméno) nebo `error`.
3. Dva souběžné tasky: čtení zpráv ze serveru a čtení konzole. Konec kteréhokoli ukončí klienta.
4. `CommandParser` (čistá funkce, testovatelná) rozdělí vstup jen na potřebný počet částí, takže text zprávy zůstane celý:
   - bez `/`: `chat` do aktuálního kontextu,
   - `/msg jméno text`, `/msgr jméno text`: soukromá zpráva (spec private-e2ee),
   - `/msg #room text`: `chat` s `target = #room`,
   - `/list`, `/nick nové`, `/join #room`, `/leave`, `/rooms`,
   - `/send jméno cesta` (spec file-transfer), `/fingerprint jméno` (spec private-e2ee),
   - `/help`: vypíše všechny příkazy, `/quit`: ukončí klienta.
   - Neznámý příkaz nebo chybějící argumenty: červená chyba s nápovědou, nic se neposílá.
5. Zobrazení (`ConsoleView`): `system` žlutě, `error` červeně, soukromé zprávy purpurově s „(soukromě)“, historie šedě, zprávy z místnosti s prefixem `[#room]`. Z každého textu od serveru (obsah, jména, názvy souborů) se před výpisem odstraní řídicí znaky (znaky C0 včetně ESC, bidi a zero-width znaky), aby jiný uživatel nemohl podvrhnout systémovou zprávu nebo měnit barvy.
6. Zápis na konzoli je pod zámkem, aby se výpisy z obou tasků nepromíchaly.

## Data

Vlastní kanonické jméno (aktualizuje se po `nickChanged`), aktuální kontext (podle `context`). Nic se neukládá na disk kromě přijatých souborů.

## Stavy

`připojuje se` → `čeká na welcome` → `přihlášen` → `odpojen`.

## Chyby a výpadky

- Server nedostupný nebo timeout: chyba a konec.
- Spojení spadne: „Spojení se serverem ztraceno“ a konec (bez automatického znovupřipojení).
- Neplatná zpráva od serveru: varování, pokračuje. Žádná výjimka ze zpracování jedné zprávy neukončí klienta.

## Konfigurace

Argumenty `[host] [port] [--pin <sha256>] [--max-file <bajty>]`, výchozí 127.0.0.1 6464, pin ze `server.pin`, limit souboru 1 MB.