# Požadavky

Co projekt musí umět.

- Nadpis záznamu je pouze ID (`## FR-001`, `## NFR-001`); název je v poli `Název`.
- Nové ID = nejvyšší existující ID stejného typu + 1. ID nepřečíslovávej a nepoužívej znovu.
- Akceptační kritéria jsou pod svým požadavkem (`AC-001.1`) a nemají vlastní stav. Každý FR má aspoň jedno. Kritérium má podmínky, očekávaný výsledek a konkrétní způsob ověření.
- NFR musí jít změřit: hodnota a podmínky měření. Když je měření v popisu, kritérium nepotřebuje. Hodnota bez podmínek měření je otevřená otázka, ne požadavek.
- Stavy: `návrh` → `schváleno` → `platí`; později `nahrazeno FR-xxx` nebo `zrušeno` s důvodem. `schváleno` znamená, že to kód ještě nedělá. `platí` znamená, že kritéria jsou ověřená v dokončeném úkolu. Požadavek ve stavu `návrh` se při zrušení jeho úkolu smaže.
- Hodnota specifická pro zákazníka, instalaci nebo prostředí v požadavku není, je v konfiguraci: „konfigurovatelné, výchozí X“. Kritérium uvede, s jakou hodnotou se ověřuje.
- Požadavek, o kterém musí vědět jiný modul (odezva rozhraní, idempotence, chování při výpadku), patří do architektury systému k rozhraní, kterého se týká (jen v režimech monorepo a víc rep). Tady na něj jen odkaž.
- Oprava chyby ani refaktoring nový požadavek nezakládají.

## Vzor záznamu (není požadavek, nevyčerpává ID)

```markdown
## FR-001

- Název: Stručný lidský název.
- Popis: Co projekt dělá z pohledu uživatele, provozu nebo jiného modulu.
- Původ: Kdo nebo co požadavek vzneslo (uživatel, T-xxx, D-xxx).
- Stav: návrh
- Schváleno: (po schválení) RRRR-MM-DD, kdo.
- AC:
  - AC-001.1: Podmínky: výchozí stav nebo vstup. Výsledek: pozorovatelné chování. Ověření: test, postup nebo měření.

## NFR-001

- Název: Stručný lidský název.
- Popis: Měřitelná vlastnost: hodnota a podmínky měření.
- Původ: Kdo nebo co požadavek vzneslo.
- Stav: návrh
- Schváleno: (po schválení) RRRR-MM-DD, kdo.
- AC: (jen když měření není v popisu)
```

## Mimo rozsah

- GUI, webový klient, perzistence (databáze, historie po restartu), účty s heslem.
- Ukládání a historie soukromých zpráv, šifrování zpráv v místnostech.
- Přenos souborů do místností a soubory nad limit.

## Předpoklady

- Server i klienti běží na .NET 9 ve stejné síti, jen pro výuku.
- Uživatelé si otisky klíčů a certifikátu předají mimo chat (osobně).

## Záznamy

## FR-001

- Název: Připojení a veřejný chat
- Popis: Klient se připojí k serveru, zadá jméno a jeho zprávy bez příkazu dostanou všichni v jeho aktuálním kontextu (veřejný chat nebo místnost). Ostatní vidí oznámení o připojení a odpojení.
- Původ: zadání (základ CSharpTcpChat)
- Stav: schváleno
- Schváleno: 2026-12-10, Bohuslav Čermák.
- AC:
  - AC-001.1: Podmínky: připojení A a B. Výsledek: zpráva od A se zobrazí u B jako „A: text“, odpojení A ohlásí B systémovou zprávou. Ověření: integrační test se serverem na localhostu.
  - AC-001.2: Podmínky: přihlášení s prázdným nebo obsazeným jménem. Výsledek: chyba a odpojení, ostatní nic nevidí. Ověření: integrační test.
  - AC-001.3: Podmínky: klient přestane číst a jeho odchozí fronta se zaplní. Výsledek: server odpojí jen jeho, ostatní chatují dál. Ověření: integrační test.

## FR-002

- Název: Soukromá zpráva (whisper)
- Popis: `/msg jméno text` doručí celý text (víc slov) jen danému uživateli.
- Původ: zadání
- Stav: schváleno
- Schváleno: 2026-12-10, Bohuslav Čermák.
- AC:
  - AC-002.1: Podmínky: A pošle `/msg B ahoj jak se máš`. Výsledek: B vidí „A (soukromě): ahoj jak se máš“, C nic. Ověření: integrační test.
  - AC-002.2: Podmínky: neexistující příjemce. Výsledek: A dostane chybu „Uživatel X není připojen“. Ověření: integrační test.

## FR-003

