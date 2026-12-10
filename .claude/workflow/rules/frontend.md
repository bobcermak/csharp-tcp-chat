## Frontend
Projekt má UI. Každé tlačítko a ovládací prvek, který napíšeš nebo upravíš, odpoví na každý dotyk:
- Akce se serverem: během čekání je zablokovaná a ukazuje spinner, pak krátce potvrdí úspěch, při chybě řekne, co se stalo (u špatného kódu nebo hesla zatřese polem). Akce jde bezpečně zopakovat.
- Zablokované tlačítko řekne proč („Přidej kartu a pokračuj“), ne jen zešedne.
- Kopírování ukáže „Zkopírováno“. Mazání, které jde vrátit, proběhne hned a nabídne „Zpět“ místo potvrzovacího okna. Akce delší než 2 s ukazuje skutečný průběh.
- Animace 150 až 400 ms, na dotyk pružiny. Při omezeném pohybu (Reduce Motion) zůstane změna stavu bez pohybu. Každý stav má popis pro čtečku obrazovky.
- Každý vzor je jedna znovupoužitelná komponenta, kterou používají všechny obrazovky. Než ji napíšeš, hledej, jestli už v projektu není.

Další vzory (podržet pro potvrzení, posunout pro potvrzení, plus menu, přechod do detailu, haptika, liquid glass) a postupy podle frameworku jsou ve skillu `interactions`. Když uživatel chce, aby aplikace působila živěji nebo prémiově, nabídni audit tímto skillem.