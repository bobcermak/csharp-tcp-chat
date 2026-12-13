# Úkoly

## Číslování
- Nadpis záznamu je pouze ID (`### T-001`); název je v poli `Název`.
- ID jdou postupně bez mezer: nové ID = nejvyšší existující ID v celém souboru + 1. Žádné číslo se nevynechává ani nerezervuje dopředu.
- Úkol, který závisí čistě na práci člověka, má za číslem písmeno H (`T-007H`). Číslo sdílí stejnou řadu jako ostatní úkoly, H řadu nepřerušuje.
- ID se nepřečíslovává, nepoužívá znovu a záznam se nemaže (zrušený úkol zůstává se stavem `zrušeno`), takže řada nikdy nemá díru.

## Sprinty
- Úkoly jsou rozdělené do sprintů. Každý sprint má sekci `## Sprint N (RRRR-MM-DD až RRRR-MM-DD)` s polem `Cíl` a pod ní své úkoly. Sprinty jdou za sebou bez mezer v číslech i v datech, délku určuje `sprintDays` v `.claude/workflow.json`.
- Úkol, který zatím do žádného sprintu nepatří, je v sekci `## Backlog` na konci souboru.
- Do kterého sprintu nový úkol patří, se domlouvá s uživatelem. Přesun do jiného sprintu přesune celý záznam, ID se nemění.
- Když sprint skončí, dokončené a zrušené úkoly v něm zůstanou. Nedokončené se po domluvě s uživatelem přesunou do dalšího sprintu nebo do backlogu a do `Poznámky` se připíše, ze kterého sprintu přišly.
- Nový sprint se zakládá, když dnešní datum je za koncem posledního sprintu a vzniká nebo se přesouvá úkol. Navazuje datem na předchozí.

## Pravidla úkolů
- Pořadí v souboru není závislost; závislosti jsou pouze v poli `Závislosti`.
- Implementační úkol má ve `Vazby` kritéria `AC-xxx.y`, která splní. Oprava chyby nebo refaktoring odkazuje na kritérium, které oprava splní, nebo nemá vazbu. Ostatní úkoly odkazují na `D-xxx`, nebo nemají vazbu.
- Stavy: `nezahajeno` → `dokonceno`, případně `blokovano` nebo `zruseno`. Úkol ke změně chování vzniká až se schváleným návrhem.
- `dokonceno` vyžaduje vyplněné pole `Ověření` se skutečným výsledkem. Úkol, který měnil chování projektu, má upravené dotčené specy a jeho návrhy jsou přepsané na platný text.
- Nadřazený úkol (`Typ: funkce`) zastřešuje podúkoly, které mají pole `Rodič`. Je `dokonceno`, až když v dokumentaci projektu nezůstal žádný jeho návrh, jeho požadavky jsou ve stavu `platí` a rozhraní jsou zapsaná v architektuře systému (když existuje). Podúkoly mohou být v různých sprintech.
- Blokovaný úkol má důvod a podmínku odblokování; zrušený zachová důvod a jeho návrhy se smažou.
- Když má projekt v `.claude/workflow.json` klíč `notionTasksDatabase`, je v Notionu zrcadlo tohoto souboru. Zdrojem pravdy je tento soubor, změny se do Notionu jen zapisují.

## Vzor sprintu (není sprint)

```markdown
## Sprint 1 (2026-01-05 až 2026-01-18)

- Cíl: Co má být na konci sprintu hotové a vidět.

### T-001
```

## Vzor záznamu (není úkol, nevyčerpává ID)

```markdown
### T-001

- Název: Stručný lidský název.
- Cíl: Pozorovatelný výsledek.
- Rodič: T-xxx, nebo žádný.
- Vazby: AC-xxx.y, D-xxx, nebo žádné.
- Rozsah: Co se mění; co je výslovně mimo úkol.
- Závislosti: T-xxx, nebo žádné.
- Riziko: Hlavní relevantní riziko.
- Hotovo když: Kritéria z `Vazby` jsou ověřená; případné další podmínky.
- Ověření:
  - Plán: Jaké kontroly se provedou a jak.
  - Výsledek: (vyplnit po provedení) revize, příkaz/postup, výstup,
    prostředí, neprovedené kontroly, odchylky.
- Stav: nezahajeno
- Poznámky: (volitelné) důvod blokace/zrušení, odkaz na akceptaci.
```

## Vzor nadřazeného úkolu funkce (není úkol, nevyčerpává ID)

```markdown
### T-002

- Název: Stručný lidský název funkce.
- Typ: funkce
- Požadavky: FR-xxx, NFR-xxx.
- Rozhraní: Rozhraní v architektuře systému, která funkce mění, nebo žádná.
- Rizika: Každé relevantní riziko ze sekce `Rizika` v `CLAUDE.md` → AC-xxx.y,
  nebo „netýká se“ s důvodem.
- Stav: nezahajeno
- Poznámky: (volitelné)
```