- Název: Seznam uživatelů
- Popis: `/list` vrátí jména všech připojených uživatelů.
- Původ: zadání
- Stav: schváleno
- Schváleno: 2026-12-10, Bohuslav Čermák.
- AC:
  - AC-003.1: Podmínky: připojení A, B, C, A pošle `/list`. Výsledek: A dostane seznam A, B, C. Ověření: integrační test.

## FR-004

- Název: Změna jména
- Popis: `/nick nové` změní jméno během relace a oznámí změnu ostatním. Obsazené nebo prázdné jméno server zamítne.
- Původ: zadání
- Stav: schváleno
- Schváleno: 2026-12-10, Bohuslav Čermák.
- AC:
  - AC-004.1: Podmínky: A pošle `/nick Alice`. Výsledek: ostatní vidí „A je nyní Alice“, `/list` ukazuje Alice, soukromé zprávy na Alice dojdou. Ověření: integrační test.
  - AC-004.2: Podmínky: `/nick B`, když B je připojen, nebo prázdné jméno. Výsledek: chyba jen u A, jméno se nemění. Ověření: integrační test.
  - AC-004.3: Podmínky: dva klienti současně `/nick X`. Výsledek: právě jeden uspěje. Ověření: unit test registru uživatelů.

## FR-005

- Název: Potvrzení o přečtení
- Popis: `/msgr jméno text` pošle soukromou zprávu s žádostí o potvrzení. Klient příjemce po zobrazení automaticky pošle potvrzení a odesílatel uvidí „B si přečetl/a zprávu“.
- Původ: zadání
- Stav: schváleno
- Schváleno: 2026-12-10, Bohuslav Čermák.
- AC:
  - AC-005.1: Podmínky: A pošle `/msgr B text`. Výsledek: B zprávu vidí a A dostane potvrzení s odkazem na tu zprávu. Ověření: integrační test.
  - AC-005.2: Podmínky: obyčejná `/msg`. Výsledek: potvrzení se neposílá. Ověření: integrační test.

## FR-006

- Název: Historie při přihlášení
- Popis: Nový uživatel po přihlášení dostane posledních 50 veřejných zpráv, po vstupu do místnosti posledních 50 zpráv místnosti. Soukromé zprávy se neukládají. Počet konfigurovatelný, výchozí 50.
- Původ: zadání
- Stav: schváleno
- Schváleno: 2026-12-10, Bohuslav Čermák.
- AC:
  - AC-006.1: Podmínky: 60 veřejných zpráv, pak se připojí C. Výsledek: C dostane zprávy 11 až 60 ve správném pořadí. Ověření: integrační test s výchozí hodnotou 50.
  - AC-006.2: Podmínky: proběhla soukromá zpráva. Výsledek: v historii není. Ověření: unit test.

## FR-007

- Název: Rate limiting
- Popis: Uživatel smí poslat nejvýš 5 zpráv za sekundu (všechny druhy kromě potvrzení o přečtení a chunků souboru, ty mají vlastní limit velikosti). První překročení: zpráva zahozena a varování. Další překročení do 30 s: ztlumení na 10 s, během něj server zprávy odmítá s informací o zbývající době. Limity konfigurovatelné, výchozí 5/s, 30 s a 10 s.
- Původ: zadání
- Stav: schváleno
- Schváleno: 2026-12-10, Bohuslav Čermák.
- AC:
  - AC-007.1: Podmínky: 6 zpráv během 1 s. Výsledek: 5 doručeno, 6. zahozena, odesílatel dostane varování. Ověření: unit test s řízeným časem a výchozími hodnotami.
  - AC-007.2: Podmínky: druhé překročení do 30 s. Výsledek: ztlumení na 10 s, potom zprávy opět projdou. Ověření: unit test s řízeným časem a výchozími hodnotami.
  - AC-007.3: Podmínky: klient posílá potvrzení o přečtení bez odpovídající soukromé zprávy, nebo víc než 50 zpráv za sekundu jakéhokoli druhu. Výsledek: potvrzení server zahodí, při překročení 50 zpráv/s odpojí odesílatele, ostatní uživatelé nic nedostanou a zůstanou připojeni. Ověření: integrační test.

## FR-008

- Název: TLS
- Popis: Spojení klient-server běží přes TLS se self-signed certifikátem serveru. Klient přijme jen certifikát s nastaveným SHA-256 otiskem (pinning). Cesta k certifikátu a otisk se zadávají v konfiguraci, README popisuje vygenerování.
- Původ: zadání
- Stav: schváleno
- Schváleno: 2026-12-10, Bohuslav Čermák.
- AC:
  - AC-008.1: Podmínky: správný otisk. Výsledek: klient se připojí a chat funguje. Ověření: integrační test.
  - AC-008.2: Podmínky: jiný certifikát nebo otisk. Výsledek: klient spojení odmítne s chybou a nic nepošle. Ověření: integrační test.

## FR-009

