---
name: update-workflow
model: sonnet
description: Převezme do tohoto projektu novou verzi agentic workflow z jeho repa na GitHubu. Aktualizuje zkopírované skills, agenta, pravidla, skripty a šablony (vlastní úpravy projektu zachová) a změny šablon převede do dokumentace projektu. Na začátku ukáže jeden plán, po jediném schválení vše provede sám. Jiných projektů se nedotkne. Spouští ho jen uživatel.
disable-model-invocation: true
---

Přenášíš novou verzi workflow do tohoto projektu. Workflow je zkopírované v projektu (`.claude/skills/`, `.claude/agents/`, `.claude/workflow/`), takže se mění jen tento projekt. Soubory, které projekt vyplnil (`CLAUDE.md`, `docs/`, architektura systému, `.claude/workflow.json`), se mění jen podle schváleného plánu.

**Ptáš se jen jednou.** Nejdřív vše zjistíš a připravíš (kroky 1 až 3) bez zápisu a bez otázek, pak ukážeš jeden plán a počkáš na schválení (krok 4). Po schválení vše provedeš bez dalších dotazů (krok 5). Kde by ses jinak ptal, použij výchozí rozhodnutí z tohoto postupu a v plánu ho uveď, ať ho uživatel může změnit v té jediné odpovědi. Neměň kód projektu.

## 1. Příprava
- Přečti `.claude/workflow.json` a `.claude/workflow-sync-point`. Když `workflow.json` neexistuje, doporuč `/setup-workflow` a skonči. Když chybí `.claude/workflow/`, projekt používá workflow jako plugin: doporuč `/install-workflow` z pluginu `workflow` a skonči.
- Repo workflow je `workflowRepo` z `.claude/workflow.json`, výchozí `bobcermak/agentic-workflow`. Když klíč chybí, doplň ho do plánu. Hlavní větev zjisti přes GitHub.
- Když je tohle repo samotné repo workflow (`.claude-plugin/plugin.json` s názvem `workflow`), řekni to uživateli a skonči.
- Když GitHub není dostupný (`gh` ani GitHub MCP), řekni to uživateli a skonči.
- Zjisti, jestli je workflow nainstalované **jen lokálně**: `git check-ignore -q .claude/workflow/scripts/session-start.sh` skončí úspěšně. Pak je hook v `.claude/settings.local.json` místo `.claude/settings.json` a soubory workflow jsou v `.gitignore`.

Soubor z repa workflow v dané verzi načteš přes `gh api "repos/<repo>/contents/<cesta>?ref=<hash>" -H "Accept: application/vnd.github.raw"`, seznam souborů přes `gh api "repos/<repo>/git/trees/<hash>?recursive=1"`. Konce řádků při porovnání ignoruj.

**Cíl** je poslední commit hlavní větve repa workflow.

**Sync point.** `.claude/workflow-sync-point` obsahuje hash posledního commitu repa workflow, o kterém je v projektu rozhodnuto. Když soubor chybí nebo hash nejde v repu najít, projdi commity hlavní větve od nejnovějšího a porovnej šablony (`.claude/workflow/templates/`, ve starších commitech `.claude/templates/`) se strukturou souborů projektu (hlavičky a pravidla v `docs/*.md`, `docs/specs/_template.md`, sekce `CLAUDE.md`). Vezmi nejstarší commit, se kterým se struktura shoduje, a uveď ho v plánu. Když se nic neshoduje, vezmi nejbližší a v plánu ukaž rozdíly.

Najdi commity mezi sync pointem a cílem jen na první rodičovské linii: načti `gh api "repos/<repo>/commits?sha=<cíl>&per_page=100"` (další stránky přes `&page=N`) a jdi od cíle po `parents[0]`, dokud nenarazíš na sync point. Seřaď je od nejstaršího. Commity z vedlejších větví merge commitů do historie nepatří. Změny merge commitu ber z `gh api repos/<repo>/compare/<parents[0]>...<merge>`, změny ostatních commitů z `gh api repos/<repo>/commits/<hash>`. Když sync point na první rodičovské linii není, vezmi nejbližšího společného předka a uveď to v plánu. Když nové commity nejsou, řekni, že je projekt aktuální, a skonči.

Každý commit zařaď:
- **workflow**: mění `.claude/skills/`, `.claude/agents/` nebo `.claude/workflow/` (ve starších commitech `.claude/rules/`, `.claude/scripts/`, `.claude/hooks/`). Řeší krok 2.
- **projekt**: mění šablony nebo formát `.claude/workflow.json`, `.claude/workflow-sync-point` či hooku v `.claude/settings.json` (u lokální instalace v `.claude/settings.local.json`). Řeší krok 3. Commit může mít oba typy.
- **ostatní**: mění jen instalátor (`bootstrap/`, `.claude-plugin/`) nebo dokumentaci repa. V projektu není co dělat.

