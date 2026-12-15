---
name: setup-workflow
model: opus
description: Nastaví agentic workflow v projektu, do kterého ho nakopíroval /install-workflow. Zvolí režim (jeden projekt, monorepo, víc rep), založí docs a config, převede starou verzi a po krocích se schválením vyplní CLAUDE.md, požadavky, architekturu se specy a skills podle stacku. Jde spustit znovu a doplnit, co chybí. Spouští ho jen uživatel.
disable-model-invocation: true
argument-hint: [název projektu]
---

Nastavuješ workflow pro: $ARGUMENTS

Workflow je v projektu: skills v `.claude/skills/`, agent v `.claude/agents/`, pravidla, šablony a skripty v `.claude/workflow/` kořene repa. Šablony jsou v `.claude/workflow/templates/` (`project/` pro projekt nebo modul, `system/` pro architekturu systému). Když `.claude/workflow/` chybí, řekni, ať uživatel spustí `/install-workflow` z pluginu `workflow`, a skonči. Neměň kód projektu. Nic nezapisuj, dokud uživatel neschválí návrh daného kroku. Otázky klaď po menších skupinách, ke každé řekni, co doporučuješ a proč, a nevymýšlej si odpovědi. Otázky i schválení klaď nástrojem pro otázky s možnostmi (AskUserQuestion), aby uživatel odpovídal Enterem: doporučená možnost první s „(doporučeno)“, u schválení „Schválit“. Zvolená možnost je výslovné schválení. Do chatu se ptej, jen když nástroj není dostupný.

## 1. Průzkum
Zjisti a uživateli stručně ukaž:
- jestli existuje `.claude/workflow.json` (workflow už je nastavené, pokračuj krokem 5 a doplň jen to, co chybí),
- jestli je v repu **stará verze** (z doby před pluginem): poznáš ji podle `.claude/hooks/architecture-status.sh` nebo podle `.claude/workflow-sync-point` bez `.claude/workflow.json`,
- jestli je v repu kód a jaký stack (`bash .claude/workflow/scripts/detect-stack.sh "<kořen repa>"`),
- stav `CLAUDE.md`, `README.md` a `docs/`: šablona (obsahuje `workflow:setup-pending` nebo placeholdery `<...>`), vyplněné, nebo chybí,
- jestli vedle repa (`../`) leží repo architektury (složka s `modules/` a `DECISIONS.md`).

## 2. Režim
Zeptej se na režim a doporuč podle průzkumu (štítek `hint:monorepo`, složky `apps/`, `packages/`, `services/`, sousední repo architektury):
- **single (jeden projekt)**: vše v jednom repu, bez architektury systému. Nejjednodušší.
- **monorepo**: víc modulů v jednom repu. Každý modul má ve své složce vlastní `CLAUDE.md` a `docs/`, co je mezi nimi, je ve složce architektury (výchozí `docs/system`).
- **multirepo (víc rep)**: každý modul je samostatné repo, co je mezi nimi, je v samostatném repu architektury.

Podle režimu zjisti:
- monorepo: seznam modulů a jejich složky, složka architektury,
- multirepo: repo architektury (`owner/název`), větev (výchozí `main`), cesta k lokálnímu klonu (výchozí `../<název>`), název tohoto modulu. Když repo architektury ještě neexistuje, nabídni ho založit lokálně ze `templates/system/` (vytvoření repa na GitHubu jen na výslovnou žádost).

Dále zjisti jazyk dokumentace a kódu (výchozí: dokumentace česky, kód anglicky), délku sprintu (výchozí 14 dní), začátek a cíl prvního sprintu.

**Notion.** Nejdřív se zeptej, jestli chce uživatel zrcadlit úkoly do Notionu. Když ne, Notion úplně přeskoč: nepřipojuj ho, nic v něm nezakládej, klíč `notionTasksDatabase` do configu nedávej a řekni, že ho jde doplnit později skillem `/sync-notion`. Když ano:
- Zjisti, jestli jsou dostupné nástroje Notion MCP. Když ne, zkus server znovu připojit a jinak nabídni připojení podle skillu `sync-notion` (krok 2).
- Zeptej se, jestli má databázi úkolů vytvořit, nebo použít existující. U monorepa a víc rep doporuč jednu společnou s vlastností `Modul`. Novou databázi zakládej jen po výslovném souhlasu a na stránce, kterou uživatel vybere.
- Když se Notion připojit nepodaří, pokračuj bez něj a řekni, že ho jde doplnit později skillem `/sync-notion`.

