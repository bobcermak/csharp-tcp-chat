# Architektura systému

Popisuje jen to, co je mezi moduly. Když změna nemůže ovlivnit jiný modul, patří do dokumentace daného modulu.

## Kam co patří
- Celkový přehled systému a principy platné pro všechny moduly: `README.md`.
- Odpovědnost modulu, jeho rozhraní a chování při výpadku: `modules/<modul>.md`.
- Seznam modulů: tabulka v `README.md`. Při přidání stránky ji aktualizuj.
- Rozhodnutí, která se týkají víc modulů, a jejich důvody: `DECISIONS.md`. Když se tím mění aktuální stav, uprav i `README.md` nebo stránku modulu.

## Pravidla zápisu
- Každý fakt je jen na jednom místě. Jinde na něj odkaž, nekopíruj ho.
- Rozhraní popisuje modul, který ho poskytuje, v sekci `Poskytuje`. Moduly, které ho používají, na něj jen odkazují v sekci `Používá`.
- Každé rozhraní má stav:
  - `návrh`: zatím odhad, nestav na něm jako na hotovém faktu,
  - `platí`: dohodnuté a závazné,
  - `zastaralé`: nepoužívat pro novou práci.
- Co není jasné, zapiš do `Otevřené otázky`. Nic si nedomýšlej.
- Zapisují sem i agenti z modulů. Stránku svého modulu upravují přímo, nové a změněné rozhraní má stav `návrh`. Na stránky jiných modulů jen připisují do `Otevřené otázky`.
- Rozhraní ve stavu `platí` neměň sám. Upozorni uživatele, kterých modulů se změna týká, aby ji domluvil.
- Diagramy piš v Mermaidu.

## Konvence
- Dokumentace: <čeština>.
- Názvy modulů odpovídají názvům repozitářů nebo složek.

## Git
- Necommituj ani nepushuj, pokud o to uživatel výslovně nepožádá.