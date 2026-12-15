---
name: create-skill
model: sonnet
description: Navrhne a po schválení vytvoří nový skill projektu v .claude/skills/ z postupu, který se v projektu opakuje (nasazení, vydání verze, migrace, přidání endpointu, kontrola před commitem...). Použij sám, když stejný postup děláš podruhé, když uživatel popíše svůj opakovaný postup, nebo když řekne "zapamatuj si, jak se to dělá", "udělej z toho skill", "vytvoř skill", nebo zavolá /create-skill.
argument-hint: [postup nebo název skillu]
---

Vytváříš skill projektu: $ARGUMENTS

Skill zapisuješ až po výslovném schválení návrhu. Dotaz ani dílčí souhlas nejsou schválení. Když tě k tomu vede opakovaný postup a uživatel o skill nežádal, nejdřív jednou větou nabídni, co by skill dělal, a pokračuj, jen když souhlasí.

## 1. Je skill správná odpověď?
- **Pravidlo, které platí vždy** (styl, zákaz, konvence), nepatří do skillu, ale do `CLAUDE.md` projektu. Navrhni tam řádek a skonči.
- **Technologie s oficiálním skillem výrobce** (framework, databáze, platby): použij skill `add-skills`, nepiš vlastní.
- **Existující skill**: projdi `.claude/skills/*/SKILL.md` (i skills workflow a výrobců). Když podobný skill už je, navrhni jeho rozšíření. Skills workflow (`design`, `implement`, `setup-workflow`, `update-workflow` a další z `.claude/skills/` dodané workflow) neupravuj, jejich změnu by přepsal nebo musel slučovat `/update-workflow`. Vlastní postup k nim patří do nového skillu nebo do `CLAUDE.md`.
- **Samostatný úkol, který má běžet ve vlastním kontextu** (průzkum, recenze, testy) a jen vrátit výsledek: použij skill `create-agent`.
- **Jednorázová práce** skill nepotřebuje.

## 2. Podklady
Postup ber z toho, co se v projektu opravdu dělá: z konverzace, kódu, skriptů v manifestech, CI, `docs/` a `CLAUDE.md`. Nic si nevymýšlej. Co z nich neplyne a mění výsledek, se zeptej (po menších skupinách, ke každé otázce řekni, co doporučuješ):
- kdy se postup spouští a kdo ho spouští,
- vstupy (argumenty) a výstup,
- kroky a příkazy v pořadí, ověření na konci,
- co se nesmí stát (smazání dat, push, nasazení do produkce bez potvrzení).

## 3. Návrh
Ukaž celý obsah skillu a cestu `.claude/skills/<název>/SKILL.md` (v monorepu v kořeni repa):

```markdown
---
name: <název: malá písmena a spojovníky, sloveso nebo činnost, nekoliduje s existujícím skillem>
description: <Co skill dělá. Kdy ho použít: konkrétní situace a slova, kterými o to uživatel žádá. Podle tohoto textu agent pozná, kdy skill spustit.>
disable-model-invocation: true   # jen když skill dělá nevratnou nebo navenek viditelnou akci (nasazení, vydání, mazání, platba, zpráva lidem)
argument-hint: <jen když skill bere argumenty>
model: <haiku na mechanický postup, sonnet na běžný, opus jen na návrh a těžká rozhodnutí>
---

<Jedna věta: co děláš, s $ARGUMENTS, když skill bere argumenty.>

## 1. <krok>
...

## Ověření
<Jak poznat, že se postup povedl.>
```

Pravidla obsahu:
- Krátce a konkrétně: příkazy a cesty z projektu, žádné obecné rady, které agent zná. Delší podklady (šablony, seznamy, ukázky) dej do vedlejších souborů ve složce skillu a odkaž na ně.
- Před každou nevratnou nebo navenek viditelnou akcí krok „ukaž plán a počkej na schválení“. Necommituj a nepushuj, pokud to skill výslovně nemá dělat a uživatel to neschválil.
- Žádné tajné údaje, tokeny, absolutní cesty z tohoto počítače, stahování a spouštění skriptů z internetu (`curl | sh`), URL mimo oficiální domény výrobců.
- Jazyk podle sekce `Jazyk` v `CLAUDE.md`, příkazy a kód beze změny. Žádné dlouhé pomlčky.

## 4. Schválení a zápis
Zastav se a počkej na výslovné schválení. Pak skill zapiš, vedlejší soubory taky. Když se postup týká kódu, který popisuje spec, přidej do specu odkaz na skill.

## 5. Závěr
Řekni, jak se skill spouští (`/<název>`, nebo sám, když nastane situace z `description`), že je dostupný v novém sezení a že `.claude/skills/<název>/` patří do gitu. Když je v projektu skill `skill-creator`, nabídni jím skill otestovat.