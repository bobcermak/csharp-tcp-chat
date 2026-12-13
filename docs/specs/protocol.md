# Protokol

Formát zpráv mezi klientem a serverem, typy zpráv, povinná pole a rámování. Nepatří sem, co server se zprávou dělá (to je ve specech jednotlivých funkcí).

Stav: platí. Vazby: žádné.
Kód: `Common/Message.cs`, `Common/MessageType.cs`, `Common/MessageValidator.cs`, `Common/LineReader.cs`, `Common/Limits.cs`. Požadavky: FR-001 až FR-011, NFR-001.

## Jak funguje

- Spojení je jeden obousměrný proud (po TLS). Jedna zpráva = jeden řádek JSON v UTF-8 bez BOM, ukončený `\n`. Serializace `System.Text.Json`, názvy vlastností camelCase, `type` jako řetězec.
- `LineReader` čte z proudu do vlastního bufferu (bloky 16 kB) a hledá `\n`, koncové `\r` odstraní. Když řádek přesáhne limit (výchozí 256 kB, počítají se bajty bez `\r\n`), vyhodí `LineTooLongException` a dál nečte, takže paměť relace nepřeroste limit o víc než jeden blok. Neukončený poslední řádek před koncem proudu vrátí jako řádek. Používá se místo `StreamReader.ReadLineAsync`, který limit nemá.
- Každá zpráva má `type` a `id`. Pole, která daný typ nepotřebuje, jsou `null` a neserializují se.
- `MessageValidator.Parse` řádek deserializuje a zkontroluje povinná pole podle typu (tabulka níže) a formát hodnot. Zpráva, která neprojde, je neplatná: kód za validátorem se tak nikdy nesetká s `null` v povinném poli. U neplatné zprávy vrátí text chyby a `id`, když jde přečíst a je to Guid (pro `refId` v odpovědi `error`).
- Formáty: `id`, `refId` a `fileId` jsou Guid ve tvaru `D`. `publicKey`, `ciphertext` a `data` jsou neprázdné base64, `nonce` má po dekódování 12 B, `tag` 16 B, `data` nejvýš 64 kB. `sha256` je 64 hex znaků, `fileName` neprázdný a nejvýš 255 znaků, `fileSize` aspoň 0 a `chunkCount` přesně odpovídá `fileSize`. `sender`, když je vyplněný, musí být platné jméno.
- Server nikdy nevěří poli `sender` od klienta: vždy ho přepíše jménem relace.
- Jméno uživatele: `[A-Za-z0-9_-]{1,32}`. Název místnosti: `#[a-z0-9-]{1,32}`. Porovnání jmen je bez ohledu na velikost písmen, kanonický tvar je ten, se kterým se uživatel zaregistroval.
- Textové `content` od klienta: nejvýš 2000 znaků.

Pole `Message`:

| Pole | Typ | Význam |
|---|---|---|
| `type` | `MessageType` | Druh zprávy. |
| `id` | string (Guid) | Id zprávy, generuje odesílatel (klient i server). Na něj odkazuje `refId`. |
| `sender` | string? | Jméno odesílatele, vyplňuje server. |
| `target` | string? | Příjemce: jméno uživatele nebo `#room`. |
| `content` | string? | Text zprávy, jméno nebo text chyby. |
| `requestReceipt` | bool | U soukromé zprávy: žádost o potvrzení. |
| `refId` | string? | Odkaz na `id` jiné zprávy (potvrzení, chyba). |
| `publicKey` | string? | Base64 veřejný klíč ECDH P-256 (SubjectPublicKeyInfo). |
| `nonce`, `ciphertext`, `tag` | string? | Base64 části AES-GCM. |
| `fileId`, `fileName`, `fileSize`, `sha256`, `chunkIndex`, `chunkCount`, `data` | | Přenos souboru, viz file-transfer. |
| `ok` | bool | Výsledek `fileResult`. |
| `items` | string[]? | Seznam (uživatelé, místnosti). |
| `history` | bool | Zpráva je přehrání z historie. |

Typy zpráv (`MessageType`) a povinná pole navíc k `type` a `id`:

| Typ | Směr | Povinná pole | Použití |
|---|---|---|---|
| `hello` | K → S | `content`, `publicKey` | Přihlášení: jméno a veřejný klíč E2EE. |
| `welcome` | S → K | `content` | Přihlášení přijato, kanonické jméno. |
| `chat` | K → S, S → K | `content` (+ `sender` od S) | Zpráva do aktuálního kontextu, nebo `target = #room`. |
| `private` | oba | `target`, `nonce`, `ciphertext`, `tag` | Šifrovaná soukromá zpráva. |
| `receipt` | oba | `target`, `refId` | Potvrzení o přečtení soukromé zprávy `refId`. |
| `keyRequest` | K → S | `target` | Žádost o veřejný klíč uživatele. |
| `key` | S → K | `content`, `publicKey` | Kanonické jméno a jeho veřejný klíč, `refId` = id `keyRequest`. |
| `list` | K → S / S → K | - / `items` | Žádost / seznam uživatelů. |
| `nick` | K → S | `content` | Žádost o změnu jména, `content` = nové jméno. |
| `nickChanged` | S → K | `content`, `target` | Oznámení: `content` = staré jméno, `target` = nové. |
| `join` | K → S | `target` | Vstup do místnosti `#room`. |
| `leave` | K → S | - | Návrat do veřejného chatu. |
| `rooms` | K → S / S → K | - / `items` | Žádost / seznam místností ve tvaru `#x (3)`. |
| `context` | S → K | `target` nebo nic | Aktuální kontext klienta po `join`/`leave` (nic = veřejný chat). |
| `fileStart` | oba | `target`, `fileId`, `fileName`, `fileSize`, `sha256`, `chunkCount` | Začátek přenosu. |
| `fileChunk` | oba | `fileId`, `chunkIndex`, `data` | Kus souboru. |
| `fileEnd` | oba | `fileId` | Konec přenosu. |
| `fileResult` | oba | `fileId`, `ok`, (`content` = důvod chyby) | Výsledek přenosu. |
| `system` | S → K | `content` | Informace (připojení, odpojení, varování). |
| `error` | S → K | `content`, (`refId`) | Chyba požadavku, `refId` = id chybné zprávy. |

## Data

Nic se neukládá, protokol jen definuje tvar zpráv. Konstanty v `Common/Limits.cs`: chunk 64 kB, výchozí limit řádku 256 kB, výchozí limit souboru 1 MB a jeho horní mez 2 MB, max. délka `content` 2000 znaků.

## Stavy

Spojení: `nepřihlášeno` → po `welcome` `přihlášeno` → `ukončeno`. Před `welcome` server přijímá jen `hello`, cokoli jiného je chyba a odpojení.

## Chyby a výpadky

- Neplatný JSON, neznámý `type` nebo neprošlá validace: příjemce zprávu zahodí; server pošle `error` (s `refId`, když jde id přečíst), klient vypíše varování. Spojení zůstává.
- Řádek přes limit: příjemce spojení ukončí (zbytek proudu nejde spolehlivě rozdělit na řádky).
- Ukončení proudu (EOF, výjimka IO): spojení končí, viz server-sessions.

## Konfigurace

- Maximální délka řádku: výchozí 256 kB, parametr serveru `--max-line`. Hodnota menší než 128 kB (řádek s chunkem 64 kB v base64 má asi 88 kB) nebo větší než 16 MB se odmítne při startu. Klient používá výchozí hodnotu.