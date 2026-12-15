---
name: create-agent
model: sonnet
description: Navrhne a po schválení vytvoří nového subagenta projektu v .claude/agents/ pro úkol, který potřebuje vlastní čistý kontext nebo omezené nástroje (recenze bezpečnosti, kontrola migrací, psaní testů, průzkum velké části kódu jen pro čtení...). Použij sám, když opakovaně zadáváš stejný samostatný úkol, který zahlcuje kontext, když uživatel popíše takovou roli, nebo když řekne "udělej agenta", "vytvoř subagenta", nebo zavolá /create-agent.
argument-hint: [role nebo název agenta]
---

Vytváříš subagenta projektu: $ARGUMENTS

Agenta zapisuješ až po výslovném schválení návrhu. Dotaz ani dílčí souhlas nejsou schválení. Když tě k tomu vede opakovaný úkol a uživatel o agenta nežádal, nejdřív jednou větou nabídni, co by agent dělal, a pokračuj, jen když souhlasí. Otázky i schválení klaď nástrojem pro otázky s možnostmi (AskUserQuestion), doporučená možnost první s „(doporučeno)“. Do chatu se ptej, jen když nástroj není dostupný.

## 1. Je agent správná odpověď?
Subagent běží v samostatném kontextu, nevidí konverzaci a vrací jen výsledek. Hodí se, když úkol:
- čte hodně souborů nebo výstupu, který hlavní konverzace nepotřebuje (průzkum, logy, testy),
- má dát nezávislý pohled (recenze, kritika, bezpečnost),
- má mít méně nástrojů než hlavní agent (jen čtení).

Jinak:
- **Pravidlo, které platí vždy**, patří do `CLAUDE.md` projektu. Navrhni tam řádek a skonči.
- **Postup, který má běžet v hlavní konverzaci** (s otázkami na uživatele a schvalováním), je skill: použij `create-skill`.
- **Existující agent**: projdi `.claude/agents/*.md` a `~/.claude/agents/`. Když podobný agent už je, navrhni jeho rozšíření. Agenty workflow (`design-critic` a další z `.claude/agents/` dodané workflow) neupravuj, jejich změnu by přepsal nebo musel slučovat `/update-workflow`.
- **Jednorázový úkol** agenta nepotřebuje.

## 2. Podklady
Roli ber z toho, co se v projektu opravdu dělá: z konverzace, kódu, `docs/` a `CLAUDE.md`. Nic si nevymýšlej. Co z nich neplyne a mění výsledek, se zeptej (po menších skupinách, ke každé otázce řekni, co doporučuješ):
- kdy se má agent použít a kdo ho volá (agent sám, skill, jen uživatel),
- co dostane v promptu (agent konverzaci nevidí, takže prompt musí nést vše potřebné) a co vrací,
- nástroje: co nejméně. Recenzent a průzkum jen `Read, Grep, Glob` (případně `Bash` jen ke čtení), zápis jen agent, který opravdu píše,
- co nesmí udělat (zápis, commit, push, síť, mazání).

## 3. Návrh
Ukaž celý obsah agenta a cestu `.claude/agents/<název>.md` (v monorepu v kořeni repa):

```markdown
---
name: <název: malá písmena a spojovníky, role, nekoliduje s existujícím agentem>
description: <Co agent dělá. Kdy ho použít: konkrétní situace. Co musí obsahovat prompt. Podle tohoto textu hlavní agent pozná, kdy ho zavolat.>
tools: <výčet nástrojů, například Read, Grep, Glob>
model: <haiku, sonnet nebo opus>
---

<Kdo jsi a co je tvůj úkol, jednou nebo dvěma větami. Co nesmíš dělat.>

<Co si přečíst před prací: CLAUDE.md projektu, dotčené části docs/.>

## Postup
...

## Výstup
<Tvar výsledku: struktura, délka, jazyk podle sekce Jazyk v CLAUDE.md.>
```

Pravidla obsahu:
- Krátce a konkrétně: cesty a příkazy z projektu, žádné obecné rady.
- Vždy uveď `tools`. Bez něj agent dostane všechny nástroje hlavního agenta.
- Vždy uveď `model`, nejlevnější, který úkol zvládne: `haiku` na průzkum, hledání a jednoduché kontroly, `sonnet` na recenze, testy a běžný kód, `opus` jen na kritiku návrhu, bezpečnost a těžké ladění. Bez něj agent běží na modelu hlavního sezení.
- Výstup musí jít použít bez dalšího čtení: hlavní agent vidí jen výsledek, ne práci agenta.
- Žádné tajné údaje, tokeny, absolutní cesty z tohoto počítače, stahování a spouštění skriptů z internetu, URL mimo oficiální domény výrobců.
- Jazyk podle sekce `Jazyk` v `CLAUDE.md`, příkazy a kód beze změny. Žádné dlouhé pomlčky.

## 4. Schválení a zápis
Zastav se a počkej na výslovné schválení. Pak agenta zapiš. Když ho má volat existující skill projektu (ne skill workflow), navrhni do skillu krok, který ho zavolá.

Workflow je nainstalované **jen lokálně**, když `git check-ignore -q .claude/workflow/scripts/session-start.sh` skončí úspěšně. Pak se zeptej, jestli má agent jít do gitu, nebo zůstat jen na tomto počítači (pak navrhni řádek `.claude/agents/<název>.md` do `.gitignore`).

## 5. Závěr
Řekni, jak se agent používá (hlavní agent ho zavolá sám podle `description`, nebo ho uživatel vyžádá slovy „použij agenta <název>“), že je dostupný v novém sezení a jestli `.claude/agents/<název>.md` patří do gitu.