## 3. Kostra
Navrhni, co se vytvoří, a po schválení to vytvoř. Existující soubory nepřepisuj, jen doplň, co chybí.
- `.claude/workflow.json` (plochý JSON, jen řetězce):
  ```json
  {
    "mode": "single | monorepo | multirepo",
    "name": "<název projektu nebo modulu: argument skillu, jinak název složky kořene repa>",
    "workflowRepo": "<repo workflow, ze kterého /update-workflow bere nové verze, výchozí bobcermak/agentic-workflow>",
    "docsLanguage": "<jazyk>",
    "systemDocs": "<jen monorepo, výchozí docs/system>",
    "architectureRepo": "<jen multirepo, owner/název>",
    "architectureBranch": "<jen multirepo, výchozí main>",
    "architecturePath": "<jen multirepo, relativní cesta ke klonu>",
    "sprintDays": "<délka sprintu ve dnech, výchozí 14>",
    "notionTasksDatabase": "<ID nebo URL databáze úkolů v Notionu, když je nastavená>",
    "model.<název skillu nebo agenta>": "<haiku | sonnet | opus | session, jen když projekt chce jiný než výchozí model z .claude/workflow/models.txt>"
  }
  ```
  Nepotřebné klíče vynech. Klíče `model.*` při setupu nezakládej, jen když o ně uživatel požádá.
- `.claude/workflow-sync-point`: jen hash commitu repa workflow, ze kterého jsou soubory v `.claude/workflow/`, bez konce řádku. Hash předá `/install-workflow`. Když setup běží samostatně a soubor chybí, nezakládej ho a řekni, že ho doplní `/update-workflow`. Existující hash neměň. V monorepu je jen v kořeni.
- `docs/TASKS.md` ze šablony doplň o první sprint: číslo 1, domluvené období a cíl.
- Jen když uživatel Notion chce: vytvoř databázi (jen když s vytvořením souhlasil), nebo zkontroluj existující, a po zápisu `docs/TASKS.md` spusť `sync-notion`. Bez Notionu tento bod vynech.
- Single: `templates/project/` do kořene repa (`CLAUDE.md`, `README.md`, `docs/`).
- Monorepo: `templates/project/` do složky každého modulu, `templates/system/` do složky architektury a kořenový `CLAUDE.md` jen se sekcemi `Produkt`, `Principy`, `Názvosloví`, `Jazyk` a seznamem modulů. `.claude/workflow.json` a celé workflow v `.claude/` jsou jen v kořeni.
- Multirepo: `templates/project/` do kořene repa. Když se zakládá repo architektury, `templates/system/` do jeho klonu.
- Hook: workflow je nainstalované **jen lokálně**, když `git check-ignore -q .claude/workflow/scripts/session-start.sh` skončí úspěšně. Pak je hook v `.claude/settings.local.json`, jinak v `.claude/settings.json`. Ověř, že tam je hook `SessionStart` s příkazem `f="$CLAUDE_PROJECT_DIR/.claude/workflow/scripts/session-start.sh"; [ -f "$f" ] && bash "$f" || true` (zapisuje ho `/install-workflow`). Když chybí nebo má starý tvar bez kontroly `[ -f "$f" ]`, navrhni ho doplnit nebo nahradit. U multirepo přidej do `permissions.allow` i `Bash(git -C * pull --ff-only)`.
- Multirepo: absolutní cestu ke klonu zapiš do `.claude/settings.local.json` jako `env.ARCHITECTURE_REPO` a do `permissions.additionalDirectories`.

## 4. Převod staré verze
Jen když průzkum našel starou verzi. Skills a agenta už přepsal `/install-workflow`. Ukaž, co se odstraní nebo změní, a po schválení to proveď:
- hook `architecture-status.sh` a jeho záznam v `.claude/settings.json`, řádek s `.claude/workflow-sync-point` v `.gitattributes`; stav teď hlásí hook `.claude/workflow/scripts/session-start.sh`,
- `.claude/workflow-sync-point`: starý hash ukazuje do repa původní šablony, přepiš ho hashem z kroku 3 (převedený projekt odpovídá aktuálním šablonám),
- z `CLAUDE.md` sdílené sekce, které teď dodávají pravidla v `.claude/workflow/rules/` (`Architektura systému`, `Dokumentace modulu`, `Změna rozhodnutí`, `Návrh a implementace`, `Git`),
- obsah specifický pro produkt (`Produkt`, `Principy`, `Názvosloví`, `Jazyk`) v `CLAUDE.md` zachovej v sekcích podle `templates/project/CLAUDE.md`,
- vlastní úpravy, které projekt ve starých skills udělal a které nové nemají (najdeš je v gitu, `git show HEAD:<cesta>`), ukaž uživateli a zeptej se, jestli je přenést do `CLAUDE.md` projektu nebo do nových skills.