## Sprint 1 (2026-12-10 až 2026-12-10)

- Cíl: Základní úkoly ze zadání: soukromá zpráva /msg a seznam uživatelů /list fungují nad převzatým základem CSharpTcpChat.

### T-001

- Název: Základ projektu a protokol
- Cíl: Solution `TcpChat.sln` s projekty `Common`, `Server`, `Client` a `Tests` se sestaví a celý protokol je v `Common/`.
- Rodič: žádný
- Vazby: D-001, D-005
- Rozsah: Převzetí CSharpTcpChat bez projektu `Definitions`, projekt `Tests` (xUnit), `Message`, `MessageType`, `MessageValidator`, `LineReader` a `Limits` podle specs/protocol.md, kostra `Session` s odchozí frontou a writerem a `Router`, který jen deleguje (specs/server-sessions.md), port serveru z argumentu. Mimo úkol: logika jednotlivých funkcí.
- Závislosti: žádné
- Riziko: Neúplný `Message` donutí oba lidi později souběžně měnit `Message.cs`.
- Hotovo když: `dotnet build` projde, unit testy `LineReader` (limit řádku) a `MessageValidator` (povinná pole každého typu) projdou.
- Ověření:
  - Plán: `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes`.
  - Výsledek: 2026-12-12, Windows 10, .NET SDK 9.0.301, necommitnutý stav nad 96afa31. `dotnet build`: 0 chyb, 0 upozornění. `dotnet test`: 135 úspěšných, 0 neúspěšných, 0 přeskočených, pětkrát po sobě. Pokrytí: `LineReaderTests` (limit řádku včetně přesně na limitu, CRLF na limitu, řádek bez `\n` přes limit, rozdělení přes bloky a UTF-8), `MessageValidatorTests` (platný vzor pro každý typ, chybějící a špatná povinná pole, jména, místnosti, parsování a `refId`), `ServerOptionsTests` a `ServerSkeletonTests` (neplatný vstup před `hello` dostane `error` a odpojení, příliš dlouhý řádek odpojí jen svého klienta, server dál přijímá). `dotnet format --verify-no-changes`: bez změn. Ručně: `Server.dll 6464` vypíše „Server listening on port 6464.“, `--max-line 1000` a `abc` skončí hláškou a kódem 1. Odchylky: přihlášení, `/list`, `/nick` a třídy `RoomRouter`, `PrivateRelay`, `FileRelay` jsou kostry, které odpoví `error` „not available yet“. Logiku doplní T-002, T-004, T-005, T-006 a T-010. Klient je převzatý základ upravený na nový protokol (`hello` s klíčem ECDH, chat, `/list`, `/quit`, čištění řídicích znaků), zbytek je v T-003.
- Stav: dokonceno
- Poznámky: Dělá Bohuslav Čermák.

### T-002

- Název: Přihlášení, veřejný chat, /list a odpojení
- Cíl: Klienti se přihlásí zprávou `hello`, píšou do veřejného chatu a vidí seznam uživatelů. Špatný nebo pomalý klient neovlivní ostatní.
- Rodič: žádný
- Vazby: AC-001.1, AC-001.2, AC-001.3, AC-003.1, NFR-001
- Rozsah: `UserRegistry`, přihlášení a validace jména a klíče, veřejný chat přes `RoomManager` (jen veřejná místnost), `/list`, odpojení s úklidem, ochrana proti zahlcení 50 zpráv/s (specs/server-sessions.md, specs/rooms-history.md). Mimo úkol: místnosti, historie, `/nick`.
- Závislosti: T-001
- Riziko: Souběžné zápisy a odpojení uprostřed broadcastu shodí jiného klienta.
- Hotovo když: Kritéria z `Vazby` jsou ověřená integračními testy se serverem na localhostu.
- Ověření:
  - Plán: `dotnet test` s integračními testy pro každé kritérium.
  - Výsledek: 2026-12-12, Windows 10, .NET SDK 9.0.301, necommitnutý stav nad 810a8a7. Integrační testy se serverem na localhostu (`Tests/LoginAndPublicChatTests.cs`): AC-001.1 `Ac001_1_ChatReachesOthersAndDisconnectIsAnnounced`, AC-001.2 `Ac001_2_EmptyOrTakenNameGetsErrorAndDisconnectOthersSeeNothing` (prázdné, stejné a jinak velké jméno), AC-001.3 `Ac001_3_SlowClientIsDisconnectedOthersContinue` (zmenšená fronta 20 zpráv a buffery soketů, jinak výchozí chování), AC-003.1 `Ac003_1_ListReturnsAllConnectedUsers`, NFR-001 `Nfr001_BadInputNeverBreaksOtherClients` (neplatný JSON, neznámý `type`, řádek přes limit, další klient dál chatuje). Navíc: neplatný a cizí klíč (P-384, explicitní parametry), druhé `hello` po zamítnutí, timeout `hello`, strop 50 řádků/s, přepsání `sender`. `dotnet build`: 0 chyb, 0 upozornění. `dotnet test`: 153 úspěšných, 0 neúspěšných, 0 přeskočených, třikrát po sobě po opravách z review. `dotnet format --verify-no-changes`: bez změn. Ručně: server na portu 6470 a dva klienti `Client.dll`, Bob viděl „alice se připojil/a.“, „alice: ahoj vsichni“ a „alice se odpojil/a.“, Alice dostala `/list` „alice, bob“. Odchylky: historie při vstupu, `/join`, `/leave`, `/rooms` a `/nick` zůstávají na T-005 a T-006 a odpovídají `error` „zatím není k dispozici“.
