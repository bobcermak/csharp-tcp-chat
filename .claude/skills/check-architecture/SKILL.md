---
name: check-architecture
model: opus
description: Porovná dokumentaci modulu s architekturou systému, najde duplicity, rozpory a fakty na špatném místě a po schválení uživatelem je přesune. Jen v režimech monorepo a víc rep. Spouští ho jen uživatel.
disable-model-invocation: true
---

Hledáš v dokumentaci modulu fakty, které patří do architektury systému, a přesouváš je tam, aby každý fakt byl jen na jednom místě.

Přečti `.claude/workflow.json`. V režimu `single` řekni uživateli, že projekt architekturu systému nemá, a skonči.

Neměň kód. Nic nezapisuj, dokud uživatel neschválí plán.

## 1. Příprava
Najdi architekturu systému podle pravidel workflow pro režim projektu (u víc rep aktualizuj klon). Přečti z ní `README.md`, `CLAUDE.md`, `DECISIONS.md`, stránku tohoto modulu a stránky modulů, se kterými komunikuje. V modulu přečti `CLAUDE.md`, `README.md`, `docs/REQUIREMENTS.md`, `docs/ARCHITECTURE.md`, `docs/specs/` a `docs/TASKS.md`. V monorepu se zeptej, který modul kontrolovat, nebo projdi všechny.

## 2. Nálezy
Každý fakt z dokumentace modulu projdi testem ze sekce `Architektura systému` pravidel workflow. Uživateli ukaž nálezy rozdělené podle typu:
- **Rozpor**: modul a architektura říkají o tomtéž něco jiného. Nerozhoduj sám, zeptej se, co platí.
- **Duplicita**: fakt je na obou místech. V modulu ho nahraď odkazem a nech jen vnitřní chování.
- **Na špatném místě**: fakt mezi moduly je jen v modulu. Přesuň ho na stránku tohoto modulu v architektuře, nové rozhraní ve stavu `návrh`. Když jde o rozhraní jiného modulu, přesuň ho do `Otevřené otázky` na jeho stránce.
- **Chybí rozhraní**: modul v kódu nebo ve specech poskytuje nebo používá rozhraní, které na jeho stránce není v `Poskytuje` nebo `Používá`, nebo je tam rozhraní, které modul už nepoužívá.
- **Chybí vnitřní chování**: rozhraní z `Používá` nemá spec, který popisuje, jak s ním modul zachází (limity, opakování, mapování na stavy, chyby).

Projdi i `docs/DECISIONS.md`. Záznam, který se týká víc modulů, navrhni přesunout: v `DECISIONS.md` architektury založ záznam `A-xxx` se stejným obsahem a původním datem a u záznamu v modulu změň jen stav na `Přesunuto do architektury A-xxx`. Text záznamu v modulu nepřepisuj.

Najdi i **visící návrhy**: návrhy v dokumentaci modulu, jejichž úkol (u specu z `Vazby`) je dokončený, zrušený nebo neexistuje. U každého se zeptej, jestli text přepsat na platný, nebo smazat.

U každého nálezu uveď místo na obou stranách a navrhovanou změnu.

## 3. Schválení a zápis
Zastav se a počkej na výslovné schválení. Dotaz ani dílčí souhlas nejsou schválení. Uživatel může schválit jen část nálezů. Pak schválené změny proveď.

## 4. Závěr
Uveď změněné soubory na obou stranách a moduly, kterých se změny v architektuře týkají. U víc rep připomeň, ať uživatel repo architektury commitne a pushne dřív než modul.