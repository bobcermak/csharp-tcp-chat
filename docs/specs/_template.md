<!--
Jak zapsat návrh (do nového specu tento komentář nekopíruj).
- `Stav`: `návrh` (neschválený), `schváleno` (schválený, ještě není v kódu), `platí` (popisuje kód). Spec, který platí, zůstává `platí`, i když v něm je návrh změny.
- `Vazby`: úkoly, které mají ve specu návrh. Nepovinné.
- Nový spec je celý návrh, uvnitř se nic neoznačuje.
- Změna specu, který platí: nová sekce `## <Název> (návrh)`, změna existující sekce blok pod platným textem `> **návrh:** …`, odstranění `> **návrh:** odstranit.`
-->

# <Název>

<Jedna věta: co spec pokrývá a co do něj nepatří.>

Stav: <návrh | schváleno | platí>. Vazby: <T-xxx>.
Kód: `<cesta>`. Požadavky: <FR-xxx, NFR-xxx>.

## Jak funguje

<Jak to funguje.>

## Data

<Co se ukládá, kde a jak dlouho.>

## Stavy

<Stavy a přechody mezi nimi.>

## Chyby a výpadky

<Co se stane při chybě, výpadku závislosti, restartu a výpadku sítě. Když projekt musí fungovat offline, i bez internetu.>

## Konfigurace

<Co se nastavuje pro konkrétní zákazníka, instalaci nebo prostředí.>