- Název: Místnosti
- Popis: `/join #room` přepne uživatele do místnosti (založí ji, když neexistuje), `/leave` vrátí do veřejného chatu, `/rooms` vypíše místnosti a počty členů, `/msg #room text` pošle zprávu do místnosti, ve které uživatel je. Zpráva bez příkazu jde do aktuálního kontextu. Uživatel je vždy v jednom kontextu. Prázdná místnost zaniká.
- Původ: zadání
- Stav: schváleno
- Schváleno: 2026-12-10, Bohuslav Čermák.
- AC:
  - AC-009.1: Podmínky: A a B v #x, C ve veřejném chatu. Výsledek: zprávu A v #x vidí B, ne C. Ověření: integrační test.
  - AC-009.2: Podmínky: `/rooms`, `/leave`. Výsledek: seznam místností s počty, po `/leave` A píše do veřejného chatu. Ověření: integrační test.
  - AC-009.3: Podmínky: `/msg #y text`, když A není v #y. Výsledek: chyba. Ověření: integrační test.

## FR-010

- Název: E2EE soukromé zprávy
- Popis: Klienti si vymění veřejné klíče ECDH (P-256) přes server a soukromé zprávy šifrují AES-GCM (unikátní náhodný nonce na zprávu). Server přeposílá jen šifrovaný blob. `/fingerprint jméno` ukáže otisk klíče protějšku a klient upozorní, když se klíč známého uživatele změní.
- Původ: zadání
- Stav: schváleno
- Schváleno: 2026-12-10, Bohuslav Čermák.
- AC:
  - AC-010.1: Podmínky: A pošle B soukromou zprávu. Výsledek: B vidí text, na serveru (log, paměť zprávy) je jen šifrovaný obsah. Ověření: integrační test s kontrolou zpráv procházejících serverem.
  - AC-010.2: Podmínky: pozměněný ciphertext nebo tag. Výsledek: příjemce zprávu odmítne s varováním. Ověření: unit test.
  - AC-010.3: Podmínky: klíč B se změní. Výsledek: klient A zobrazí varování a nový otisk. Ověření: unit test.

## FR-011

- Název: Přenos malého souboru
- Popis: `/send jméno cesta` pošle soubor do max 1 MB (konfigurovatelné, výchozí 1 MB) po chuncích 64 kB s SHA-256 celého souboru. Příjemce ho uloží do složky `downloads/` pod očištěným názvem (bez cesty) a ověří kontrolní součet.
- Původ: zadání
- Stav: schváleno
- Schváleno: 2026-12-10, Bohuslav Čermák.
- AC:
  - AC-011.1: Podmínky: soubor 200 kB. Výsledek: příjemce má bajtově shodný soubor, obě strany vidí potvrzení. Ověření: integrační test.
  - AC-011.2: Podmínky: nesouhlasný SHA-256 nebo chybějící chunk. Výsledek: soubor se neuloží, obě strany vidí chybu. Ověření: unit test.
  - AC-011.3: Podmínky: název `..\..\x.exe`. Výsledek: uloží se jen jako `downloads/x.exe`. Ověření: unit test.
  - AC-011.4: Podmínky: soubor větší než limit (výchozí 1 MB). Výsledek: klient ho odmítne poslat. Ověření: unit test.
  - AC-011.5: Podmínky: odesílatel se odpojí uprostřed přenosu. Výsledek: příjemce dostane chybu a nic neuloží, server přenos zruší. Ověření: integrační test.
  - AC-011.6: Podmínky: klient už v tomto běhu přijal 20 souborů nebo 20 MB. Výsledek: další soubor odmítne s chybou pro odesílatele. Ověření: unit test.

## FR-012

- Název: Spuštění a nápověda
- Popis: Server bere port (výchozí 6464), klient adresu a port (výchozí 127.0.0.1 6464). Klient má `/help` se všemi příkazy. README popisuje spuštění.
- Původ: zadání
- Stav: schváleno
- Schváleno: 2026-12-10, Bohuslav Čermák.
- AC:
  - AC-012.1: Podmínky: spuštění serveru a klienta bez argumentů ve stejném pracovním adresáři, pak klienta s adresou, portem a `--pin`. Výsledek: klient se připojí na výchozí adresu s otiskem ze `server.pin` a na zadanou adresu se zadaným otiskem. Ověření: ruční postup z README.

## NFR-001

- Název: Odolnost serveru vůči špatnému vstupu
- Popis: Neplatný JSON, neznámý `Type` nebo řádek delší než 256 kB (konfigurovatelné, výchozí 256 kB) nikdy neshodí server. Špatný řádek se zahodí s chybou pro odesílatele, příliš dlouhý řádek odpojí jen jeho klienta. Měření: integrační test s výchozí hodnotou pošle všechny tři případy a ověří, že další klient dál chatuje.
- Původ: CLAUDE.md (Rizika)
- Stav: schváleno
- Schváleno: 2026-12-10, Bohuslav Čermák.