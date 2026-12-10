# Rozhodnutí

Proč spolu moduly komunikují tak, jak komunikují, a co jsme zamítli. Aktuální popis je v `README.md` a `modules/`. Rozhodnutí uvnitř jednoho modulu jsou v jeho `docs/DECISIONS.md`.

- Záznamy se nepřepisují. Když se rozhodnutí změní, přidá se nový záznam a u starého se změní jen stav.
- Nejnovější záznam je na konci.
- ID má prefix `A`, aby se nepletlo s rozhodnutími modulů (`D-000`).

Šablona:

```markdown
## A-000: Název
- **Datum:** RRRR-MM-DD
- **Stav:** Platí | Nahrazeno A-000
- **Moduly:** Kterých modulů se týká.
- **Rozhodnutí:** Co platí.
- **Důvod:** Proč.
- **Zamítnuto:** Jaké varianty a proč.
```