`docs/` s obsahem modulu se nemění, jen `docs/TASKS.md` navrhni převést na sprinty: existující úkoly rozděl s uživatelem do sprintů nebo backlogu a ověř, že ID jdou bez mezer. Mezery v existující řadě nepřečíslovávej, jen je uživateli ukaž; nová ID pokračují od nejvyššího. Odhadni režim (stará verze = multirepo, repo architektury podle textu v `CLAUDE.md`).

## 5. Výběr obsahu
Ukaž stav souborů a zeptej se, co vyplnit: `CLAUDE.md`, `docs/REQUIREMENTS.md`, `docs/ARCHITECTURE.md` se specy, skills, nebo víc z nich. Pořadí je pevné: `CLAUDE.md`, `docs/REQUIREMENTS.md` (volitelný), `docs/ARCHITECTURE.md`, skills. Krok nejde udělat, dokud není hotový předchozí povinný krok. V monorepu postupuj po modulech.

Každý krok: **otázky** (co plyne z kódu nebo dokumentace, jen ověř) → **návrh** konkrétního obsahu (u vyplněného souboru navrhni konkrétní změny a zachovej, co platí) → **doptání** → **schválení** (zastav se, dotaz ani dílčí souhlas nejsou schválení) → **zápis**.

### CLAUDE.md
Zjisti: účel a co do projektu nepatří, produkt, principy platné pro celý projekt, kde a na čem běží, stack a příkazy pro testy, typy, lint a formát, klíčová rozhodnutí, pojmy, hlavní rizika (konkrétní situace, kde může projekt selhat).

Navrhni `CLAUDE.md` podle `templates/project/CLAUDE.md` bez řádku `workflow:setup-pending`, vyplněný `README.md` a příkazy ze sekce `Příkazy` do `permissions.allow` v `.claude/settings.json`.

### REQUIREMENTS.md
Zjisti klíčové chování z pohledu uživatelů, provozu a jiných modulů, měřitelné nefunkční požadavky, co je mimo rozsah a na jakých předpokladech požadavky stojí. Navrhni jen klíčové chování podle pravidel v `docs/REQUIREMENTS.md`. Po schválení dostanou požadavky, které kód už splňuje, stav `platí`, ostatní `schváleno`.

### ARCHITECTURE.md
Zjisti hlavní části a toky (kde jsou v kódu a data, která si předávají), jak funguje každá část (kroky, data, stavy, chyby a výpadky), co se nastavuje pro konkrétní nasazení, a v režimech monorepo a multirepo co modul poskytuje a používá a co se stane, když vypadne.

Navrhni:
- `docs/ARCHITECTURE.md`: krátký přehled s diagramem a tabulku speců, nejasnosti do `Otevřené otázky`,
- specy v `docs/specs/` podle `_template.md` pro každou část, funkci nebo tok, který stojí za vlastní popis; specy se nesmí překrývat,
- monorepo a multirepo: stránku `modules/<modul>.md` v architektuře systému podle `modules/_template.md`, všechna rozhraní ve stavu `návrh`, a řádek v tabulce v jejím `README.md`. Co modul potřebuje od rozhraní jiného modulu, navrhni do `Otevřené otázky` na jeho stránce.

Před schválením nech návrh zkontrolovat agentem `design-critic`. Prompt musí obsahovat celý návrh. Jednoznačné nálezy zapracuj, o těch, které mění rozhodnutí nebo rozsah, rozhodne uživatel. Shrň změny po kritice.

### Skills
Spusť skill `add-skills`.

## 6. Závěr
Uveď změněné soubory (u multirepo zvlášť v repu architektury), co zůstalo otevřené a jak dál:
- změny chování navrhuješ příkazem `/design <téma>`, schválený úkol implementuješ v novém chatu příkazem `/implement T-xxx`,
- `/update-workflow` převezme do tohoto projektu novou verzi workflow (skills, pravidla, šablony), jiných projektů se nedotkne,
- `/readme` vytvoří profesionální README s mockupy,
- u projektu s UI: `/visual-design` navrhne vzhled, který nepůsobí šablonovitě, a `/interactions` odezvu tlačítek,
- `/create-skill` udělá z opakovaného postupu vlastní skill projektu (agent ho nabízí i sám),
- `/create-agent` udělá z opakovaného samostatného úkolu (recenze, průzkum, testy) vlastního subagenta projektu (agent ho nabízí i sám),
- `/sync-notion` dorovná úkoly v Notionu (běží i samo po každé změně úkolů),
- každý skill a agent workflow má svůj model (Opus na návrh, Sonnet na implementaci, Haiku na Notion); jiný model stačí říct v chatu, například „implement chci na Opusu“,
- `/check-architecture` hlídá, že fakta mezi moduly jsou na správném místě (monorepo, multirepo).

Připomeň commit; u multirepo nejdřív repo architektury, pak modul. Při lokální instalaci řekni, že soubory workflow v `.gitignore` se necommitují, commituje se jen dokumentace projektu.