- Stav: dokonceno
- Poznámky: Dělá Bohuslav Čermák.

### T-003

- Název: Klient: argumenty, příkazy a zobrazení
- Cíl: Klient bere adresu a port z argumentů, rozpozná všechny příkazy, `/msg` pošle celý víceslovný text a `/help` vypíše příkazy.
- Rodič: žádný
- Vazby: AC-002.1
- Rozsah: `Program`, `ChatClient`, `CommandParser`, `ConsoleView` s čištěním řídicích znaků (specs/client.md). Mimo úkol: šifrování, soubory, TLS.
- Závislosti: T-001
- Riziko: Text od jiného uživatele podvrhne systémovou zprávu přes řídicí znaky.
- Hotovo když: Unit testy `CommandParser` (všechny příkazy, víceslovný text, chybějící argumenty) a čištění výstupu projdou. AC-002.1 se ověří celé až s T-004.
- Ověření:
  - Plán: `dotnet test`, ruční spuštění klienta s `/help`.
  - Výsledek: 2026-12-12, Windows 10, .NET SDK 9.0.301, necommitnutý stav nad 40a38e6. `Tests/ClientTests.cs`: `CommandParserTests` (všechny příkazy, víceslovný text `/msg B ahoj jak  se máš` celý, mezery navíc, `#room`, chybějící a nadbytečné argumenty, neplatná jména a místnosti, text přes 2000 znaků), `ConsoleViewTests` (ESC, CR/LF, C1, bidi, zero-width, oddělovače, tagy mimo BMP; formát chatu, místnosti, historie, systému, chyb, seznamů, soukromé zprávy; `/help` obsahuje všechny příkazy), `ClientOptionsTests`, `ChatClientTests` (skutečný klient proti testovacímu serveru: opakovaný dotaz na jméno, přihlášení, chat dojde druhému uživateli, chyby příkazů, `/list`, `/quit`; obsazené jméno, nedostupný server, server bez odpovědi). `dotnet build`: 0 chyb, 0 upozornění. `dotnet test`: 228 úspěšných, 0 neúspěšných, 0 přeskočených, třikrát po sobě. `dotnet format --verify-no-changes`: bez změn. Ručně: server na portu 6471, `Client.dll 127.0.0.1 6471`, vstup `alice`, `/help` (výpis všech příkazů s diakritikou), `ahoj`, `/bogus`, `/list`, `/quit`, kód 0; `Client.dll x 99999` vypíše použití a kód 1. AC-002.1 je ověřené jen pro parsování `/msg`, celé až s T-004.
- Stav: dokonceno
- Poznámky: Dělá Bohuslav Čermák.

### T-004

