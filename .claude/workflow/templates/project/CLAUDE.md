<!-- workflow:setup-pending: tuhle řádku odstraní /setup-workflow -->
# <název>

<Jedna nebo dvě věty: co projekt dělá a co do něj nepatří.>

Architektura projektu: viz @docs/ARCHITECTURE.md

## Produkt
<Pro koho produkt je a jaký problém řeší. V monorepu a u víc rep je to společné pro všechny moduly.>

## Principy
- <Pravidla, která platí pro celý projekt. Například: vše specifické pro zákazníka nebo instalaci je v konfiguraci, ne v kódu. Nebo: funguje bez internetu.>

## Klíčová rozhodnutí (neměnit bez domluvy)
- <Rozhodnutí, která musí agent znát vždy.>

## Názvosloví
- <Pojmy, které projekt používá, a jejich význam v kódu.>

## Rizika
- <Konkrétní situace, kde může projekt selhat. Podle nich hodnotí návrhy agent `design-critic`.>

## Stack
- <Jazyk, hlavní knihovny, správa balíčků, kde projekt běží.>

## Příkazy
- Testy: `<příkaz>`
- Typy: `<příkaz>`
- Lint a formát: `<příkaz>`

## Styl kódu
- Výchozí styl dodávají pravidla workflow (komentáře jen jednořádkové nad velkými funkcemi, soubor bez prázdného řádku a znaku konce řádku na konci, importy oddělené od kódu prázdným řádkem). Sem patří jen odchylky a nástroje projektu: <formátovač, linter nebo „bez odchylek“>.

## Jazyk
- Kód a komentáře: <angličtina>.
- Dokumentace: <čeština>.