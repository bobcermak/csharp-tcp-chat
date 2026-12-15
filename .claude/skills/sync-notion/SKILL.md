---
name: sync-notion
model: haiku
description: Zrcadlí úkoly a sprinty z docs/TASKS.md do Notion databáze projektu (TASKS.md je zdroj pravdy). Použij sám po každé změně úkolů, když má .claude/workflow.json klíč notionTasksDatabase, a když uživatel chce Notion aktualizovat nebo připojit.
argument-hint: [T-xxx ...]
---

Zrcadlíš úkoly do Notionu. Jen tyto úkoly (prázdné = všechny): $ARGUMENTS

Zdrojem pravdy je `docs/TASKS.md`. Do Notionu jen zapisuješ, nikdy z něj neměň `TASKS.md`. Když se Notion od souboru liší, přepiš Notion podle souboru.

## 1. Příprava
- Přečti `.claude/workflow.json`. Bez klíče `notionTasksDatabase` řekni, že Notion není nastavený, nabídni jeho nastavení (krok 2) a jinak skonči.
- Zjisti, jestli jsou dostupné nástroje Notion MCP (vyhledání, načtení stránky nebo databáze, vytvoření a úprava stránek). Když nejsou, postupuj podle kroku 2. Když se připojit nepodaří, řekni uživateli, že Notion není aktuální a že ho dohoní další spuštění tohoto skillu, a skonči. `TASKS.md` je platný i bez Notionu.

## 2. Připojení a databáze (jen když chybí)
**Připojení.** Zkus server Notion znovu připojit (u odpojeného serveru stačí zavolat některý jeho nástroj nebo ho najít přes vyhledání nástrojů). Když Notion MCP vůbec není nainstalovaný, nabídni uživateli jednu z možností a počkej:
- konektor Notion na claude.ai (Nastavení → Konektory), pak restart Claude Code,
- oficiální Notion MCP: `claude mcp add --transport http notion https://mcp.notion.com/mcp` a přihlášení přes `/mcp`.

**Databáze.** Zeptej se, jestli založit novou databázi `<projekt>: úkoly` na stránce, kterou uživatel vybere (najdi ji vyhledáním), nebo použít existující. V režimu multirepo nebo monorepo doporuč jednu společnou databázi pro všechny moduly. Databáze má vlastnosti:

| Vlastnost | Typ | Obsah |
|---|---|---|
| Název | title | `T-001 Název úkolu` |
| ID | rich text | `T-001` (podle něj se páruje) |
| Stav | select | `nezahajeno`, `dokonceno`, `blokovano`, `zruseno` |
| Sprint | select | `Sprint 1`, …, `Backlog` |
| Typ | select | `úkol`, `funkce`, `člověk` (ID s H) |
| Rodič | rich text | ID rodiče |
| Modul | select | `name` z `.claude/workflow.json` |
| Vazby | rich text | AC, D, FR |
| Cíl | rich text | pole `Cíl` |

Existující databázi zkontroluj a chybějící vlastnosti po souhlasu doplň. ID databáze (nebo URL) zapiš do `.claude/workflow.json` jako `notionTasksDatabase`.

## 3. Zrcadlení
1. Načti z `docs/TASKS.md` sprinty (číslo, období, cíl) a úkoly (ID, název, stav, sprint podle sekce, typ, rodič, vazby, cíl).
2. Načti z databáze stránky tohoto modulu (`Modul`) a spáruj je podle `ID`.
3. Úkol bez stránky vytvoř, stránku s jinými hodnotami uprav. Stránku, jejíž ID v souboru není, nemaž: nastav jí `Stav` na `zruseno` a uživateli to ohlas, protože ID se nemá ze souboru ztrácet.
4. Do těla stránky dej `Rozsah`, `Hotovo když` a `Ověření → Výsledek` jako prostý text a cestu k souboru (`docs/TASKS.md#t-001`).

Nezapisuj nic jiného než úkoly. Tajné údaje a obsah kódu do Notionu nepatří.

## 4. Závěr
Jednou větou uveď, kolik úkolů se vytvořilo, upravilo a které se nepodařilo zapsat.