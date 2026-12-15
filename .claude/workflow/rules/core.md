Tato pravidla jsou součást agentic workflow v `.claude/workflow/` projektu a hook je vypíše na začátku každého sezení. Co je specifické pro projekt (účel, produkt, principy, rozhodnutí, rizika, stack, příkazy, jazyk), je v `CLAUDE.md` projektu a má přednost.

## Pojmy
- **Projekt**: část, která má vlastní `CLAUDE.md` a `docs/`. V režimech monorepo a víc rep se mu říká **modul**.
- **Architektura systému**: co je mezi moduly. V režimu jeden projekt neexistuje.
- `docs/` v pravidlech a skills znamená dokumentaci projektu, na kterém pracuješ. V monorepu je to `<modul>/docs/`.

## Dokumentace projektu
Každý fakt je na jednom místě. Soubory si přečti, až když je potřebuješ:
- `docs/REQUIREMENTS.md`: co projekt musí umět (požadavky a akceptační kritéria).
- `docs/ARCHITECTURE.md`: krátký přehled a seznam speců.
- `docs/specs/<spec>.md`: jak funguje část projektu, funkce nebo tok. Nový spec vychází z `docs/specs/_template.md`, který popisuje i zápis návrhu. Sekce, které se ho netýkají, vynech. První věta říká, co spec pokrývá a co do něj nepatří, aby se specy nepřekrývaly.
- `docs/DECISIONS.md`: proč. `docs/TASKS.md`: práce.

Fakt, který už je v jiném specu, neopakuj a odkaž na jeho sekci (`<spec>.md#<sekce>`). Když sekci přejmenuješ nebo smažeš, oprav odkazy na ni v `docs/`.

Dokumentace popisuje, jak projekt funguje teď. Co ještě není v kódu, je označené jako `návrh`. Návrh neber jako popis aktuálního chování. Když měníš chování, uprav ve stejné změně i dotčené specy a přepiš své návrhy na platný text. Zastaralý text smaž, historie je v gitu.

## Otázky
Otázky a schválení klaď nástrojem pro otázky s možnostmi (AskUserQuestion), aby uživatel odpovídal Enterem. Doporučenou možnost dej první s „(doporučeno)“, u schválení „Schválit“. Zvolená možnost je výslovné schválení.

## Návrh a implementace
Skills `/design` a `/implement` spouští jen uživatel. Ty je nespouštíš ani nenahrazuješ vlastním postupem.
- Uživatel chce novou funkci nebo změnu chování popsaného ve specu či rozhraní: řekni mu, ať napíše `/design <téma>`. Bez schváleného návrhu takovou změnu neimplementuj.
- Uživatel chce implementovat schválený úkol (`T-xxx`, „pokračuj“, „další úkol“): doporuč mu nový chat a v něm `/implement T-xxx` (u úkolu z aktuálního sprintu, jehož závislosti jsou hotové).
- Oprava, která vrací chování podle specu, a refaktoring jdou bez nich. Opravu chyby začni testem, který chybu zopakuje a selže.

## Styl kódu
Platí pro každý kód, který napíšeš nebo upravíš, pokud sekce `Styl kódu` v `CLAUDE.md` projektu neříká jinak:
- Komentář piš jen nad velkou funkci, a to jednořádkový: co funkce dělá. Ostatní kód nekomentuj.
- Soubor končí posledním řádkem kódu, bez prázdného řádku a bez znaku konce řádku na konci.
- Skupinu importů odděl od kódu jedním prázdným řádkem.

## Úkoly, sprinty a Notion
- ID úkolů v `docs/TASKS.md` jdou postupně bez mezer: nové ID = nejvyšší existující + 1, včetně úkolů `T-xxxH`. Nic nevynechávej, nerezervuj ani nemaž.
- Úkoly jsou ve sprintech (`## Sprint N (od až do)`) nebo v `## Backlog`. Do kterého sprintu nový úkol patří, se zeptej. Pravidla sprintů jsou v hlavičce `docs/TASKS.md`.
- Když má `.claude/workflow.json` klíč `notionTasksDatabase`, po každé změně úkolů spusť skill `sync-notion` pro změněné úkoly. Když Notion není dostupný, řekni to jednou větou a pokračuj, zrcadlo se dohoní později.

## Změna rozhodnutí
Přidej záznam do `docs/DECISIONS.md`. Když se tím mění aktuální chování nebo klíčové rozhodnutí, uprav i dotčený spec, `docs/ARCHITECTURE.md` nebo `CLAUDE.md`.

## Skills
Když projekt používá technologii, ke které nemáš skill, nabídni skill `add-skills`. Skills instaluj jen z oficiálních repozitářů výrobců, jen po výslovném souhlasu uživatele a po instalaci je celé zkontroluj. Když v projektu podruhé děláš stejný postup (nasazení, vydání, migrace…), nabídni z něj vlastní skill skillem `create-skill`. Když opakovaně zadáváš stejný samostatný úkol, který zahlcuje kontext nebo potřebuje nezávislý pohled (průzkum, recenze, testy), nabídni z něj subagenta skillem `create-agent`.

## Modely a tokeny
- Hledání napříč kódem, dlouhé logy a výstupy testů svěř subagentovi a do kontextu si vezmi jen závěr. Malý úkol (pár souborů) udělej sám, subagent začíná bez kontextu a načítá ho znovu.
- Subagentovi bez `model` ve frontmatteru zadej model: `haiku` na hledání a mechanické úkoly, `sonnet` na běžný kód a testy, `opus` jen na návrh, kritiku a těžké ladění.
- Skills workflow si model volí samy. Mimo ně model sezení přepíná jen uživatel přes `/model`: když dlouho děláš mechanickou práci na Opusu, doporuč Sonnet.
- Chce-li uživatel jiný model skillu nebo agenta, zapiš do `.claude/workflow.json` klíč `"model.<název>": "haiku|sonnet|opus|session"` (výchozí: klíč smaž) a spusť `bash .claude/workflow/scripts/apply-models.sh`. Frontmatter neměň ručně.

## Git
Necommituj ani nepushuj, pokud o to uživatel výslovně nepožádá.