# Znaky šablonovitého UI

Znaky, podle kterých člověk pozná, že rozhraní vzniklo z výchozích hodnot (generátor, šablona, „AI slop“), a ne z rozhodnutí. Každý znak je výchozí volba, kterou model nebo knihovna udělá sama: rovnoměrně, uprostřed, všude stejně, blízko průměru. Dobrý design je řada vědomých výjimek z ní.

Projdi je na hotové obrazovce (snímek na telefonu i na desktopu, v obou motivech) po vlastních kontrolách a před předáním. Znak je chyba jen tam, kde ho projekt sám nezvolil: když `docs/` nebo design systém projektu výslovně říká jinak, vyhrává projekt.

Postup (výčet prozrazujících znaků a slepá kontrola nezávislým kritikem) vychází z myšlenky skillu `charles-create-graphics` (Charles Liu, MIT), převedené z plakátů na rozhraní.

## 1. Všechno stejně (nejčastější)
- Stejné odsazení všude: každá karta, sekce i tlačítko má stejný padding a mezery, takže nic nepatří k ničemu víc než k ostatnímu. Mezery mají tvořit skupiny: uvnitř skupiny menší, mezi skupinami výrazně větší.
- Jeden rádius a jeden stín na všem (všechno `rounded-2xl shadow-lg`). Rádius a hloubka mají říkat, co je nad čím.
- Jedna velikost písma s tučností jako jediným rozlišením. Typografická škála má mít výrazné skoky (nadpis aspoň 2× textu), ne pět blízkých velikostí.
- Animace na všem: každá sekce se při scrollu vysune zdola, každý prvek se při najetí zvětší. Pohyb má mít důvod (odezva na akci, vztah mezi stavy), jinak ho vynech.
- Stejná pružina a stejná délka na všem, i na malém přepínači a velkém přechodu obrazovky. Malé prvky rychleji, velké přechody pomaleji.

## 2. Šablonovitá kompozice
- Všechno na střed a symetricky: hero na střed, pod ním tři stejné karty s ikonou, nadpisem a dvěma řádky. Zarovnání vlevo a nestejné sloupce působí rozhodnutě.
- Mřížka stejných karet tam, kde by stačil seznam nebo tabulka. Karta je pro věc, se kterou se něco dělá, ne obal na každý odstavec.
- Hero s obecným sloganem („Supercharge your workflow“, „Vše, co potřebujete, na jednom místě“), vymyšlenými čísly a loga zákazníků, kteří neexistují. Text říká konkrétně, co aplikace dělá a pro koho, čísla jsou skutečná, nebo nejsou.
- Opakující se blok: stejná sekce „ikona, nadpis, text“ třikrát pod sebou s jiným obsahem.

## 3. Výchozí vzhled knihovny
- Fialovo-modrý gradient, gradientový text, neonová záře v tmavém režimu, sklo (glassmorphism) na všem. Barvy mají vycházet z produktu: jedna akcentní barva s jasným účelem (hlavní akce, aktivní stav), zbytek neutrální.
- Emoji nebo náhodné ikony v nadpisech a tlačítkách jako ozdoba. Ikona jen tam, kde pomáhá rozpoznat akci, z jedné sady a v jedné tloušťce.
- Výchozí písmo a výchozí prostrkání bez úpravy (nadpisy v Inter s mezerami pro běžný text). Velké nadpisy potřebují těsnější prostrkání a řádkování.
- Šedá na šedé: text s nízkým kontrastem, aby to „vypadalo jemně“. Kontrast textu aspoň 4,5:1, u velkého 3:1.
- Komponenty knihovny beze změny (shadcn, Material, Bootstrap ve výchozím stavu), takže aplikace vypadá jako stovky jiných. Knihovnu stylizuj tokeny projektu.

## 4. Prázdno a falešný obsah
- Prázdné stavy s ikonou a „Zatím tu nic není“. Prázdný stav říká, co sem patří, a nabízí první krok.
- Lorem ipsum, „John Doe“, stejné zástupné avatary a obrázky ze stocku. Ukázková data vypadají jako skutečná data produktu.
- Velké plochy bez funkce: obrovský hero a pod ním dvě věty. Hustota odpovídá tomu, kolik toho uživatel na obrazovce dělá.

## 5. Chování bez odezvy nebo s přehnanou odezvou
- Spinner u akce, která trvá pod 300 ms (problikne), nebo žádná odezva u akce, která trvá sekundy. Viz vzory v `interactions/patterns.md`.
- Toast na všechno, i na to, co je vidět samo. Potvrzovací okno u vratné akce místo „Zpět“.
- Kostra (skeleton), která nemá tvar skutečného obsahu, a obsah, který po načtení posune rozložení.
- Najetí myší jako jediná odezva: na dotykovém zařízení prvek nereaguje vůbec. Každý prvek má stav stisknutí, fokus pro klávesnici a zablokovaný stav s důvodem.

## Jak je projít
1. **Všechno stejně:** najdi tři mezery, tři rádiusy a tři velikosti písma na jedné obrazovce. Jsou stejné, i když spojují různě důležité věci? Rozprostři je podle skupin a hierarchie.
2. **Kompozice:** je něco na střed, symetrické nebo ve stejných sloupcích, aniž to obsah potřebuje? Zarovnej vlevo, změň poměr sloupců nebo nahraď karty seznamem.
3. **Výchozí vzhled:** jmenuj jednu věc na obrazovce, která by v jiné aplikaci nebyla. Když žádná není, vrať se ke směru z `visual-design` (krok 2) a uplatni ho.
4. **Prázdno:** zakryj text. Je tam plocha bez obsahu i bez funkce? Zmenši ji, nebo jí dej skutečný obsah.
5. **Chování:** proklikej hlavní akci na pomalé síti, dvojím ťuknutím, s chybou a s omezeným pohybem.

Pak slepá kontrola: agent `ui-critic` dostane jen snímky a nic jiného. Když řekne, že obrazovka působí generovaně nebo šablonovitě, oprav, co jmenoval, jednou, a předej s tím, co řekl a co se opravilo. Opakovat to dál nemá cenu: honil bys vkus jednoho kritika.
