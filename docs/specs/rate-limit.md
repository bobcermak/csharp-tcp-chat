# Rate limiting

Omezení počtu zpráv od jednoho uživatele, varování a ztlumení. Nepatří sem limit délky řádku (protocol), hrubý strop proti zahlcení (server-sessions) ani limit velikosti souboru (file-transfer).

Stav: schváleno. Vazby: (doplní úkoly).
Kód: `Server/RateLimiter.cs`. Požadavky: FR-007.

## Jak funguje

- Každá relace má vlastní `RateLimiter` s injektovaným zdrojem času (`TimeProvider`), aby šel testovat bez čekání.
- Počítají se zprávy, které vytváří uživatel: `chat`, `private`, `nick`, `join`, `leave`, `list`, `rooms`, `fileStart`. Nepočítají se technické zprávy, které klient posílá sám: `receipt`, `keyRequest`, `fileChunk`, `fileEnd`, `fileResult`. Ty hlídá strop proti zahlcení (server-sessions) a kontroly ve specech private-e2ee a file-transfer.
- Klouzavé okno 1 s, do okna se zapisují jen propuštěné zprávy. Když je v okně už 5 zpráv, je to překročení.
- První překročení (žádné předchozí v posledních 30 s): zpráva zahozena, odesílatel dostane `system` varování.
- Další překročení do 30 s od předchozího: zpráva zahozena, uživatel ztlumen na 10 s, dostane `system` „Ztlumen na 10 s“.
- Během ztlumení: každá počítaná zpráva zahozena s `error` „Ztlumen ještě N s“, nejvýš jedna taková odpověď za sekundu.
- Po skončení ztlumení se okno vynuluje a zprávy opět procházejí.
- Systémové zprávy serveru limiter neomezuje.

## Data

Časy propuštěných zpráv v okně, čas posledního překročení, konec ztlumení. Jen v paměti relace.

## Stavy

`volný` → (překročení) `varován` → (překročení do 30 s) `ztlumen` → (po 10 s) `volný`. Ze stavu `varován` po 30 s bez překročení zpět `volný`.

## Chyby a výpadky

- Restart serveru nebo odpojení: stav zmizí, po novém připojení začíná `volný`. Opakované připojování kvůli obejití ztlumení se neřeší (mimo rozsah).
- Vložení více řádků najednou do konzole klienta: klient je posílá stejně jako ručně psané, proto je výchozí limit 5/s a první překročení jen varuje.

## Konfigurace

Argumenty serveru: `--rate <zprávy/s>` (výchozí 5), `--warn-window <s>` (výchozí 30), `--mute <s>` (výchozí 10).