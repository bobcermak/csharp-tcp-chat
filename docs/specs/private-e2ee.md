# Soukromé zprávy a E2EE

Soukromé zprávy mezi dvěma uživateli: výměna klíčů, šifrování, potvrzení o přečtení a ověření otisku. Nepatří sem TLS (tls), zprávy do místností (rooms-history) ani soubory (ty E2EE nejsou, viz DECISIONS).

Stav: schváleno. Vazby: T-007.
Kód: `Client/E2ee/KeyStore.cs`, `Client/E2ee/E2eeCrypto.cs`, `Client/E2ee/PrivateMessenger.cs`, `Server/PrivateRelay.cs`. Požadavky: FR-002, FR-005, FR-010.

## Jak funguje

Klíče:
- Klient při startu vygeneruje pár ECDH P-256 (jen v paměti, nový při každém spuštění) a pošle veřejný klíč v `hello`. Server ho ověří a uloží k relaci (server-sessions).
- Před **každou** soukromou zprávou uživateli B klient pošle `keyRequest` (`target = B`) a zprávu zašifruje až klíčem z odpovědi (D-006). Server odpoví `key` s kanonickým jménem a klíčem B a `refId` = id dotazu, nebo `error` „Uživatel B není připojen.“ se stejným `refId`. Akce čekající na klíč (odeslání, otisk, dešifrování) drží klient podle id dotazu. Pro jednoho uživatele běží nejvýš jeden dotaz, další akce se k němu přidají (max 20, další se odmítnou). Timeout 5 s běží až od úspěšného odeslání dotazu, pak chyba „Zpráva pro B se neodeslala: klíč nepřišel.“. Odpověď `key` klient přijme jen jako odpověď na vlastní čekající dotaz a jen se jménem, na které se ptal (jinak chyba „Server poslal klíč uživatele X místo B“ a nic se neodešle). Nevyžádané `key` ignoruje.
- Příjemce, který klíč odesílatele nezná, si ho vyžádá stejně a zprávu dešifruje po odpovědi. Když dešifrování známým klíčem selže, klíč odesílatele jednou obnoví a zkusí to znovu (odesílatel se mohl znovu připojit s novým klíčem). Obnovu po selhání spustí nejvýš jednou za 2 s na odesílatele, takže záplava nečitelných zpráv nevyvolá záplavu dotazů a neodpojí příjemce stropem zahlcení. Když odesílatel mezitím odešel (`error` na dotaz), klient vypíše „Soukromou zprávu od A nejde přečíst: uživatel už není připojen.“.
- `KeyStore` je slovník kanonické jméno → veřejný klíč (porovnání bez ohledu na velikost písmen). Když pro stejné jméno přijde jiný klíč (přepojení, cizí uživatel po `nick`), klient zobrazí varování „B má nový klíč (znovu připojen?), ověř otisk /fingerprint B“. Po `nickChanged` přesune záznam ze starého jména na nové.
- Neplatný klíč od serveru (import nebo derivace selže): chyba „Neplatný klíč uživatele B“, zpráva se nepošle, klient běží dál.
- `/fingerprint jméno`: vždy si nejdřív vyžádá aktuální klíč. Zobrazí SHA-256 otisk veřejného klíče protějšku a vlastní otisk (prvních 16 bajtů hex po skupinách), aby je šlo porovnat mimo chat.

Šifrování:
- Sdílené tajemství ECDH, z něj HKDF-SHA256 klíč AES-256. Info `TcpChat-E2EE-v1`, salt = SPKI bajty obou veřejných klíčů seřazené ordinálně a spojené. Nezávisí na jménech, takže velikost písmen ani `/nick` šifrování nerozbijí. Stejný klíč pro oba směry.
- Každá zpráva: náhodný 12bajtový nonce, AES-GCM s 16bajtovým tagem. Associated data = `id|otisk odesílatele|otisk příjemce|requestReceipt`. Otevřený text je UTF-8 text zprávy.
- `/msg B text` → `private` s `target` = kanonické jméno z `key`. `/msgr` totéž s `requestReceipt = true` (návrh T-007, zatím vypíše, že není k dispozici).
- Kód: `E2eeCrypto` (import a kontrola klíče P-256, derivace, otisky, AES-GCM), `KeyStore` (jméno → klíč a odvozený AES klíč), `PrivateMessenger` (dotazy na klíč, šifrování, příjem, replay, otisky).

Server (`PrivateRelay`):
- `keyRequest`: odpoví `key` (s `refId` dotazu) nebo `error`.
- `private`: ověří, že `target` je připojený uživatel, a přepošle novou zprávu jen s `type`, `id`, `sender` (jméno relace), `target` (kanonické jméno), `nonce`, `ciphertext`, `tag` a `requestReceipt`. Ostatní pole od klienta zahodí. Obsah nikam neukládá ani neloguje. Neexistující příjemce: `error` „Uživatel B není připojen.“ odesílateli. Když `requestReceipt`, zaeviduje čekající potvrzení (`id`, odesílatel, příjemce, platnost 60 s; návrh T-007).
- `receipt` (návrh T-007, zatím odpovídá `error` „Potvrzení o přečtení zatím není k dispozici.“): přepošle jen tehdy, když existuje evidované čekající potvrzení s `refId`, jehož příjemce je odesílatel receiptu a odesílatel je `target`. Potvrzení se tím spotřebuje. Jinak zprávu tiše zahodí. Evidence je jen v paměti, max 100 čekajících na relaci.

Příjemce:
- Dešifruje. Při chybě ověření (pozměněný ciphertext, tag, AD) zobrazí varování a zprávu zahodí.
- Pamatuje si id přijatých zpráv od každého protějšku (posledních 1000) a duplicitu (replay) zahodí bez zobrazení.
- Zobrazí „A (soukromě): text“. Když `requestReceipt`, hned po zobrazení pošle `receipt` s `refId = id` a `target = A` (návrh T-007).
- Odesílatel po `receipt` (návrh T-007) zobrazí „B si přečetl/a zprávu (začátek textu)“, pokud `refId` zná. Neznámé `refId` ignoruje.

## Data

- Klient: vlastní pár klíčů, `KeyStore` (jméno → veřejný klíč, odvozený AES klíč), odeslané zprávy čekající na potvrzení (id → začátek textu, max 100), id přijatých zpráv na protějšek. Vše jen v paměti.
- Server: veřejný klíč u relace, čekající potvrzení (bez obsahu zprávy).

## Stavy

Vztah ke kontaktu: `bez klíče` → (`keyRequest`) `čeká na klíč` → `klíč znám` → (změna klíče) `varování` a znovu `klíč znám`.

## Chyby a výpadky

- Příjemce se odpojí před doručením: `error` od serveru, zpráva ztracena (bez offline doručení).
- Klíč nepřišel do 5 s: chyba, zpráva se neodešle.
- Selhání dešifrování: varování u příjemce, bez potvrzení.
- Server podvrhne klíč: šifrování projde, ale otisky se neshodují a uživatelé to poznají přes `/fingerprint`. Bez porovnání otisků E2EE proti zlému serveru nechrání (předpoklad v REQUIREMENTS).

## Konfigurace

Žádná.