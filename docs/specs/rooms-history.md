# Veřejný chat, místnosti a historie

Jak server doručuje zprávy do veřejného chatu a místností, jak fungují místnosti, historie a oznámení o příchodu a odchodu. Nepatří sem soukromé zprávy (private-e2ee) a soubory (file-transfer).

Stav: platí. Vazby: žádné.
Kód: `Server/RoomRouter.cs`, `Server/RoomManager.cs`, `Server/Room.cs`, `Server/History.cs`. Požadavky: FR-001, FR-006, FR-009.

## Jak funguje

- Veřejný chat je místnost jako ostatní (vnitřní název prázdný, nezaniká). Každá relace je právě v jedné místnosti, po přihlášení ve veřejném chatu. Veškeré členství, doručování a historie jsou v `RoomManager` pod **jedním zámkem**, takže přidání člena, přehrání historie a nová zpráva se nikdy nepromíchají.
- Vstup do místnosti (`EnterPublic` po přihlášení, `Join`, `Leave`): v zámku přidá člena, pošle mu `context` (u veřejného chatu bez `target`), pak historii místnosti (v původním pořadí, `history = true`) a ostatním členům `system` „X přišel/přišla.“ (u veřejného chatu po přihlášení „X se připojil/a.“). Historie se posílá při každém vstupu, i při návratu do veřejného chatu přes `leave`.
- Odchod z místnosti (`Exit` při odpojení, uvnitř `Join` a `Leave`): v zámku odebere člena, ostatním pošle „X odešel/odešla.“ (při odpojení „X se odpojil/a.“). Místnost (kromě veřejné) bez členů zaniká i s historií. `RoomManager` je jediné místo, kde vznikají oznámení o příchodu a odchodu.
- `chat` bez `target`: `sender` nastaví `Session` jménem relace, `RoomRouter` zprávu předá `RoomManager.Broadcast`. Ten z ní sestaví novou zprávu jen s poli `type`, `id`, `sender`, `target` a `content` (ostatní pole od klienta zahodí, aby nešla nafouknout historie), v zámku ji uloží do historie a vloží do fronty všem členům místnosti odesílatele (i jemu, aby viděl, že prošla). Zpráva se serializuje jednou pro všechny příjemce.
- `chat` s `target = #room`: povoleno jen, když je odesílatel v té místnosti; jinak `error` „Nejsi v místnosti #x.“.
- `join #room`: název podle protocol (malá písmena převádí už klient). Když místnost neexistuje, vznikne. Odchod z předchozí a vstup do nové proběhnou v jednom zámku. `join` do místnosti, kde už je: `system` „Už jsi v místnosti #x.“ s `refId` žádosti.
- `leave`: v místnosti odchod a vstup do veřejného chatu v jednom zámku. Ve veřejném chatu `error` „Nejsi v žádné místnosti, jsi ve veřejném chatu.“.
- `rooms`: `items` se všemi místnostmi kromě veřejné ve tvaru `#x (3)`, seřazeno podle názvu. Bez místností prázdný seznam.

## Data

- `RoomManager`: slovník název → `Room` (členové, historie), jeden zámek pro všechno.
- `History`: kruhový buffer posledních N zpráv `chat` (výchozí 50, `--history 0` historii vypne) pro každou místnost včetně veřejné. Ukládají se jen zprávy `chat`, ne systémové, soukromé ani souborové. Jen v paměti.

## Stavy

Místnost: `neexistuje` → (první `join`) `aktivní` → (poslední člen odešel) `neexistuje`. Veřejný chat je stále `aktivní`.

## Chyby a výpadky

- Neplatný název místnosti, `leave` mimo místnost, zpráva do cizí místnosti: `error` žadateli.
- Doručení jen vkládá do front (`TryWrite`). Plná fronta příjemce jen zruší jeho token (server-sessions), iterace přes členy se nemění a odesílatel pokračuje. Odebrání člena dělá až `Exit` z tasku jeho relace.
- Restart: místnosti a historie zmizí.

## Konfigurace

- `--history <počet>`: velikost historie na místnost, výchozí 50, povoleno 0 až 200. Horní mez drží přehrání historie hluboko pod limity odchozí fronty (1000 zpráv, 4 MB, spec server-sessions), aby nový člen nebyl odpojen jako pomalý klient.