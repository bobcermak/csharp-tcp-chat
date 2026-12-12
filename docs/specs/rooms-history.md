# Veřejný chat, místnosti a historie

Jak server doručuje zprávy do veřejného chatu a místností, jak fungují místnosti, historie a oznámení o příchodu a odchodu. Nepatří sem soukromé zprávy (private-e2ee) a soubory (file-transfer).

Stav: schváleno. Vazby: T-006.
Kód: `Server/RoomRouter.cs`, `Server/RoomManager.cs`, `Server/Room.cs`, `Server/History.cs`. Požadavky: FR-001, FR-006, FR-009.

## Jak funguje

- Veřejný chat je místnost jako ostatní (vnitřní název prázdný, nezaniká). Každá relace je právě v jedné místnosti, po přihlášení ve veřejném chatu. Veškeré členství, doručování a historie jsou v `RoomManager` pod **jedním zámkem**, takže přidání člena, přehrání historie a nová zpráva se nikdy nepromíchají.
- `RoomManager.Enter(relace, místnost)`: v zámku přidá člena, pošle mu `context` (u veřejného chatu bez `target`), pak historii místnosti (v původním pořadí, `history = true`, návrh T-006) a ostatním členům `system` „X přišel/přišla.“ (u veřejného chatu po přihlášení „X se připojil/a.“).
- `RoomManager.Exit(relace, důvod)`: v zámku odebere člena, ostatním pošle „X odešel/odešla.“ (při odpojení „X se odpojil/a.“). Místnost (kromě veřejné) bez členů zaniká i s historií. Jediné místo, kde vznikají oznámení o příchodu a odchodu.
- `chat` bez `target`: `sender` nastaví `Session` jménem relace, `RoomRouter` zprávu předá `RoomManager.Broadcast`, který ji v zámku uloží do historie (návrh T-006) a vloží do fronty všem členům místnosti odesílatele (i jemu, aby viděl, že prošla). Zpráva se serializuje jednou pro všechny příjemce.
- `chat` s `target = #room`: povoleno jen, když je odesílatel v té místnosti; jinak `error` „Nejsi v místnosti #x.“.
- `join`, `leave`, `rooms`: zatím odpovídají `error` „Místnosti zatím nejsou k dispozici.“ (návrh T-006 níže je nahradí).
- `join #room`: název podle protocol, převod na malá písmena. Když místnost neexistuje, vznikne. Odchod z předchozí (`Exit`), vstup do nové (`Enter`). `join` do místnosti, kde už je: `system` „Už jsi v #x“.
- `leave`: v místnosti `Exit` a `Enter` do veřejného chatu. Ve veřejném chatu `error`.
- `rooms`: `items` se všemi místnostmi kromě veřejné a počtem členů, seřazeno podle názvu.

## Data

- `RoomManager`: slovník název → `Room` (členové, historie), jeden zámek pro všechno.
- `History`: kruhový buffer posledních N zpráv `chat` (výchozí 50) pro každou místnost včetně veřejné. Ukládají se jen zprávy `chat`, ne systémové, soukromé ani souborové. Jen v paměti.

## Stavy

Místnost: `neexistuje` → (první `join`) `aktivní` → (poslední člen odešel) `neexistuje`. Veřejný chat je stále `aktivní`.

## Chyby a výpadky

- Neplatný název místnosti, `leave` mimo místnost, zpráva do cizí místnosti: `error` žadateli.
- Doručení jen vkládá do front (`TryWrite`). Plná fronta příjemce jen zruší jeho token (server-sessions), iterace přes členy se nemění a odesílatel pokračuje. Odebrání člena dělá až `Exit` z tasku jeho relace.
- Restart: místnosti a historie zmizí.

## Konfigurace

- `--history <počet>`: velikost historie na místnost, výchozí 50.