- Název: Soukromé zprávy s E2EE
- Cíl: `/msg` doručí šifrovanou zprávu jen příjemci, server vidí jen šifrovaný obsah a `/fingerprint` ukáže otisky klíčů.
- Rodič: žádný
- Vazby: AC-002.1, AC-002.2, AC-010.1, AC-010.2, AC-010.3
- Rozsah: `KeyStore`, `E2eeCrypto`, `PrivateMessenger`, `PrivateRelay` (bez potvrzení o přečtení), `/fingerprint`, ochrana proti replay (specs/private-e2ee.md). Mimo úkol: `/msgr`.
- Závislosti: T-002, T-003
- Riziko: Podvržený klíč nebo opakovaný nonce v AES-GCM.
- Hotovo když: Kritéria z `Vazby` jsou ověřená.
- Ověření:
  - Plán: Unit testy šifrování (pozměněný ciphertext, změna klíče, jiná velikost písmen ve jméně), integrační test s kontrolou zpráv procházejících serverem.
  - Výsledek: 2026-12-12, Windows 10, .NET SDK 9.0.301, necommitnutý stav nad 0624618. Unit testy (`Tests/E2eeTests.cs`): AC-010.2 `Ac010_2_TamperedMessageIsRejected` (ciphertext, tag, nonce, AD, jiný klíč) a `Ac010_2_TamperedIncomingMessageIsDroppedWithWarning`, AC-010.3 `Ac010_3_ChangedKeyShowsWarningWithNewFingerprint`. Dále shodný klíč na obou stranách, unikátní nonce u 1000 zpráv, odmítnutí klíče mimo P-256, replay, obnova klíče po přepojení, timeout, cizí a nevyžádaný klíč, jeden dotaz na uživatele, žádná záplava dotazů z nečitelných zpráv. Integrační testy (`Tests/PrivateMessageTests.cs`, skuteční klienti a server na localhostu): AC-002.1 a AC-010.1 `Ac002_1_And_Ac010_1_OnlyRecipientReadsAndServerSeesOnlyCiphertext` (B vidí „A (soukromě): ahoj jak se máš“, C nic, proxy mezi A a serverem nezachytila otevřený text), AC-002.2 `Ac002_2_UnknownRecipientGetsError`, přepojení příjemce s novým klíčem (zpráva dojde, odesílatel dostane varování), shodné otisky, server přeposílá jen šifrovaná pole. `dotnet build`: 0 chyb, 0 upozornění. `dotnet test`: 265 úspěšných, 0 neúspěšných, 0 přeskočených, pětkrát po sobě. `dotnet format --verify-no-changes`: bez změn. Ručně: server na portu 6472 a dva klienti, bob dostal „alice (soukromě): ahoj jak se máš“, `/msg nikdo x` vypsal „Uživatel nikdo není připojen.“, `/fingerprint` na obou stranách ukázal křížově stejné otisky. Odchylka od původního návrhu: klíč se žádá před každou zprávou (D-006). `/msgr` a `receipt` zůstávají na T-007.
- Stav: dokonceno
- Poznámky: Dělá Bohuslav Čermák.

## Sprint 2 (2026-12-11 až 2026-12-11)

- Cíl: Střední úkoly ze zadání: /nick, místnosti s historií, potvrzení o přečtení a rate limiting.

### T-005

- Název: Změna jména /nick
- Cíl: Uživatel změní jméno, ostatní to vidí a obsazené jméno server zamítne.
- Rodič: žádný
- Vazby: AC-004.1, AC-004.2, AC-004.3
- Rozsah: `nick` a `nickChanged` v `Session` a `UserRegistry` (specs/server-sessions.md). Mimo úkol: klientská část kromě zobrazení oznámení.
- Závislosti: T-002
- Riziko: Souběžné přejmenování na stejné jméno.
- Hotovo když: Kritéria z `Vazby` jsou ověřená.
- Ověření:
  - Plán: Integrační testy a unit test souběhu `TryRename`.
  - Výsledek: 2026-12-12, Windows 10, .NET SDK 9.0.301, necommitnutý stav nad 787b124. Testy v `Tests/NickTests.cs`: AC-004.1 `Ac004_1_EveryoneSeesRenameAndListShowsNewName` (oba vidí `nickChanged` A → Alice, `/list` ukazuje Alice, chat chodí pod novým jménem) a `Ac004_1_PrivateMessagesReachRenamedUser` (skutečné klienty `ChatClient`: C vidí „A je nyní Alice.“ a `/msg Alice` dojde zašifrovaně), AC-004.2 `Ac004_2_TakenEmptyOrSameNameGivesErrorOnlyToRequester` (obsazené jméno, jiná velikost písmen cizího jména, prázdné jméno, stejné jméno: `error` jen žadateli, `/list` beze změny, B nic nevidí), AC-004.3 `Ac004_3_ConcurrentRenameToSameNameLetsExactlyOneWin` (200 kol dvou souběžných `TryRename` na „X“ a „x“ s bariérou, vždy právě jeden uspěje). Navíc: uvolnění starého jména, změna velikosti písmen vlastního jména, přejmenování neregistrované relace. `dotnet build`: 0 chyb, 0 upozornění. `dotnet test`: 276 úspěšných, 0 neúspěšných, 0 přeskočených, pětkrát po sobě po opravách z review. `dotnet format --verify-no-changes`: bez změn. Odchylky: `/nick` zatím nepočítá rate limit, protože `RateLimiter` ještě neexistuje. Opakované přejmenování tak do T-008 brzdí jen strop 50 zpráv/s.
- Stav: dokonceno
- Poznámky: Dělá Bohuslav Čermák.

### T-006

