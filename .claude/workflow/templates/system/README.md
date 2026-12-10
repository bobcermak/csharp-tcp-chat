# Architektura systému

Popis toho, jak spolu moduly <produktu> komunikují. Vnitřek modulu je v `docs/ARCHITECTURE.md` daného modulu.

## Moduly

| Modul | Kde je | Stránka |
|---|---|---|
| <modul> | <repo nebo složka> | [modules/<modul>.md](modules/<modul>.md) |

## Přehled

```mermaid
flowchart LR
  modul-a --- modul-b
```

## Principy

- <Pravidla, která platí pro všechny moduly: kdo s kým smí mluvit, kdo navazuje spojení, co musí fungovat bez internetu.>

## Rozcestník

- `modules/`: jedna stránka na modul. Nový modul začíná kopií `modules/_template.md`.
- `DECISIONS.md`: rozhodnutí, která se týkají víc modulů, a jejich důvody.
- `CLAUDE.md`: pravidla zápisu.

## Jak číst

Začni tabulkou modulů, přečti stránku svého modulu a dál jdi jen po odkazech na rozhraní, která potřebuješ.