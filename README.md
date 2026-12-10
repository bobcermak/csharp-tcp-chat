# TCP Chat

Konzolový chat v C# nad TCP: server a klienti si posílají veřejné i soukromé zprávy, pracují s místnostmi a přenáší malé soubory. Rozšíření základu [pslib-studium/CSharpTcpChat](https://github.com/pslib-studium/CSharpTcpChat).

## Spuštění

Potřebuješ [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0).

```
dotnet build
dotnet run --project Server -- 6464
dotnet run --project Client -- 127.0.0.1 6464
```

Server bere port (výchozí 6464), klient adresu a port serveru (výchozí 127.0.0.1 6464). Testy spustíš příkazem `dotnet test`.

## Autoři

- Bohuslav Čermák
- Filip Patrman

Kdo co udělal, je u jednotlivých úkolů v `docs/TASKS.md`. Prompty pro AI má každý ve vlastní složce v `prompts/`.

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