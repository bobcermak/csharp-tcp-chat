# <název>

<Jedna nebo dvě věty: co projekt dělá.>

## Spuštění

<Co je potřeba nainstalovat a jak projekt spustit.>

## Dokumentace

- `CLAUDE.md`: pravidla a příkazy pro práci v projektu.
- `docs/REQUIREMENTS.md`: co projekt musí umět.
- `docs/ARCHITECTURE.md`: přehled a seznam speců.
- `docs/specs/`: jak fungují části projektu, funkce a toky.
- `docs/DECISIONS.md`: důvody rozhodnutí.
- `docs/TASKS.md`: aktuální práce.

## Práce s Claude Code

Projekt používá [agentic workflow](https://github.com/bobcermak/agentic-workflow). Je celé v `.claude/` (skills, agent, pravidla, šablony), takže po naklonování funguje bez instalace. Novou verzi workflow převezme `/update-workflow`.

Skills třetích stran obnovíš příkazem `npx skills install`.