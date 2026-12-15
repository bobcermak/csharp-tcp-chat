---
name: visual-design
model: opus
description: Navrhne nebo opraví vzhled aplikace (web, React Native, Expo, SwiftUI, Flutter) tak, aby nepůsobil šablonovitě: zvolí s uživatelem jeden vizuální směr, z něj odvodí tokeny (typografie, mezery, barvy, rádiusy, pohyb), po schválení je uplatní na komponenty a obrazovky a výsledek zkontroluje proti znakům šablonovitého UI a slepým kritikem. Použij sám, když uživatel chce nový nebo lepší vzhled, když UI působí genericky, „jako od AI“, levně nebo nejednotně, nebo zavolá /visual-design. Chování tlačítek řeší skill interactions.
argument-hint: [obrazovka, komponenta nebo prázdné pro celou aplikaci]
---

Navrhuješ vzhled: $ARGUMENTS (prázdné = celá aplikace)

Cíl: rozhraní, které působí rozhodnutě a patří k tomuto produktu, ne k průměru všech aplikací. Rozhoduje jeden směr: kdo smíchá tři styly, dostane jejich průměr, a ten je přesně ta šablona, které se chceš vyhnout. Znaky šablonovitého UI jsou v [tells.md](tells.md), přečti ho celý před krokem 2.

Kód neměň, dokud uživatel neschválí směr a tokeny. Otázky i schválení klaď nástrojem pro otázky s možnostmi (AskUserQuestion), doporučená možnost první s „(doporučeno)“.

## 1. Průzkum
- Framework, knihovna komponent a kde jsou tokeny (Tailwind config, CSS proměnné, theme v RN nebo Flutteru, asset katalog v SwiftUI).
- Co už je rozhodnuté: logo, barvy značky, písmo, design systém, `docs/` a sekce `Produkt` v `CLAUDE.md` (pro koho produkt je a k čemu).
- Hlavní obrazovky a co na nich uživatel dělá: čte, vyplňuje, porovnává, rychle ťuká. Z toho plyne hustota.
- Současný stav: vyfoť hlavní obrazovky (telefon i desktop, světlý i tmavý motiv) a projdi je podle [tells.md](tells.md). Ukaž nálezy s místem, kde jsou.
- Když existují skills `frontend-design`, `web-design-guidelines` nebo skills frameworku, řiď se jimi. Když chybí, nabídni `add-skills`.

## 2. Směr
Navrhni dva nebo tři různé směry, každý jedním odstavcem odvozeným z produktu a uživatelů, ne z módy:
- tón jednou větou (například „klidný pracovní nástroj na dlouhé sezení“, „rychlá aplikace na jednu ruku venku“),
- typografie: písmo nadpisů a textu a proč, jak velké jsou skoky ve škále,
- barva: neutrální základ, jedna akcentní barva a k čemu slouží,
- hustota a rozložení: kolik toho je na obrazovce, zarovnání, kde je asymetrie,
- tvar: rádiusy a hloubka (stín, okraj, nebo jen plochy),
- pohyb: kolik ho je a na co,
- jedna věc, podle které aplikaci poznáš (výrazný typ nadpisů, práce s fotkami, mřížka, barva stavu).

Doporuč jeden a řekni proč. Uživatel vybere jeden. Když chce „něco z každého“, vezmi celý jeden směr a z druhého jen jednu konkrétní věc (například písmo) a řekni to.

## 3. Tokeny
Ze zvoleného směru navrhni tokeny v systému projektu (žádné hodnoty natvrdo v komponentách):
- **Typografie:** škála s jasnými skoky (nadpis obrazovky aspoň 2× textu), řádkování a prostrkání pro každý stupeň, velké nadpisy těsněji.
- **Mezery:** škála a pravidlo skupin: uvnitř skupiny menší krok, mezi skupinami aspoň dvojnásobek.
- **Barvy:** neutrální stupně, akcent, sémantické barvy (úspěch, chyba, varování), obojí pro světlý i tmavý motiv, kontrast textu aspoň 4,5:1.
- **Tvar:** dva nebo tři rádiusy a úrovně hloubky podle toho, co je nad čím.
- **Pohyb:** délky podle velikosti prvku (malý prvek kolem 150 ms, přechod obrazovky kolem 300 až 400 ms), jedna pružina pro dotyk, chování při omezeném pohybu.

Ukaž tabulku tokenů, seznam komponent a obrazovek, kterých se změna dotkne, a nové závislosti (nové písmo, knihovna), pokud nějaké jsou. Zastav se a počkej na výslovné schválení. Dotaz ani dílčí souhlas nejsou schválení.

**V projektu s `.claude/workflow.json`:** zapiš schválený směr a tokeny do specu `docs/specs/vzhled.md` podle `docs/specs/_template.md` (nebo do existujícího specu vzhledu) a přidej ho do tabulky v `docs/ARCHITECTURE.md`. Změna, která mění chování popsané ve specu (jiný tok obrazovek, jiné ovládání), je změna chování: doporuč `/design` a pak `/implement`. Čistě vizuální změna jde rovnou krokem 4.

## 4. Stavba
1. Nejdřív tokeny, pak komponenty (tlačítko, pole, karta, seznam, navigace), pak obrazovky jedna po druhé.
2. Knihovnu komponent nestylizuj po jednom místě, ale přes její theme a tokeny projektu.
3. Každý prvek má stav výchozí, najetí (jen kde je myš), stisknutí, fokus pro klávesnici, zablokovaný s důvodem a načítání. Chování tlačítek ber ze skillu `interactions` (`patterns.md`).
4. Texty a ukázková data jsou skutečné nebo realistické, v jazyce UI projektu, žádné lorem ipsum.

Spusť kontroly ze sekce `Příkazy` v `CLAUDE.md`, když existuje.

## 5. Kontrola
1. Vyfoť změněné obrazovky: telefon i desktop, světlý i tmavý motiv. U webu Playwright nebo skill `webapp-testing` (stažení prohlížeče předem ohlas a počkej na souhlas), u mobilu simulátor, jinak ať snímky pošle uživatel.
2. Projdi snímky podle sekce „Jak je projít“ v [tells.md](tells.md) a oprav, co najdeš.
3. Slepá kontrola: spusť agenta `ui-critic` jen se snímky (cesty k souborům) a jednou větou o tom, pro koho aplikace je. Nic dalšího mu neříkej, hlavně ne, co jsi měnil. Co jmenuje jako šablonovité, oprav jednou a snímky pořiď znovu. Když agenta spustit nejde, řekni, že slepá kontrola neproběhla.
4. Ověř kontrast, velikost cílů dotyku (aspoň 44 bodů) a omezený pohyb.

## 6. Závěr
Shrň: zvolený směr, tokeny, změněné komponenty a obrazovky, nálezy z [tells.md](tells.md) před a po, co řekl `ui-critic` a co se opravilo, a co musí uživatel ověřit na zařízení. Doporuč commit.
