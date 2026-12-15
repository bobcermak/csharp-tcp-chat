---
name: implement
model: sonnet
description: Implementuje schválený úkol z docs/TASKS.md, u funkce jeden další podúkol: testy, kód, kontroly, code review a přepis návrhů na platný text. V projektu s .claude/workflow.json. Spouští ho jen uživatel, ideálně v novém chatu.
argument-hint: <T-xxx>
disable-model-invocation: true
---

Implementuj: $ARGUMENTS

Když ID chybí, najdi v `docs/TASKS.md` úkoly ve stavu `nezahajeno` se splněnými závislostmi, přednostně z aktuálního sprintu, navrhni uživateli jeden a počkej na potvrzení. Když aktuální sprint skončil, nejdřív s uživatelem domluv přesun nedokončených úkolů podle pravidel sprintů v `docs/TASKS.md`.

Jeden běh implementuje jeden úkol. Pak skonči, aby uživatel commitnul a další úkol začal v nové relaci.

## 1. Výběr úkolu
Když `git status` ukáže necommitnuté změny, zastav se a doporuč uživateli je nejdřív commitnout.

Přečti úkol v `docs/TASKS.md`. Když má podúkoly, vyber další nedokončený, jehož `Závislosti` jsou dokončené, a řekni uživateli který.

Zastav se a řekni uživateli proč, když úkol nebo jeho rodič:
- je blokovaný, zrušený nebo dokončený,
- čeká na nedokončené `Závislosti`,
- nemá schválený návrh (u úkolu ke změně chování bez návrhu doporuč uživateli `/design`).

## 2. Příprava
Přečti návrhy úkolu (specy, které mají ve `Vazby` úkol, u podúkolu jeho rodiče; podúkol implementuje jen návrhy uvedené ve svém `Rozsah`), kritéria z `Vazby`, dotčené specy, rozhodnutí a související kód. Když úkol používá rozhraní, které je v architektuře systému ve stavu `návrh`, zeptej se uživatele, jestli proti němu implementovat.

## 3. Implementace
Pro každé kritérium z `Vazby` nejdřív napiš test a ověř, že selže. Pak implementuj, dokud test neprojde. Kritérium, které nejde ověřit automatickým testem, ověř postupem z jeho `Ověření` a do `Ověření → Výsledek` zapiš jak. Spusť všechny kontroly ze sekce `Příkazy` v `CLAUDE.md`. Přeskočený test neber jako úspěch. Když kontroly opakovaně selhávají a příčina není jasná, zastav se a řekni to uživateli.

Když používáš knihovnu nebo službu, ke které je v projektu skill, řiď se jím. Tlačítka a ovládací prvky stav podle `patterns.md` skillu `interactions` a použij komponenty vzorů, které už projekt má. Vzhled stav z tokenů a specu vzhledu projektu (`docs/specs/vzhled.md`, když existuje) a vyhni se znakům z `.claude/skills/visual-design/tells.md`.

Když zjistíš, že je návrh špatně, zastav se a domluv změnu s uživatelem. Uprav návrh ve specu. Rozhodnutí ve stavu `Platí` nepřepisuj, přidej nové podle `docs/DECISIONS.md`.

## 4. Review
Spusť `/code-review` a oprav potvrzené nálezy. Pak znovu spusť kontroly.

Když úkol mění UI (obrazovku, komponentu, styly), udělej i kontrolu vzhledu, bez ptaní:
1. Vyfoť změněné obrazovky na telefonu i desktopu, ve světlém i tmavém motivu: u webu Playwright nebo skill `webapp-testing`, u mobilu simulátor. Když nástroj chybí nebo by se musel stahovat prohlížeč, zeptej se jednou, jestli ho stáhnout; když ne, kontrolu vynech a řekni to v závěru.
2. Projdi snímky podle sekce „Jak je projít“ v `.claude/skills/visual-design/tells.md` a oprav, co najdeš, v rozsahu úkolu.
3. Spusť agenta `ui-critic` jen se snímky a jednou větou o tom, pro koho aplikace je. Co jmenuje jako šablonovité, oprav jednou v rozsahu úkolu. Co by vyžadovalo změnu vzhledu celé aplikace, neopravuj a v závěru doporuč `/visual-design`.
4. Po opravách znovu spusť kontroly.

## 5. Dokumentace
- Návrhy, které úkol implementoval, přepiš na platný text. U podúkolu jsou to návrhy z jeho `Rozsah`.
- V režimech monorepo a víc rep projdi každý nový fakt testem z pravidel workflow. Co je mezi moduly, zapiš do architektury systému a v modulu na to odkaž.
- U úkolu bez rodiče přepni nový spec na `platí` a úkol odeber z `Vazby`.
- Vyplň `Ověření` a úkol přepni na `dokonceno`.
- Když je nastavený Notion, spusť skill `sync-notion` pro změněné úkoly.

Když byl tohle poslední podúkol, zkontroluj, že v dokumentaci nezůstal žádný návrh nadřazeného úkolu. Požadavky a nové specy funkce přepni na `platí`, nadřazený úkol odeber z `Vazby` a přepni na `dokonceno`.

## 6. Závěr
Uveď, co je hotové, výsledky kontrol, u UI i výsledek kontroly vzhledu (co našel `ui-critic` a co se opravilo, nebo proč neproběhla) a co zůstalo otevřené. Doporuč commit. Když zbývají podúkoly, doporuč nový chat a v něm `/implement T-xxx` s ID dalšího podúkolu. Když byl úkol na jeden průchod moc velký nebo složitý (opakované chyby, mnoho souborů), řekni to a doporuč ho přes `/design` rozdělit na menší podúkoly.