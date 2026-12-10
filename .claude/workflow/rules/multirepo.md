## Režim: víc rep
Každý modul je samostatné repo. Všechno, co je mezi moduly, je jen v repu architektury `{{ARCH_REPO}}` (větev `{{ARCH_BRANCH}}`).

## Architektura systému
Přečti si jeho `README.md`, `CLAUDE.md` a stránku dotčeného modulu vždy, když se změna dotkne komunikace s jiným modulem.

**Co kam patří.** Test: kdyby se to změnilo, musel by o tom vědět jiný modul? Pokud ano, patří to do repa architektury a v modulu na to jen odkážeš (`modules/<modul>.md#<rozhraní>`). Do docs modulu to nekopíruj.
- Do architektury: endpointy, témata, pole a jejich význam, idempotence a verze, kdo co vlastní, chování při výpadku, které vidí jiné moduly, principy pro všechny moduly, otázky k rozhraní jiného modulu, rozhodnutí, která se týkají víc modulů (`DECISIONS.md`, záznamy `A-xxx`).
- Do modulu: jak modul rozhraní používá uvnitř (limity, opakování, mapování na vlastní stavy, reakce na chyby), ve specu toku, který rozhraní používá.

**Lokální klon.** S repem pracuješ v lokálním klonu, jehož cestu a stav hlásí sekce `Stav` níže.
- Cesta je v `env.ARCHITECTURE_REPO` v `.claude/settings.local.json`, jinak v `architecturePath` v `.claude/workflow.json`. Když tam klon není, zeptej se uživatele, kde je, nebo nabídni `git clone`. Absolutní cestu zapiš do `.claude/settings.local.json` jako `env.ARCHITECTURE_REPO` a do `permissions.additionalDirectories`.
- Když uživatel klon nechce, čti přes GitHub (MCP nebo `gh`) a změnu zapiš jako úkol `T-xxxH` v `docs/TASKS.md` s textem připraveným k vložení. Když není dostupný ani GitHub, řekni to uživateli.
- Před čtením i zápisem spusť `git -C <klon> pull --ff-only`. Když neprojde, nic nezapisuj a řekni to uživateli. Když jsou v klonu necommitnuté změny, které nejsou z tohoto sezení, zeptej se, jestli pokračovat.

**Zápis.** Stránku svého modulu upravuj přímo podle `CLAUDE.md` klonu. Nové a změněné rozhraní má stav `návrh` a neber ho jako hotový fakt. Rozhraní jiného modulu neměň: co od něj potřebuješ, připiš do `Otevřené otázky` na jeho stránce a řekni uživateli, kterých modulů se to týká. Na konci práce vypiš změněné soubory v repu architektury, navrhni commit message a připomeň, ať uživatel repo architektury commitne a pushne dřív než modul.