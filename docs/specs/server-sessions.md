# Spojení a uživatelé

Jak server přijímá spojení, přihlašuje uživatele, drží registr jmen, mění jména, odpojuje a chrání se před zahlcením. Nepatří sem směrování zpráv (rooms-history, private-e2ee, file-transfer), oznámení o připojení a odpojení (rooms-history) ani TLS handshake (tls).

Stav: platí. Vazby: žádné.
Kód: `Server/Program.cs`, `Server/ServerOptions.cs`, `Server/SessionLimits.cs`, `Server/ChatServer.cs`, `Server/Session.cs`, `Server/UserRegistry.cs`, `Server/Router.cs`. Požadavky: FR-001, FR-003, FR-004, FR-012, NFR-001.

## Jak funguje

1. `ChatServer` poslouchá na portu (výchozí 6464), pro každé přijaté spojení provede TLS handshake (spec tls) a spustí `Session` jako samostatný task. Výjimka v jedné relaci nikdy neopustí její task a chyba při přijetí jednoho spojení nezastaví přijímání dalších.
2. `Session` čte řádky přes `LineReader`, deserializuje a validuje (spec protocol). První zpráva musí být `hello` do 10 s, jinak se spojení zavře.
3. Přihlášení:
   - Server zkusí importovat `publicKey` jako SubjectPublicKeyInfo. Klíč musí být celý spotřebovaný a na pojmenované křivce P-256 (explicitní parametry křivky se odmítají). Neplatný klíč: `error` a zavření.
   - Jméno se ověří (spec protocol) a atomicky zaregistruje v `UserRegistry`. Neplatné nebo obsazené jméno: `error` a zavření, ostatní nic nevidí.
   - Úspěch: `welcome` s kanonickým jménem (vloží se do fronty ještě pod zámkem registru, takže před ním relace nedostane žádné `nickChanged`), pak vstup do veřejného chatu přes `RoomManager.EnterPublic` (ten v jednom kroku pošle `context`, historii a oznámí příchod, spec rooms-history).
   - Po zamítnutém přihlášení server další řádky už nečte, takže druhé `hello` ve stejném zápisu nic nezaregistruje.
4. Hlavní smyčka: zpráva projde ochranou proti zahlcení a rate limiterem (spec rate-limit), pak ji `Router` podle `type` předá jedné třídě: `list` a `nick` řeší `Session`, `chat`/`join`/`leave`/`rooms` `RoomRouter`, `private`/`receipt`/`keyRequest` `PrivateRelay`, `file*` `FileRelay`. `Router` sám nic nedělá, jen deleguje, aby každá funkce měla vlastní soubor.
5. `list`: odpověď `list` s `items` = seřazená kanonická jména všech přihlášených.
6. `nick`: neplatné nebo prázdné jméno odmítne už validace (spec protocol). Pak `UserRegistry.TryRename(relace, nové)` pod zámkem registru přesune záznam na nové jméno a nastaví ho relaci. Selhání má `error` jen žadateli: jméno patří jiné relaci („Jméno X je obsazené.“), jméno je přesně stejné jako dosavadní („Už se jmenuješ X.“). Změna jen velikosti písmen vlastního jména je povolená. Úspěch: veřejný klíč a kontext zůstávají a všem přihlášeným včetně žadatele se ještě pod zámkem pošle `nickChanged` (`content` = staré, `target` = nové), takže souběžná přejmenování vidí všichni ve stejném pořadí. Zprávy, které už jsou na cestě, mohou nést staré jméno.
7. Odpojení (EOF, chyba IO, příliš dlouhý řádek, plná fronta, zahlcení): kdokoli může relaci jen **požádat o ukončení** (`RequestClose`): nastaví příznak a zrušení jejího `CancellationToken` pošle do thread poolu, takže volající, který drží zámek `RoomManager`, nikdy nespustí úklid cizí relace. Smyčka čtení po požadavku už žádnou zprávu nezpracuje. Úklid dělá výhradně vlastní task relace, mimo cizí zámky, právě jednou: odregistrování jména, `RoomManager.Exit` (oznámení odchodu), zrušení přenosů souborů (`FileRelay`), uzavření fronty, počkání na writer nejdéle 2 s, zavření spojení. Před zavřením server pošle FIN a nejvýš 1 s zahazuje nepřečtený vstup, aby zavření s nepřečtenými daty neposlalo RST a klient nepřišel o poslední `error`.

Zápis do klienta:
- Každá `Session` má frontu odchozích zpráv (`Channel<Message>`) a jeden writer task, který z ní zapisuje do proudu. Ostatní relace jen vkládají do fronty (`TryWrite`), nikdy nepíšou do proudu přímo.
- Fronta je omezená počtem (1000 zpráv) i odhadem bajtů (4 MB). Když se do ní nedá vložit, vkládající jen zruší token té relace (pomalý klient) a pokračuje.
- Chyba a zavření (obsazené jméno, dlouhý řádek): `error` se vloží do fronty, fronta se uzavře (`Complete`) a spojení se zavře až po vyprázdnění nebo po 2 s.

Ochrana proti zahlcení: všechny řádky od klienta (i ty, které rate limit nepočítá, a neplatné řádky) mají hrubý strop 50 za klouzavou sekundu. Překročení = `error` „Příliš mnoho zpráv…“ a odpojení odesílatele.

## Data

- `UserRegistry`: slovník jméno → `Session` (`StringComparer.OrdinalIgnoreCase`) pod jedním zámkem, jen v paměti. `TryAdd` nastaví relaci jméno pod zámkem, `Remove` odebere jméno jen tehdy, když patří téže relaci, `Names` vrací jména seřazená bez ohledu na velikost písmen. `FindWithName` vrací relaci i její jméno najednou pod zámkem, aby souběžné přejmenování nevrátilo jiné jméno, než pod kterým se relace našla. Jméno relace se mění jen pod zámkem registru.
- `Session`: kanonické jméno, veřejný klíč E2EE, aktuální kontext, rate limiter, odchozí fronta, `CancellationTokenSource`.

## Stavy

`čeká na hello` → `přihlášena` → `odpojuje se` → `ukončena`. Zprávy ve stavu `odpojuje se` se už nezpracovávají a do fronty se nic nevkládá.

## Chyby a výpadky

- Neplatná zpráva: `error` odesílateli, relace pokračuje (NFR-001).
- Příliš dlouhý řádek, IO chyba, plná fronta, zahlcení: odpojí se jen tento klient. Odesílatel broadcastu, při kterém se fronta jiného klienta zaplnila, pokračuje.
- Souběžné `nick` na stejné jméno: zámek registru, uspěje právě jeden.
- Restart serveru: všechny relace a stav zmizí, klienti vidí odpojení.

## Konfigurace

- Argumenty serveru (`ServerOptions`): `[port]` (výchozí 6464, 1 až 65535), `--cert <cesta>` (spec tls), `--max-line <bajty>` (výchozí 262144, spec protocol), `--history <počet>` (spec rooms-history), rate limit parametry (spec rate-limit), `--max-file <bajty>` (spec file-transfer).
- Neplatný nebo neznámý argument: chybová hláška a ukončení s kódem 1. Obsazený port: hláška a kód 1.
- Limity relace (`SessionLimits.Default`, z příkazové řádky se nemění, testy je zmenšují): čekání na `hello` 10 s, fronta 1000 zpráv a 4 MB, strop zahlcení 50 zpráv/s, čekání na writer při zavření 2 s, dočtení vstupu před zavřením 1 s.