## 2. Soubory workflow
Porovnej soubory workflow ve třech verzích: v projektu, v sync pointu a v cíli. Soubory workflow jsou všechny soubory pod `.claude/skills/`, `.claude/agents/` a `.claude/workflow/`, které jsou v repu workflow v sync pointu nebo v cíli. Ostatní soubory v těchto složkách (například skills třetích stran ze `skills-lock.json`) nejsou workflow a nesahej na ně.

Řádek `model:` ve frontmatteru skills a agentů při porovnání ignoruj: zapisuje ho skript `apply-models.sh` podle `.claude/workflow/models.txt` a klíčů `model.<název>` v `.claude/workflow.json`, takže to není úprava projektu.

Každý soubor zařaď a urči výchozí akci:
- **aktuální**: v projektu je stejný jako v cíli. Nic.
- **aktualizovat**: v projektu je stejný jako v sync pointu. Přepíše se cílovou verzí.
- **nový**: v sync pointu není, v cíli je. Přidá se.
- **odstraněný**: v cíli není a v projektu je stejný jako v sync pointu. Smaže se.
- **upravený projektem**: v projektu se liší od sync pointu i od cíle (nebo sync point neznáš). Připrav sloučení: změny nové verze se převezmou, úprava projektu se zachová. Když se obě změny týkají stejného místa a nejdou spojit, vyhrává úprava projektu a změnu nové verze uveď v závěru.
- **projekt ho smazal**: v sync pointu byl, v projektu není. Nevrací se.

Jen lokálně: pro každou novou složku skillu v `.claude/skills/` a nového agenta v `.claude/agents/` připrav řádek do `.gitignore` (`.claude/skills/<název>/`, `.claude/agents/<soubor>`), když tam ještě není. U odstraněných ho připrav k odebrání.

## 3. Převod commitů typu projekt
Pro každý commit typu projekt (v pořadí od nejstaršího) přečti zprávu a diff a připrav konkrétní změny souborů projektu: v monorepu ve všech modulech, u víc rep i v repu architektury, když se mění šablony `system/`. Commity na sebe navazují, takže každý připravuj nad stavem po předchozím.
- Když commit mění strukturu záznamů (například v `docs/TASKS.md`), připrav i převod existujících záznamů.
- Když commit dokument ruší, převeď jen rozpracovaný obsah. Hotový obsah, který už je jinde, se smaže.
- Úpravy projektu v dotčených částech zachovej.
- Co nejde z existujícího obsahu odvodit, nevymýšlej: nech v souboru viditelnou značku `TODO(workflow)` s popisem, co doplnit, a uveď ji v závěru.

## 4. Plán a jediné schválení
Ukaž jeden přehled:
- sync point a cíl, počet nových commitů a jejich stručné shrnutí podle typu (hash, datum, zpráva),
- soubory workflow po skupinách z kroku 2 (u aktualizovaných stačí seznam, u sloučených jednou větou, co projekt upravil a co se převezme), u lokální instalace i řádky přidané do `.gitignore` a odebrané z něj,
- u každého commitu typu projekt: co mění a které soubory projektu se upraví, včetně převodu záznamů a mazání,
- výchozí rozhodnutí, která jsi udělal místo otázek (sync point, konflikty sloučení, místa s `TODO(workflow)`).

Pak se jednou zeptej, jestli plán provést, nástrojem pro otázky s možnostmi (AskUserQuestion), aby uživatel odpovídal Enterem: „Provést (doporučeno)“ a „Zrušit“. Zvolená možnost je výslovné schválení. Uživatel může v odpovědi cokoli vyřadit nebo změnit (například přeskočit commit nebo vrátit smazaný soubor). Plán uprav podle odpovědi a dál se neptej. Dotaz bez souhlasu není schválení: odpověz a zeptej se znovu.

## 5. Provedení a závěr
Po schválení proveď celý plán bez dalších dotazů: zapiš soubory workflow, spusť `bash .claude/workflow/scripts/apply-models.sh` (vrátí modely nastavené projektem), převeď commity typu projekt a nakonec zapiš do `.claude/workflow-sync-point` hash cíle (jen hash, bez konce řádku). Commity, které uživatel přeskočil, se tím berou jako rozhodnuté. Když se uprostřed něco nepovede (chyba `gh`, soubor nejde zapsat), zastav se a zapiš do sync pointu jen hash posledního commitu, jehož změny jsou v projektu celé. Příští spuštění pokračuje od něj.

Nic necommituj. Na závěr uveď aktualizované soubory workflow, sloučené soubory a co z nové verze se do nich nedostalo, převzaté a přeskočené commity, změněné soubory projektu, značky `TODO(workflow)`, modely změněné skriptem `apply-models.sh` a aktuální sync point. Řekni, že nové skills, agent a pravidla se načtou v novém sezení.
