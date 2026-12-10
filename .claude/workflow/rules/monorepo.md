## Režim: monorepo
Víc modulů v jednom repu. Každý modul má ve své složce vlastní `CLAUDE.md` a `docs/`. Kořenový `CLAUDE.md` popisuje produkt, společné principy a názvosloví.

## Architektura systému
Všechno, co je mezi moduly, je ve složce `{{SYSTEM_DOCS}}`. Přečti si její `README.md` (tabulka modulů), `CLAUDE.md` (pravidla zápisu) a stránku dotčeného modulu vždy, když se změna dotkne komunikace s jiným modulem.

Modul, na kterém pracuješ, je ten, v jehož složce jsou měněné soubory. Když změna sahá do víc modulů, řekni to uživateli a navrhni ji v každém modulu zvlášť.

**Co kam patří.** Test: kdyby se to změnilo, musel by o tom vědět jiný modul? Pokud ano, patří to do `{{SYSTEM_DOCS}}` a v modulu na to jen odkážeš (`{{SYSTEM_DOCS}}/modules/<modul>.md#<rozhraní>`). Do docs modulu to nekopíruj.
- Do architektury: endpointy, témata, pole a jejich význam, idempotence a verze, kdo co vlastní, chování při výpadku, které vidí jiné moduly, principy pro všechny moduly, rozhodnutí, která se týkají víc modulů (`{{SYSTEM_DOCS}}/DECISIONS.md`, záznamy `A-xxx`).
- Do modulu: jak modul rozhraní používá uvnitř (limity, opakování, mapování na vlastní stavy, reakce na chyby), ve specu toku, který rozhraní používá.

**Zápis.** Stránku svého modulu upravuj přímo podle `{{SYSTEM_DOCS}}/CLAUDE.md`. Nové a změněné rozhraní má stav `návrh` a neber ho jako hotový fakt. Rozhraní jiného modulu neměň: co od něj potřebuješ, připiš do `Otevřené otázky` na jeho stránce a řekni uživateli, kterých modulů se to týká.