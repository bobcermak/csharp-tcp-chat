---
name: interactions
model: sonnet
description: Projde tlačítka a ovládací prvky aplikace (web, React Native, Expo, SwiftUI, Flutter) a po schválení je vylepší 14 vzory interakce: spinner a fajfka, podržet nebo posunout pro potvrzení, zatřesení při chybě, „Zkopírováno“, důvod zablokování, Zpět místo potvrzení, skutečný průběh, haptika a další. Staví je jako znovupoužitelné komponenty. Použij sám, když uživatel chce, aby aplikace nebo tlačítka působila živě, prémiově, „ne jako AI“, nebo zavolá /interactions. Při běžném psaní UI se řiď jen souborem patterns.md.
argument-hint: [obrazovka, komponenta nebo prázdné pro celou aplikaci]
---

Vylepšuješ interakce v: $ARGUMENTS (prázdné = celá aplikace)

Cíl: každé důležité tlačítko působí živě, srozumitelně a bezpečně, ale aplikace se nesmí změnit v cirkus. Vzor použij jen tam, kde aplikaci opravdu zlepší. Vzory, kdy je použít a jak je postavit v jednotlivých frameworcích, jsou v [patterns.md](patterns.md). Přečti si ho celý před krokem 2.

Kód neměň, dokud uživatel neschválí, kam který vzor patří.

## 1. Průzkum
- Framework (SwiftUI, UIKit, React Native, Expo, Flutter, web a jeho knihovna) a verze, kvůli dostupnosti API (například Liquid Glass až od iOS 26).
- Knihovny pro animace, gesta a haptiku, které projekt už má (Reanimated, Gesture Handler, Moti, expo-haptics, Motion/Framer Motion, View Transitions…). Nové závislosti jen po souhlasu.
- Existující komponenty tlačítek, přepínačů, toastů a design systém (tokeny, barvy, rádiusy). Vzory stav nad nimi, ne vedle nich.
- Seznam důležitých tlačítek a přepínačů: obrazovka, prvek, co dělá, jestli volá server, jestli je riskantní nebo nevratný, jestli může být zablokovaný.
- Když existují skills k frameworku (`frontend-design`, `web-design-guidelines`, `react-native-skills`, `expo-*` a podobné), řiď se jimi. Vzhled (tokeny, typografie, barvy) řeší skill `visual-design`, tady jen chování.

## 2. Mapování
Pro každý ze 14 vzorů v `patterns.md` urči, kam v aplikaci patří, nebo proč ho vynecháváš. Ke každému místu napiš proč. Vynechat vzor je v pořádku a často správně: liquid glass bez fotek a map pod tlačítkem, srdíčko v aplikaci bez lajků, haptika na webu.

Ukaž uživateli:
1. tabulku tlačítek z kroku 1,
2. tabulku vzorů: vzor, kam (obrazovka a prvek), proč, nebo proč ne,
3. seznam znovupoužitelných komponent, které vzniknou, a nové závislosti, pokud nějaké jsou.

Zastav se a počkej na výslovné schválení. Dotaz ani dílčí souhlas nejsou schválení.

**V projektu s `.claude/workflow.json`:** vzory, které mění chování popsané ve specu (Zpět místo potvrzení mazání, podržení nebo posunutí před platbou, nová idempotence na serveru), jsou změna chování. Ty sám neimplementuj: doporuč uživateli `/design` se schváleným mapováním (malá změna, zkrácená cesta) a pak nový chat s `/implement T-xxx`. Čistě vizuální odezva (spinner, fajfka, „Zkopírováno“, pružina přepínače) jde rovnou krokem 3.

## 3. Stavba
1. Nejdřív komponenty: jedna komponenta na vzor, ve složce komponent projektu, ve stylu a pojmenování projektu. Stav (`idle`, `loading`, `success`, `error`, `disabled` s důvodem) je v API komponenty, ne v každé obrazovce zvlášť.
2. Pak obrazovky jedna po druhé podle schváleného mapování.

Pravidla pro každý vzor:
- Během načítání je tlačítko zablokované, druhý dotyk nic neudělá. Akce na serveru jde bezpečně zopakovat (idempotentní klíč, kontrola duplicity).
- Animace 150 až 400 ms, na dotyk pružiny. Tlačítko při změně stavu nemění šířku ani nehýbe okolím.
- Omezený pohyb (Reduce Motion, `prefers-reduced-motion`): změna stavu zůstane, velký pohyb zmizí (místo zvětšení a odrazu jen prolnutí).
- Každý stav má popis pro čtečku obrazovky („Načítání“, „Uloženo“, „Zkopírováno“, „Nedostupné: přidej kartu a pokračuj“) a změnu stavu oznámí.
- Gesta (podržet, posunout) mají alternativu pro čtečku a klávesnici.
- Texty v jazyce UI projektu.

Ke komponentám napiš testy stavů tam, kde to stack umí: dvojí dotyk zavolá akci jednou, chyba vrátí tlačítko do použitelného stavu, zablokované tlačítko má důvod, při omezeném pohybu se stav změní. Spusť kontroly ze sekce `Příkazy` v `CLAUDE.md`, když existuje.

## 4. Ověření
Projdi s uživatelem kontrolní seznam a u každého bodu uveď, jestli jsi ho ověřil sám, nebo ho musí ověřit on na zařízení:
- pomalá síť (throttling na 3G) a výpadek sítě uprostřed akce,
- dvojí a rychlé opakované ťuknutí,
- chyba serveru a špatný vstup,
- zapnuté omezení pohybu,
- čtečka obrazovky (VoiceOver, TalkBack, NVDA) a ovládání klávesnicí na webu,
- starší nebo slabší telefon a malá obrazovka,
- světlý i tmavý motiv.

U webu můžeš stavy vyfotit nebo proklikat v prohlížeči (Playwright, skill `webapp-testing`). Stažení prohlížeče předem ohlas a počkej na souhlas.

Nakonec projdi sekce 1 a 5 v `.claude/skills/visual-design/tells.md` (stejný pohyb a stejná pružina na všem, animace bez důvodu, spinner, který problikne, toast na všechno, jen odezva na najetí myší). Vzor, který tam spadá, zmírni nebo vynech.

## 5. Závěr
Shrň: tabulku tlačítek, vzory a kam šly (i vynechané s důvodem), nové komponenty, změněné obrazovky, výsledky kontrol a co musí uživatel ověřit na zařízení. Doporuč commit.