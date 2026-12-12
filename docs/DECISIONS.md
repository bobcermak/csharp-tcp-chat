# Rozhodnutí

Proč je projekt navržený tak, jak je, a co jsme zamítli.

- Záznamy se nepřepisují. Když se rozhodnutí změní, přidá se nový záznam a u starého se změní jen stav.
- Výjimkou je záznam ve stavu `návrh`. Do schválení návrhu se smí upravit, po schválení se přepne na `Platí`. Když se návrh zruší, záznam se smaže.
- Nejnovější záznam je na konci.

Šablona:

```markdown
## D-000: Název
- **Datum:** RRRR-MM-DD
- **Stav:** návrh | Platí | Nahrazeno D-000 | Přesunuto do architektury A-000
- **Vazby:** T-000 (nepovinné)
- **Rozhodnutí:** Co platí.
- **Důvod:** Proč.
- **Zamítnuto:** Jaké varianty a proč.
```

## D-001: Protokol JSON řádků s polem type
- **Datum:** 2026-12-10
- **Stav:** Platí
- **Rozhodnutí:** Jedna zpráva = jeden řádek JSON ze `Common.Message`, druh zprávy určuje pole `type` s povinnými poli podle typu. Přihlášení je zpráva `hello` místo holého jména na prvním řádku jako v základu CSharpTcpChat. Řádek má limit délky (výchozí 256 kB).
- **Důvod:** Rooms, potvrzení, E2EE a soubory potřebují strukturovaná data. Server nemusí parsovat text a validace podle typu chrání před pádem na neplatném vstupu.
- **Zamítnuto:** Příkazy jako text v `content` (server by parsoval text, nepraktické pro šifrované bloby a chunky). Binární protokol (zbytečně složitý na ladění).

## D-002: TLS s pinningem otisku a souborem server.pin
- **Datum:** 2026-12-10
- **Stav:** Platí
- **Rozhodnutí:** Server použije self-signed certifikát ze `server.pfx` (při prvním startu ho vygeneruje), otisk vypíše a zapíše do `server.pin`. Klient přijme jen certifikát s otiskem z `--pin`, jinak ze `server.pin` v pracovním adresáři. Bez otisku se nepřipojí.
- **Důvod:** Pinning ověří self-signed certifikát bez instalace do systému a `server.pin` umožní spuštění bez argumentů na jednom PC.
- **Zamítnuto:** Důvěryhodný soubor `.cer` a úložiště Windows (víc ruční práce). TOFU (přijetí prvního certifikátu) by přijalo i podvržený certifikát.

## D-003: Soubory bez E2EE
- **Datum:** 2026-12-10
- **Stav:** Platí
- **Rozhodnutí:** Přenos souborů chrání jen TLS, server obsah chunků vidí (ale neukládá).
- **Důvod:** Zadání vyžaduje E2EE jen u soukromých zpráv. Šifrování chunků by přidalo práci a svázalo soubory s E2EE.
- **Zamítnuto:** Šifrovat chunky AES-GCM klíčem soukromých zpráv.

## D-004: Klíče E2EE jen v paměti
- **Datum:** 2026-12-10
- **Stav:** Platí
- **Rozhodnutí:** Klient generuje pár ECDH P-256 při každém spuštění a neukládá ho. Když protějšek přijde s novým klíčem, klient zobrazí varování s výzvou ověřit otisk přes `/fingerprint`. Salt HKDF a associated data stojí na veřejných klíčích, ne na jménech.
- **Důvod:** Bez správy soukromého klíče na disku. Nezávislost na jménech zabrání selhání šifrování kvůli velikosti písmen a `/nick`.
- **Zamítnuto:** Ukládání klíčů na disk (správa a ochrana soukromého klíče). Salt ze jmen (rozbíjí se při jiné velikosti písmen a po `/nick`).

## D-005: Router jen deleguje na třídy podle funkce
- **Datum:** 2026-12-10
- **Stav:** Platí
- **Rozhodnutí:** `Server/Router.cs` jen předá zprávu podle `type` třídě dané funkce (`RoomRouter`, `PrivateRelay`, `FileRelay`, `Session`). Celý `Message` se dodá v prvním úkolu.
- **Důvod:** Projekt dělají dva lidé souběžně. Každá funkce v samostatném souboru omezí konflikty v gitu.
- **Zamítnuto:** Jeden velký `switch` s logikou v `ChatServer.cs` jako v základu.

## D-006: Klíč protějšku se vyžádá před každou soukromou zprávou
- **Datum:** 2026-12-12
- **Stav:** Platí
- **Vazby:** T-004
- **Rozhodnutí:** Odesílatel pošle `keyRequest` před každou soukromou zprávou a šifruje klíčem z odpovědi `key` (ta nese `refId` dotazu). Příjemce při neúspěšném dešifrování jednou obnoví klíč odesílatele a zkusí to znovu.
- **Důvod:** Klíče jsou jen v paměti a vznikají při každém spuštění (D-004). Kdyby klient držel klíč z první zprávy, po přepojení protějšku by šifroval starým klíčem, zprávy by nešly přečíst a varování o změně klíče by se nikdy neukázalo. Round trip navíc je v lokální síti zanedbatelný.
- **Zamítnuto:** Klíč jen před první zprávou (původní návrh specu, viz výše). Obnova jen u příjemce (odesílatel by se o novém klíči dozvěděl až po restartu).