- Název: Místnosti a historie
- Cíl: `/join`, `/leave`, `/rooms` a `/msg #room` fungují a nový uživatel dostane posledních 50 zpráv.
- Rodič: žádný
- Vazby: AC-006.1, AC-006.2, AC-009.1, AC-009.2, AC-009.3
- Rozsah: `RoomRouter`, `RoomManager`, `Room`, `History` (specs/rooms-history.md). Mimo úkol: soukromé zprávy.
- Závislosti: T-002
- Riziko: Závod mezi přehráním historie a novou zprávou.
- Hotovo když: Kritéria z `Vazby` jsou ověřená.
- Ověření:
  - Plán: Integrační testy pro každé kritérium.
  - Výsledek: 2026-12-12, Windows 10, .NET SDK 9.0.301, necommitnutý stav nad 5118bd2. Testy v `Tests/RoomTests.cs`: AC-006.1 `Ac006_1_NewUserGetsLast50PublicMessagesInOrder` (60 zpráv, C dostane 11 až 60 s `history = true` ve správném pořadí, další zpráva už živě), AC-006.2 `Ac006_2_PrivateMessageIsNotStoredInHistory` (unit test: po soukromé zprávě přes `PrivateRelay` a jedné veřejné je v historii jen veřejná), AC-009.1 `Ac009_1_RoomMessageReachesOnlyMembers`, AC-009.2 `Ac009_2_RoomsListsRoomsWithCountsAndLeaveReturnsToPublic` (`#x (1)`, `#y (2)`, zánik prázdné místnosti, po `/leave` chat do veřejného), AC-009.3 `Ac009_3_MessageToRoomYouAreNotInGivesError` (z veřejného chatu i z jiné místnosti). Navíc: přehrání historie místnosti při `join` a její zánik s místností, opakovaný `join` a `leave` ve veřejném chatu, kruhový buffer `History`, zahození cizích polí z `chat` naživo i v historii, `--history` v `ServerOptionsTests`. `dotnet build`: 0 chyb, 0 upozornění. `dotnet test`: 291 úspěšných, 0 neúspěšných, 0 přeskočených, pětkrát po sobě po opravách z review. `dotnet format --verify-no-changes`: bez změn. Ručně: server na portu 6481 a dva klienti `Client.dll`, bob dostal při přihlášení „alice: zprava pred bobem“, po `/join #x` viděl „[#x] alice: ahoj v x“, `/msg #y nic` vrátilo „Nejsi v místnosti #y.“, alice dostala „Místnosti: #x (2)“ a po `/leave` „Jsi ve veřejném chatu.“. Odchylky: `join`, `leave` a `rooms` zatím nepočítají rate limit, opakované přepínání místností do T-008 brzdí jen strop 50 zpráv/s.
- Stav: dokonceno
- Poznámky: Dělá Bohuslav Čermák.

### T-007

- Název: Potvrzení o přečtení /msgr
- Cíl: Odesílatel `/msgr` dostane potvrzení, že příjemce zprávu zobrazil. Podvržená potvrzení server zahodí.
- Rodič: žádný
- Vazby: AC-005.1, AC-005.2, AC-007.3
- Rozsah: `/msgr`, `receipt` v klientovi a evidence čekajících potvrzení v `PrivateRelay` (specs/private-e2ee.md).
- Závislosti: T-004
- Riziko: Záplava potvrzení zahltí frontu cizího uživatele.
- Hotovo když: Kritéria z `Vazby` jsou ověřená.
- Ověření:
  - Plán: Integrační testy, včetně potvrzení bez odpovídající zprávy.
  - Výsledek: 2026-12-12, Windows 10, .NET SDK 9.0.301, necommitnutý stav nad 76770ad. Integrační testy v `Tests/ReceiptTests.cs`: AC-005.1 `Ac005_1_SenderGetsReceiptReferringToTheMessage` (skuteční klienti přes záznamovou proxy: B zprávu vidí, A vypíše „B si přečetl/a zprávu (…)“, `refId` potvrzení = `id` soukromé zprávy s `requestReceipt`), AC-005.2 `Ac005_2_PlainPrivateMessageSendsNoReceipt` (po `/msg` neprojde žádný `receipt`), AC-007.3 `Ac007_3_ForgedReceiptIsDroppedAndReceiptFloodDisconnectsOnlySender` (podvržené potvrzení server tiše zahodí, 60 potvrzení naráz odpojí jen odesílatele, bob nic nedostane a dál chatuje). Navíc: `ReceiptPassesOnlyFromRecipientOfAMessageThatAskedForIt` (potvrzení zprávy bez žádosti, od cizího uživatele a druhé potvrzení neprojdou), potvrzení po přejmenování odesílatele, unit testy `PendingReceipts` (spotřebování, 60 s, strop 100 bez potvrzených, úklid po odpojení) a `PrivateMessenger` (jedno potvrzení po zobrazení, žádné po replay, server nemůže přepnout `requestReceipt`, strop 10 potvrzení/s, náhled nerozdělí emoji). `dotnet build`: 0 chyb, 0 upozornění. `dotnet test`: 304 úspěšných, 0 neúspěšných, 0 přeskočených, desetkrát po sobě po opravách z review. `dotnet format --verify-no-changes`: bez změn. Ručně: server na portu 6482 a dva klienti `Client.dll`, alice po `/msgr bob ahoj, prectes si to?` vypsala „bob si přečetl/a zprávu (ahoj, prectes si to?)“, po `/msg` žádné potvrzení. Odchylky: oproti návrhu server neověřuje `target` receiptu, potvrzení doručí uložené relaci odesílatele (kvůli `/nick` mezi zprávou a potvrzením), a klient posílá nejvýš 10 automatických potvrzení za sekundu. Obojí je zapsané ve specu private-e2ee a 2026-12-12 to schválil Bohuslav Čermák.
- Stav: dokonceno
- Poznámky: Dělá Bohuslav Čermák.

### T-008

- Název: Rate limiting
- Cíl: Nad 5 zpráv za sekundu server varuje a při opakování ztlumí uživatele na 10 s.
- Rodič: žádný
- Vazby: AC-007.1, AC-007.2
- Rozsah: `RateLimiter` s `TimeProvider` a jeho napojení v `Session` (specs/rate-limit.md).
- Závislosti: T-002
- Riziko: Limit blokuje systémové zprávy nebo jde obejít.
- Hotovo když: Kritéria z `Vazby` jsou ověřená.
- Ověření:
  - Plán: Unit testy s řízeným časem.
  - Výsledek: 2026-12-12, Windows 10, .NET SDK 9.0.301, necommitnutý stav nad 6946fac. Unit testy s řízeným časem a výchozími hodnotami v `Tests/RateLimitTests.cs`: AC-007.1 `Ac007_1_SixthMessageWithinOneSecondIsDroppedWithWarning`, AC-007.2 `Ac007_2_SecondExceedWithin30SecondsMutesFor10SecondsThenMessagesPass` (ztlumení, „Ztlumen/a ještě 6 s.“, po 10 s opět 5 zpráv). Navíc: překročení po 30 s jen varuje, vložená dávka 20 řádků jen varuje, po ztlumení první překročení jen varuje, během ztlumení nejvýš jedna odpověď za sekundu, zahozené zprávy nezaplní okno. Integrační testy: 6 chatů naráz (5 doručeno ostatním, odesílatel varován), `keyRequest`, `receipt` a neplatné zprávy se nepočítají, `--rate`, `--warn-window` a `--mute` v `ServerOptionsTests`. AC-007.3 ověřil už T-007. `dotnet build`: 0 chyb, 0 upozornění. `dotnet test`: 321 úspěšných, 0 neúspěšných, 0 přeskočených, pětkrát po sobě po opravách z review. `dotnet format --verify-no-changes`: bez změn. Ručně: server na portu 6483 a klient `Client.dll`, 8 vložených řádků prošlo 5 a přišlo varování, další dávka o 1,5 s později ztlumila („Ztlumen/a na 10 s.“, pak „Ztlumen/a ještě 8 s.“), po 10 s zpráva prošla. Odchylky: zbytek dávky do 1 s od varování se zahodí bez ztlumení (spec počítal s tím, že vložení řádků jen varuje, bez tohoto pravidla by 7 vložených řádků rovnou ztlumilo) a `--rate` má horní mez 40 kvůli stropu proti zahlcení. Obojí je zapsané ve specu rate-limit a 2026-12-12 to schválil Bohuslav Čermák. Testovací server má limit vypnutý, aby ostatní integrační testy mohly posílat rychle.
- Stav: dokonceno
- Poznámky: Dělá Bohuslav Čermák.

## Sprint 3 (2026-12-12 až 2026-12-12)

- Cíl: Pokročilé úkoly ze zadání (TLS, soubory) a připravené odevzdání s README.

### T-009

- Název: TLS a server.pin
- Cíl: Spojení běží přes TLS a klient přijme jen certifikát se správným otiskem.
- Rodič: žádný
- Vazby: AC-008.1, AC-008.2, D-002
- Rozsah: `Server/Tls.cs`, `Client/Tls.cs`, generování `server.pfx` a zápis `server.pin` (specs/tls.md).
- Závislosti: T-002, T-003
- Riziko: SChannel na Windows odmítne certifikát vygenerovaný jen v paměti.
- Hotovo když: Kritéria z `Vazby` jsou ověřená, včetně prvního startu v prázdném adresáři.
- Ověření:
  - Plán: Integrační testy se správným a špatným otiskem v čistém adresáři.
  - Výsledek: 2026-12-13, macOS (Darwin 25.6), .NET SDK 10.0.102, necommitnutý stav nad 90eaebd. `Tests/TlsTests.cs`: AC-008.1 `Ac008_1_CorrectPinConnectsAndChatWorks` (skutečný klient s pinem, chat oběma směry) a `Ac008_1_FirstStartInEmptyDirectoryGeneratesCertificateAndClientUsesServerPin` (`Tls.Prepare` v prázdném dočasném adresáři vygeneruje `server.pfx` a `server.pin`, server s tímto certifikátem, klient bez `--pin` čte `server.pin` a přihlásí se); AC-008.2 `Ac008_2_WrongPinIsRejectedAndNothingIsSent` (špatný pin, klient vypíše očekávaný i skutečný otisk, kód 1, proxy s ukončením TLS nezaznamenala žádný řádek, na serveru není přihlášený) a `Ac008_2_ForeignCertificateIsRejectedAndNothingIsSent` (útočník s jiným certifikátem mezi klientem a serverem). Navíc: chybějící a neplatný `server.pin`, server bez odpovědi na handshake, klient bez TLS je odpojen a ostatní pokračují, druhý start načte stejný certifikát bez varování, poškozený PFX se nepřepíše, parametry certifikátu, `--cert`, normalizace pinu. Mutační kontrola: s callbackem, který přijme každý certifikát, oba testy AC-008.2 selžou. Stávající testy běží přes TLS (`TestServer`, `TestClient` a `RecordingProxy` ukončují TLS). `dotnet build`: 0 chyb, 0 upozornění. `dotnet test`: 341 úspěšných, 1 neúspěšný, 0 přeskočených, třikrát po sobě; neúspěšný je `PublicKeyWithExplicitCurveParametersIsRejected`, který na macOS selhává i bez změn úkolu (export explicitních parametrů křivky tu .NET nepodporuje), na Windows neověřeno. `dotnet format --verify-no-changes`: bez změn. Ručně: server `Server.dll 6475` v prázdném adresáři vypsal varování a otisk a vytvořil `server.pfx` a `server.pin`; klient ze stejného adresáře bez `--pin`: přihlášení, chat, `/list`, `/quit`, kód 0; klient s `--pin aaaa…`: hláška nesouhlasu s oběma otisky, kód 1; klient z jiného adresáře bez pinu: hláška, kde otisk najít, kód 1. Neprovedeno: ověření na Windows (riziko SChannel; certifikát se vždy načítá ze souboru podle specu). Odchylky: README (`--pin`, stav TLS, `tools/Spy`) zůstává na T-011.
- Stav: dokonceno
- Poznámky: Dělá Filip Patrman. Implementace a testy 2026-12-13 Filip Patrman.

### T-010

- Název: Přenos souborů
- Cíl: `/send` přenese soubor do 1 MB po chuncích a příjemce ho bezpečně uloží do `downloads/`.
- Rodič: žádný
- Vazby: AC-011.1, AC-011.2, AC-011.3, AC-011.4, AC-011.5, AC-011.6, D-003
- Rozsah: `FileSender`, `FileReceiver`, `SafeFileName`, `FileRelay` (specs/file-transfer.md).
- Závislosti: T-002, T-003
- Riziko: Zápis mimo `downloads/` nebo uložení poškozeného souboru.
- Hotovo když: Kritéria z `Vazby` jsou ověřená.
- Ověření:
  - Plán: Unit testy `SafeFileName` a skládání chunků, integrační test přenosu a odpojení uprostřed.
  - Výsledek: 2026-12-13, macOS (Darwin 25.6), .NET 9, necommitnutý stav nad 213fc94. `Tests/FileTransferTests.cs`: AC-011.1 `Ac011_1_FileOf200KbArrivesIdenticalAndBothSidesSeeConfirmation` (dva skuteční klienti přes server, bajtově shodný soubor, potvrzení na obou stranách), AC-011.2 `Ac011_2_WrongSha256SavesNothingAndReportsError`, `Ac011_2_MissingChunkSavesNothingAndReportsError` (příjemce) a `Ac011_2_ErrorResultIsShownToSender` (odesílatel), AC-011.3 `CleansName` (`..\..\x.exe` → `x.exe`, rezervované názvy, neplatné a řídicí znaky) a `Ac011_3_NameWithPathIsSavedOnlyInsideDownloads`, AC-011.4 `Ac011_4_FileOverLimitIsNotSent` a `Ac011_4_DefaultLimitIsOneMegabyte`, AC-011.5 `Ac011_5_SenderDisconnectCancelsTransferForRecipient` (server) a `Ac011_5_SenderDisconnectLeavesNothingAtRecipient` (skutečný klient), AC-011.6 `Ac011_6_TwentyFirstFileIsRejected` a `Ac011_6_FileOverTwentyMegabytesInTotalIsRejected`. Navíc: skládání chunků v libovolném pořadí, prázdný soubor, duplicitní, mimo rozsah a špatně velký chunk, nepřepsání existujícího souboru, timeouty 30 s na obou stranách, zrušení serverem, zastavení přenosu po odpovědi rate limitu na `fileStart`, `FileRelay` (nepřipojený příjemce, limit serveru, druhý souběžný přenos, víc dat než ohlášeno, cizí chunk a cizí `fileResult` zahozené, timeout, odpojení příjemce), `--max-file` serveru a klienta včetně horní meze 2 MB. D-003: chunky jdou jen přes TLS bez dalšího šifrování. `dotnet build`: 0 chyb, 0 upozornění. `dotnet test`: 407 úspěšných, 1 neúspěšný, 0 přeskočených, třikrát po sobě. Neúspěšný je `PublicKeyWithExplicitCurveParametersIsRejected` z T-002, padá i na čistém 213fc94 s `PlatformNotSupportedException` (macOS neumí explicitní parametry křivky), na Windows ho tato změna neovlivňuje. `dotnet format --verify-no-changes`: bez změn. Ručně: server na portu 6472, `Client.dll` alice a bob, `/send bob photo.jpg` (200 kB): alice „Soubor photo.jpg doručen uživateli bob.“, bob „alice posílá soubor photo.jpg (200 kB).“ a „Soubor photo.jpg od alice uložen do …/downloads/photo.jpg“, `cmp` shodný; neexistující soubor vypíše chybu a nic nepošle. Z review navíc: horní mez `--max-file` 2 MB kvůli stropu 50 řádků/s a odchozí frontě 4 MB, klient zastaví přenos po `error` nebo `system` s `refId` svého `fileStart` (obojí schválil Filip Patrman 2026-12-13; tichý zahozený `fileStart` končí po 30 s hláškou o nepotvrzení), kontrola příjemce po zaevidování přenosu, zrušení vidí při poslání sobě samému obě strany.
- Stav: dokonceno
- Poznámky: Dělá Filip Patrman.

### T-011

- Název: README a ruční ověření spuštění
- Cíl: README popisuje spuštění serveru a klienta, otisk certifikátu a všechny příkazy. Postup z README funguje.
- Rodič: žádný
- Vazby: AC-012.1
- Rozsah: `README.md` (spuštění, `server.pin`, příkazy, kdo co udělal).
- Závislosti: T-009
- Riziko: README neodpovídá skutečnému chování.
- Hotovo když: AC-012.1 je ověřené podle README na čistém klonu.
- Ověření:
  - Plán: Ruční postup z README na čistém klonu.
  - Výsledek: 2026-12-13, macOS (Darwin 25.6), .NET SDK 10.0.102, čistý klon e862f53 s novým README. Ruční postup z README: `dotnet build` bez chyb; `dotnet run --project Server` v kořeni klonu vypsal varování o novém certifikátu a otisk, vytvořil `server.pfx` a `server.pin` a poslouchá na 6464. AC-012.1: `dotnet run --project Client` ze stejného adresáře bez argumentů: přihlášení jako alice, chat, `/list`, `/quit`, kód 0; klient z jiného adresáře s `127.0.0.1 6464 --pin <otisk>`: přihlášení jako bob, `/list`, `/quit`, kód 0. Navíc podle README: z jiného adresáře bez pinu hláška, kde otisk najít, kód 1; se špatným pinem výpis očekávaného i skutečného otisku, kód 1; `tools/Spy` na 6465: oba klienti přes něj prošli, `/send bob` souboru 200 kB doručen a bajtově shodný v `downloads/`, ve 2326 zachycených řádcích není ani jednou text zprávy ani jméno. Automaticky AC-012.1 pokrývají už testy T-009 (`Ac008_1_…`). `dotnet build`: 0 chyb, 0 upozornění. `dotnet test`: 407 úspěšných, 1 neúspěšný (`PublicKeyWithExplicitCurveParametersIsRejected`, známý problém macOS z T-009), 0 přeskočených. `dotnet format --verify-no-changes`: bez změn. `/code-review`: bez nálezů. Neprovedeno: ověření na Windows.
- Stav: dokonceno
- Poznámky: Dělá Filip Patrman. README (spuštění, příkazy, konfigurace, funkce, architektura, `tools/Spy`, kdo co udělal) udělal 2026-12-12 Bohuslav Čermák. Filipovi zbývá doplnit postup s `server.pin` po T-009, přepnout TLS a soubory v tabulce funkcí na hotové a ručně ověřit postup na čistém klonu. Doplnění README (`server.pin`, `--pin`, `--cert`, `--max-file`, `/send`, TLS u `tools/Spy`, kdo co udělal) a ruční ověření 2026-12-13 Filip Patrman.

## Backlog