---
name: design
model: opus
description: Navrhne změnu chování projektu, malou i větší funkci, v krocích: rozsah, požadavky, návrh ve specech, kritika, schválení uživatelem a úkol k implementaci. Kód nemění. Pro novou funkci, změnu chování popsaného ve specu nebo změnu rozhraní v projektu s .claude/workflow.json. Spouští ho jen uživatel.
argument-hint: <téma>
disable-model-invocation: true
---

Navrhuješ: $ARGUMENTS

Když téma chybí, vezmi ho z konverzace a ověř ho jednou větou s uživatelem.

Neměň kód. Návrh zapisuj rovnou na místa, kde bude platit, jako návrh podle `docs/specs/_template.md`. Otázky uživateli klaď po jedné a ke každé řekni, co doporučuješ a proč. Nevymýšlej si odpovědi.

## 1. Příprava
Přečti tabulku speců v `docs/ARCHITECTURE.md`, specy, které se tématu týkají, `docs/REQUIREMENTS.md`, `docs/DECISIONS.md`, `docs/TASKS.md` a související kód. Když se změna dotkne komunikace s jiným modulem, přečti i architekturu systému podle pravidel workflow pro režim projektu.

## 2. Rozsah
Zeptej se, co má změna dělat a co je mimo rozsah. Pak urči velikost a ověř ji s uživatelem:
- **Funkce**: mění se chování, které vidí uživatel, provoz nebo jiný modul. Má požadavky.
- **Malá změna**: mění se jen chování uvnitř projektu. Požadavky nemá.

Když se během návrhu ukáže, že malá změna mění chování, které je vidět navenek, řekni to uživateli a pokračuj jako funkce.

Malá změna, která se netýká sekce `Rizika` ani `Principy` v `CLAUDE.md` ani rozhraní s jiným modulem, jde zkráceně:
1. Ukaž celý návrh najednou: změny speců, případná rozhodnutí, sprint a úkol s `Hotovo když` a `Ověření → Plán`. Ptej se jen na to, co z dokumentace a kódu neplyne. Když se ukáže, že se změna některé z těch oblastí týká, řekni to a pokračuj plnou cestou.
2. Zastav se a počkej na výslovné schválení. Dotaz ani dílčí souhlas nejsou schválení. Do té doby nic nezapisuj.
3. Zapiš návrhy podle `docs/specs/_template.md`, nový spec ve stavu `schváleno`, rozhodnutí ve stavu `Platí` a úkol ve stavu `nezahajeno` (další ID bez mezer, do sprintu, který s uživatelem domluvíš v kroku 1) s datem a tím, kdo návrh schválil, v `Poznámky`. Dotčené specy a rozhodnutí mají úkol ve `Vazby`. Když je nastavený Notion, spusť `sync-notion`. Pokračuj krokem 9.

Jinak pokračuj plnou cestou. Úkol vznikne až po schválení návrhu v kroku 8.

## 3. Požadavky (jen funkce)
Navrhni požadavky a jejich akceptační kritéria podle pravidel v `docs/REQUIREMENTS.md` a po odsouhlasení je zapiš ve stavu `návrh`.

Projdi sekci `Rizika` v `CLAUDE.md`. Každé relevantní riziko pokryj kritériem. Riziko, které se funkce netýká, si poznamenej s důvodem. Obojí se v kroku 8 zapíše do pole `Rizika` nadřazeného úkolu.

## 4. Návrh po částech
Projdi s uživatelem postupně části projektu a jejich odpovědnosti, tok a pořadí kroků, data, stavy, chyby a výpadky a konfiguraci. Když `Principy` v `CLAUDE.md` něco vyžadují (například provoz bez internetu), projdi i to. Části, kterých se změna netýká, vynech. U změny UI projdi i stavy ovládacích prvků (načítání, úspěch, chyba, důvod zablokování, vrácení akce) a vyber vzory podle `patterns.md` skillu `interactions`. Ke každé části se ptej na to, co z dokumentace a kódu neplyne. Nepiš celý návrh najednou.

