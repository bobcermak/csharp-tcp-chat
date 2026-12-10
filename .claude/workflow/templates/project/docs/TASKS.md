# Úkoly

## Číslování
- Nadpis záznamu je pouze ID (`### T-001`); název je v poli `Název`.
- ID jdou postupně bez mezer: nové ID = nejvyšší existující ID v celém souboru + 1. Žádné číslo se nevynechává ani nerezervuje dopředu.
- Úkol, který závisí čistě na práci člověka, má za číslem písmeno H (`T-007H`). Číslo sdílí stejnou řadu jako ostatní úkoly, H řadu nepřerušuje.
- ID se nepřečíslovává, nepoužívá znovu a záznam se nemaže (zrušený úkol zůstává se stavem `zrušeno`), takže řada nikdy nemá díru.

## Sprinty
- Úkoly jsou rozdělené do sprintů. Každý sprint má sekci `## Sprint N (RRRR-MM-DD až RRRR-MM-DD)` s polem `Cíl` a pod ní své úkoly. Sprinty jdou za sebou bez mezer v číslech i v datech, délku určuje `sprintDays` v `.claude/workflow.json`.
- Úkol, který zatím do žádného sprintu nepatří, je v sekci `## Backlog` na konci souboru.
- Do kterého sprintu nový úkol patří, se domlouvá s uživatelem. Přesun do jiného sprintu přesune celý záznam, ID se nemění.
- Když sprint skončí, dokončené a zrušené úkoly v něm zůstanou. Nedokončené se po domluvě s uživatelem přesunou do dalšího sprintu nebo do backlogu a do `Poznámky` se připíše, ze kterého sprintu přišly.
- Nový sprint se zakládá, když dnešní datum je za koncem posledního sprintu a vzniká nebo se přesouvá úkol. Navazuje datem na předchozí.

## Pravidla úkolů
- Pořadí v souboru není závislost; závislosti jsou pouze v poli `Závislosti`.
- Implementační úkol má ve `Vazby` kritéria `AC-xxx.y`, která splní. Oprava chyby nebo refaktoring odkazuje na kritérium, které oprava splní, nebo nemá vazbu. Ostatní úkoly odkazují na `D-xxx`, nebo nemají vazbu.
- Stavy: `nezahajeno` → `dokonceno`, případně `blokovano` nebo `zruseno`. Úkol ke změně chování vzniká až se schváleným návrhem.
- `dokonceno` vyžaduje vyplněné pole `Ověření` se skutečným výsledkem. Úkol, který měnil chování projektu, má upravené dotčené specy a jeho návrhy jsou přepsané na platný text.
- Nadřazený úkol (`Typ: funkce`) zastřešuje podúkoly, které mají pole `Rodič`. Je `dokonceno`, až když v dokumentaci projektu nezůstal žádný jeho návrh, jeho požadavky jsou ve stavu `platí` a rozhraní jsou zapsaná v architektuře systému (když existuje). Podúkoly mohou být v různých sprintech.
- Blokovaný úkol má důvod a podmínku odblokování; zrušený zachová důvod a jeho návrhy se smažou.
- Když má projekt v `.claude/workflow.json` klíč `notionTasksDatabase`, je v Notionu zrcadlo tohoto souboru. Zdrojem pravdy je tento soubor, změny se do Notionu jen zapisují.

## Vzor sprintu (není sprint)

```markdown
## Sprint 1 (2026-01-05 až 2026-01-18)

- Cíl: Co má být na konci sprintu hotové a vidět.

### T-001
```

## Vzor záznamu (není úkol, nevyčerpává ID)

```markdown
### T-001

- Název: Stručný lidský název.
- Cíl: Pozorovatelný výsledek.
- Rodič: T-xxx, nebo žádný.
- Vazby: AC-xxx.y, D-xxx, nebo žádné.
- Rozsah: Co se mění; co je výslovně mimo úkol.
- Závislosti: T-xxx, nebo žádné.
- Riziko: Hlavní relevantní riziko.
- Hotovo když: Kritéria z `Vazby` jsou ověřená; případné další podmínky.
- Ověření:
  - Plán: Jaké kontroly se provedou a jak.
  - Výsledek: (vyplnit po provedení) revize, příkaz/postup, výstup,
    prostředí, neprovedené kontroly, odchylky.
- Stav: nezahajeno
- Poznámky: (volitelné) důvod blokace/zrušení, odkaz na akceptaci.
```

## Vzor nadřazeného úkolu funkce (není úkol, nevyčerpává ID)

```markdown
### T-002

- Název: Stručný lidský název funkce.
- Typ: funkce
- Požadavky: FR-xxx, NFR-xxx.
- Rozhraní: Rozhraní v architektuře systému, která funkce mění, nebo žádná.
- Rizika: Každé relevantní riziko ze sekce `Rizika` v `CLAUDE.md` → AC-xxx.y,
  nebo „netýká se“ s důvodem.
- Stav: nezahajeno
- Poznámky: (volitelné)
```

## Sprint 1 (<od> až <do>)

- Cíl: <cíl prvního sprintu>

## Backlog