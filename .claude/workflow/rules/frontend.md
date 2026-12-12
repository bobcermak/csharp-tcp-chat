## Frontend
Projekt má UI. Každé tlačítko a ovládací prvek, který napíšeš nebo upravíš, odpoví na každý dotyk:
- Akce se serverem: během čekání je zablokovaná a ukazuje spinner, pak krátce potvrdí úspěch, při chybě řekne, co se stalo (u špatného kódu nebo hesla zatřese polem). Akce jde bezpečně zopakovat.
- Zablokované tlačítko řekne proč („Přidej kartu a pokračuj“), ne jen zešedne.
- Kopírování ukáže „Zkopírováno“. Mazání, které jde vrátit, proběhne hned a nabídne „Zpět“ místo potvrzovacího okna. Akce delší než 2 s ukazuje skutečný průběh.
- Animace 150 až 400 ms, na dotyk pružiny. Při omezeném pohybu (Reduce Motion) zůstane změna stavu bez pohybu. Každý stav má popis pro čtečku obrazovky.
- Každý vzor je jedna znovupoužitelná komponenta, kterou používají všechny obrazovky. Než ji napíšeš, hledej, jestli už v projektu není.

Vzhled bez šablony: vycházej z tokenů projektu, ne z výchozích hodnot knihovny. Mezery tvoří skupiny (mezi skupinami aspoň dvojnásobek), typografická škála má výrazné skoky, jedna akcentní barva s účelem. Bez gradientového textu, emoji v nadpisech, mřížky tří stejných karet, všeho na střed a animace na každé sekci. Texty a ukázková data jsou skutečné, žádné lorem ipsum. Plný seznam je v `.claude/skills/visual-design/tells.md`. Když UI působí genericky nebo uživatel chce nový vzhled, nabídni skill `visual-design`.

Další vzory (podržet pro potvrzení, posunout pro potvrzení, plus menu, přechod do detailu, haptika, liquid glass) a postupy podle frameworku jsou ve skillu `interactions`. Když uživatel chce, aby aplikace působila živěji nebo prémiově, nabídni audit tímto skillem.