- Když se volí mezi řešeními, ukaž varianty s kompromisy a doporuč jednu. Vybranou zapiš do `docs/DECISIONS.md` jako návrh i se zamítnutými variantami a důvody. Zapisuj jen rozhodnutí, u kterých se dá později ptát, proč ne jinak.
- V režimech monorepo a víc rep projdi každý fakt testem z pravidel workflow (sekce `Architektura systému`). Změnu rozhraní s jiným modulem zapiš na stránku modulu v architektuře systému ve stavu `návrh` a u funkce ji v kroku 8 uveď v poli `Rozhraní` nadřazeného úkolu.
- Odsouhlasenou část zapiš jako návrh do dotčeného specu. Když se téma překrývá s existujícím specem, navrhni rozšířit ten, nebo posunout hranici mezi nimi. Nový spec vznikne podle `_template.md` a dostane řádek v `docs/ARCHITECTURE.md`. Když přejmenuješ nebo smažeš sekci, oprav odkazy na ni v `docs/`.

## 5. Kritika
Nech návrh zkontrolovat agentem `design-critic`. Prompt musí obsahovat všechny návrhy včetně rozhodnutí, požadavky a kritéria, změny rozhraní a cestu ke klonu repa architektury (u víc rep). Jednoznačné nálezy zapracuj. O těch, které mění rozhodnutí nebo rozsah, rozhodne uživatel.

## 6. Schválení návrhu
Shrň uživateli návrh (všechna místa návrhu a změny rozhraní), požadavky, změny po kritice a otevřené otázky. Zastav se a počkej na výslovné schválení. Dotaz ani dílčí souhlas nejsou schválení.

## 7. Rozdělení práce
Malá změna, která se vejde do jedné relace, bude jedním úkolem podle vzoru v `docs/TASKS.md`. Jinak navrhni nadřazený úkol podle vzoru v `docs/TASKS.md` a podúkoly s polem `Rodič`:
- Podúkol je svislý řez: dá se samostatně ověřit a vejde se do jedné relace. Nerozděluj práci po vrstvách.
- Každé kritérium funkce pokryje aspoň jeden podúkol.
- Každý návrh patří právě jednomu podúkolu, který ho uvede v `Rozsah` (`<spec>.md#<sekce>`). Návrh, který se do jednoho podúkolu nevejde, rozděl na víc bloků.
- Co musí být hotové dřív, patří do `Závislosti`.

Ukaž uživateli podúkoly, jejich kritéria, závislosti a navržené ID (postupně od nejvyššího existujícího + 1, bez mezer). Zeptej se, jestli rozdělení není moc hrubé nebo jemné, jestli sedí závislosti a do kterého sprintu úkoly patří (aktuální, další, nebo backlog; podúkoly mohou být v různých sprintech). Počkej na schválení.

## 8. Zápis
Zapisuj v tomto pořadí:
1. urči ID úkolu podle `docs/TASKS.md` (nejvyšší existující + 1, bez mezer) a uveď ho ve `Vazby` dotčených speců a rozhodnutí,
2. požadavky přepni na `schváleno` s datem a jménem,
3. rozhodnutí v `docs/DECISIONS.md` přepni na `Platí`,
4. nové specy přepni na `schváleno`,
5. založ úkol ve stavu `nezahajeno` a do `Poznámky` zapiš datum a kdo návrh schválil. U funkce je to nadřazený úkol s `Rizika` a `Rozhraní` a jeho podúkoly, u úkolu bez podúkolů vyplň `Hotovo když` a `Ověření → Plán`. Úkoly zapiš do domluveného sprintu nebo backlogu (když sprint ještě neexistuje, založ ho podle pravidel v `docs/TASKS.md`). Tím je úkol uvolněný k implementaci,
6. když je nastavený Notion, spusť skill `sync-notion` pro nové úkoly.

## 9. Závěr
Uveď změněné soubory, úkol a co zůstalo otevřené. Implementaci sám nespouštěj. Doporuč uživateli commit návrhu a pak nový chat, ve kterém napíše `/implement T-xxx` s ID prvního úkolu nebo podúkolu. Nový chat začne s čistým kontextem a implementace vychází jen z toho, co je zapsané v `docs/`.