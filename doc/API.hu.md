# Csak olvasható REST API (v1) {#read-only-rest-api-v1}

A Mail Archiver egy opcionális, **csak olvasható** REST API-t biztosít a meg archivált e-mailek programozható hozzáféréséhez. Az automatizálási és integrációs felhasználási esetekhez (jelentések készítése, e-discovery exportok, monitorozás) tervezték, így nem szükséges a webes felület használata.

A cél az, hogy egy szkript vagy egy AI ügynök olvashasson a meg archivált e-mailekből anélkül, hogy **kihasználatára kerülné a postaláda hitelesítő adatait, vagy kommunikálnia kellene az e-mail szolgáltatóval.** Egy felhasználónkénti, korlátozott körű API-kulcs lehetőséget biztosít a *levéltár olvasására*, de nem egy hitelesítő adat ahhoz, hogy *a postaláda legyen* — ez csak a tulajdonos postaládájának jogosultságait örökli, nem biztosít írási hozzáférést, és azonnal visszavonható anélkül, hogy az alapvető e-mail fiókot érinteni kellene.

> ⚠️ **Az API alapértelmezés szerint le van engedélyezve.** A konfigurációban kifejezetten engedélyezni kell (lásd: [Enabling the API](#enabling-the-api)). Ha le van engedélyelve, minden `/api/*` útvonal `404 Not Found`-et ad vissza.

Az API **alapvetően csak olvasható**: hozzáférést biztosít fiókokhoz, mappákhoz, üzenetkereséshez, üzenet részleteihez és csatolások letöltéséhez. Soha nem hoz létre, nem módosít és nem töröl adatokat.

## Tartalomjegyzék {#table-of-contents}

- [Az API engedélyezése](#enabling-the-api)
- [Hitelesítés](#authentication)
  - [API kulcs formátum](#api-key-format)
  - [Kulcs élettartama](#key-lifecycle)
  - [Jogosultsági modell](#permission-model)
  - [Biztonsági indoklás](#security-rationale)
- [Konvenciók](#conventions)
  - [Alap URL és verziózás](#base-url-and-versioning)
  - [Oldalazás](#pagination)
  - [Hibák](#errors)
  - [Sebéségi korlátozás](#rate-limiting)
- [Végpontok](#endpoints)
  - [Számlák listázása](#list-accounts)
  - [Mappák listázása](#list-folders)
  - [Üzenetek keresése](#search-messages)
  - [Üzenet lekérése](#get-message)
  - [Melléklet letöltése](#download-attachment)
  - [Üzenet letöltése (.eml)](#download-message-eml)
  - [Eredeti üzenet letöltése](#download-original-message)
  - [Statisztikák](#stats)
  - [Egészségállapot](#health)
  - [Metrikák](#metrics)
  - [Hozzáférési naplók](#access-logs)
- [Adattípusok](#data-types)
- [Hozzáférési naplózás](#access-logging)
- [OpenAPI és Swagger UI](#openapi-and-swagger-ui)
- [API Referencia](API-Reference.md) — generált végpont és adattípus referencia

## Enabling the API {#enabling-the-api}

Az API a `appsettings.json` `Api` szekciója alatt vagy konfigurálható (vagy az azonos környezeti változók esetén, pl. `Api__Enabled=true`):

```json
"Api": {
  "Enabled": false,
  "AllowAttachmentDownloads": true,
  "AllowMessageDownloads": true,
  "EnableSwaggerUi": true,
  "DefaultPageSize": 20,
  "MaxPageSize": 100,
  "RateLimitPerMinute": 120
}
```


### Key lifecycle {#key-lifecycle}

1. **Create** — egy felhasználó létrehoz egy kulcsot egy leíró `Name` és egy opcionális
   lejáratral엎 segítségével. A válasz egyszer mutatja meg a kulcsot szöveges formátumban.
2. **Use** — küldje a kulcsot bearer tokenként. Minden elfogadott kérés frissíti a
   kulcs `LastUsedAt` értékét (a írási műveleteket legfeljebb ~5 percenként egyszer korlátozzuk,
   hogy ne minden hívásnál írás történjen).
3. **Expire** — ha a `ExpiresAt` be van állítva és a múltban van, a kulcs elutasításra kerül.
4. **Revoke** — a kulcs tulajdonos felhasználója vagy egy adminisztrátor visszavonja a kulcsot
   (a `RevokedAt` be van állítva); a kulcs azonnal és véglegesen elutasításra kerül.

A kulcs akkor **aktív**, ha nem vonult vissza, nem expired, **és** a tulajdonos felhasználó
jeszt is aktív. Ha a kulcs bármely okból inaktív, a `401` hibával utasítják.

### Permission model {#permission-model}

Egy API kulcs pontosan ugyanazokat a jogosultságokat örökli a tulajdonos felhasználótól. A
hitelesített alapelv (principal) ugyanazokat a claimeket hordozza, mint egy normál webes bejelentkezés, így minden létező engedélyezés...
| Beállítás | Alapértelmezett | Leírás |
| --- | --- | --- |
| `Enabled` | `false` | Mesterkapcsoló. Ha `false`, minden `/api/*` útvonal `404`-at ad vissza, és az OpenAPI dokumentum / Swagger UI nincs feltérképezve. |
| `AllowAttachmentDownloads` | `true` | Ha `false`, a csatolások letöltési végpontja `403`-et ad vissza. A csatolásokról szóló metaadatokat továbbra is visszatéríti az üzenet részletező végpontja. |
| `AllowMessageDownloads` | `true` | Ha `false`, a teljes üzenet végpontok (`/eml` és `/raw`) `403`-at adnak vissza. Egy teljes üzenet tartalmazza a csatolásait, ezért **mind** ez a kapcsoló, **mind** a `AllowAttachmentDownloads` értékének `true` kell lennie; bármelyik kikapcsolása mindkét végpontot elérرész nélkülivé teszi. |
| `EnableSwaggerUi` | `true` | Ha `true` (és a `Enabled` `true`), a Swagger UI-t a `/apidocs` helyre, az OpenAPI dokumentumot pedig a `/apidocs/spec/v1.json` helyre mountolja. Mindkettő hitelesített **webes (cookie) munkamenetet** igényel — nem részei a `/api/`-nak, és nem elérhetőek API kulccsal. |
| `DefaultPageSize` | `20` | Oldalméret, amelyet akkor használ, ha egy kérés kihagyja a `pageSize` paramétert. |
| `MaxPageSize` | `100` | Felső határérték; a nagyobb `pageSize` értékek ehhez igazodnak. |
| `RateLimitPerMinute` | `120` | Fix ablakos kéresek költségvetése API kulcsonként, percenként (lásd: [Rate limiting](#rate-limiting)). |

## Hitelesítés {#authentication}

Az API a **felhasználónkénti API kulcsokkal** hitelesít, amelyeket bearer tokenként küldenek:

```
Authorization: Bearer ma_<43 url-safe base64 characters>
```

`/api/v1` az API kulcsokat **Csak** fogadja el. A böngésző cookie-it nem veszi figyelembe, így az API nem rendelkezik CSRF felülettel. A hitelesítés sikertelen esete esetén a `401` visszatér egy `WWW-Authenticate: Bearer` headerrel és egy [problem+json](#errors) törzsadatral — az API **soha nem** redirectál a bejelentkezési oldalra.

A kulcsok az önszolgáltató felületen kezelhetők a web UI-ben a **API Keys** menüpont alatt (minden felhasználó a saját kulcsait kezeli; a rendszergazdák megtekinthetik és visszavonhatják bármely felhasználó kulcsait).

### API kulcs formátum {#api-key-format}

A kulcs a `ma_` karakterlánc, amelyet 43 URL-biztos base64 karakter követ, amelyek 32 véletlenszerű byte (256 bit entropia) kódolását tartalmazzák:

```
ma_8Kf3pQ2sV9xT1bN6mW0rZ4yH7jL5dC8gA3eU2iO1kP
└┬┘└──────────────────────┬──────────────────────┘
prefix          43 chars base64url(32 random bytes)
```

Tárolás:

- **`KeyPrefix`** — az első ~11 karakter (pl. `ma_8Kf3pQ2`), szöveges formában tárolva. A kulcs az UI-ben és a logokban való azonosítására szolgál. Nem titkos adat.
- **`KeyHash`** — a teljes kulcs hex kódolt SHA-256 értéke, amely egy **egyedi index** alatt tárolódik. A kulcsot szöveges formában soha nem tároljuk.

A teljes kulcsot a felhasználónak **pontosan egyszer** mutatja meg a létrehozás pillanatában. Uttá ez nem tekinthető vissza; elveszett kulcsot vissza kell vonni és helyére újat kell létrehozni.

### Kulcs élettartama {#key-lifecycle}

1. **Létrehozás** — a felhasználó létrehoz egy kulcsot egy leíró `Name` és opcionális lejárati idővel. A válasz egyszer mutatja meg a kulcsot szöveges formában.
2. **Használat** — küldje a kulcsot bearer tokenként. Minden elfogadott kérés frissíti a kulcs `LastUsedAt` értékét (a írási műveleteket úgy korlátozzuk, hogy legfeljebb ~5 percenként egyszer történjen, hogy elkerüljük az írást minden egyes hívásnál).
3. **Lejárat** — ha a `ExpiresAt` be van állítva és a múltban van, a kulcs elutasításra kerül.
4. **Visszavonás** — a kulcs tulajdonos felhasználó vagy egy rendszergazda visszavonja a kulcsot (a `RevokedAt` be van állítva); a kulcs azonnal és véglegesen elutasításra kerül.

A kulcs akkor **aktív**, ha nem vonulták vissza, nem járt le, **és** a tulajdonos felhasználó még aktív. Bármely felsorolt ok miatt inaktív kulcs `401` hibával kerül elutasításra.

### Jogosultsági modell {#permission-model}

Egy API kulcs pontosan ugyanazokat a jogosultságokat örökli, amelyek a kulcs tulajdonosának megvannak. A hitelesített entitás ugyanazokat a claimeket hordozza, amelyeket egy normál webes bejelentkezés is generál, így az összes meglévő autorizációs logika változatlanul alkalmazható:

- **Rendszergazdák** (`IsAdmin`) minden e-mail fiókot és minden üzenetet látnak.
- **Átlagos felhasználók** csak nekik hozzárendelt e-mail fiókat látják (`UserMailAccount`). A hozzájuk nem tartozó fiókok és üzenetek úgy viselkednek, mint amelyek **nem léteznek**: kérések esetén nem `403`, hanem `404` visszatér, így az API nem tárja ki a olyan fiókok létezését, amelyeket a hívó nem lát.

### Biztonsági indoklás {#security-rationale}

- **2FA megkerülés.** Az API kulcsok tervezés szerinti működésük során megkerülik a kétfaktoros hitelesítést — ez a nem interaktív tokenek jellemzője (ugyanaz igaz a GitHub/GitLab személyes hozzáférési tokenjeire is). Ezt a következő módszerekkel enyhítjük: a kulcsok **alapértelmezés szerint ki vannak kapcsolva**, visszavonhatóak, opcionálisan lejárhatók, a felhasználó jogosultságaihoz kötötöttek, és minden hozzáférés szerepel az [access log](#access-logging) fájlban.
- **Nincsenek cookie-k a `/api` esetén.** A cookie hitelesítés nem elfogadható a `/api` útvonalakon, ami megszünteti a CSRF kockázatokat az API esetében.
- **Transport.** A termelésben mindig HTTPS felett futtassa az API-t, hogy a bearer tokenek ne kerüljenek kiszolgáltatott helyzetbe a hálózaton.

## Konvenciók {#conventions}

### Alap URL és verziózás {#base-url-and-versioning}

Minden endpoint a `/api/v1` alatt található. A verzió a futósorban található, így a jövőbeli törő változások `/api/v2` formájában érkezhetnek meg anélkül, hogy azok befolyasztanák a meglévő klienseket.

A válaszok `application/json`, hacsak nincs másképp jelezve (a csatolt fájlok letöltése a csatolt fájl saját content type-ját adja vissza). Minden időbélyeg UTC, ISO 8601 (`2026-06-11T09:30:00Z`) formátumú.

### Oldalazás (Pagination) {#pagination}

A listás endpointek egy oldalazási borítékot (pagination envelope) adnak vissza:

```json
{
  "items": [ /* ... */ ],
  "page": 1,
  "pageSize": 20,
  "totalItems": 137,
  "totalPages": 7
}
```

- A `page` 1-al kezdődik. A tartományon kívüli oldalak egy üres `items` tömböt adnak vissza (nem hiba).
- A `pageSize` alapértelmezett értéke `Api:DefaultPageSize`, és a `[1, Api:MaxPageSize]` értékhez van korlátozva.

### Hibák {#errors}

A hibák az [RFC 7807](https://datatracker.ietf.org/doc/html/rfc7807) szabványt használják:
`application/problem+json`:

```json
{
  "type": "https://datatracker.ietf.org/doc/html/rfc7231#section-6.5.1",
  "title": "Bad Request",
  "status": 400,
  "detail": "Unknown sortBy value 'foo'.",
  "instance": "/api/v1/emails"
}
```

| Status | Mikor |
| --- | --- |
| `400 Bad Request` | Rosszul megadott paraméterek (pl. nem olvasható dátum, érvénytelen `sortBy`). |
| `401 Unauthorized` | Hiányzó, rosszul megadott, lejárt, visszavonott vagy egyébként érvénytelen kulcs. Tartalmazza a `WWW-Authenticate: Bearer` értékeket is. |
| `403 Forbidden` | Csatolt fájl letöltése kért `AllowAttachmentDownloads=false` állapotban, vagy üzenet letöltése `AllowMessageDownloads=false` állapotban. |
| `404 Not Found` | A resource nem létezik, **vagy** kívül esik a hívó engedélyezett számláin. Minden `/api/*` útvonal esetén is vissza van advan, ha `Api:Enabled=false`. |
| `429 Too Many Requests` | Túllépte a sebességkorlást (Rate limit exceeded). |
| `500 Internal Server Error` | Váratlan szerverhiba (problem+json, soha nem HTML hibaoldal). |

### Sebességkorlátozás (Rate limiting) {#rate-limiting}

A kéréseket egy fix ablakos (fixed-window) politika korlátozza, amely `Api:RateLimitPerMinute` kérés percenként (alapértelmezett `120`), az API kulcs előtagja szerint csoportosítva (ha nincs kulcs, akkor a kliens IP címétől függően). A keret túllépése esetén a válasz `429`.

## Endpontok {#endpoints}

> Minden példa feltételezi, hogy az API engedélyezve van, és a `$KEY` érvényes kulcsot tartalmaz.

### List accounts {#list-accounts}

```
GET /api/v1/accounts
```

Visszaadja a hívó számára látható e-mail fiókokat. A hitelesítő adatok mezői
(IMAP/OAuth username, password, client secret, …) **soha** nem kerülnek bele.

```bash
curl -H "Authorization: Bearer $KEY" https://host/api/v1/accounts
```

```json
[
  {
    "id": 1,
    "name": "Support Mailbox",
    "emailAddress": "support@example.com",
    "provider": "IMAP",
    "isEnabled": true,
    "lastSync": "2026-06-11T08:15:00Z"
  }
]
```

### List folders {#list-folders}

```
GET /api/v1/accounts/{id}/folders
```

Egy fiók mapparendszerét adja vissza egymásba ágyazott struktúraként. `404`-t ad vissza, ha a fiók nem létezik, vagy nem látható a hívó számára.

```json
[
  {
    "name": "INBOX",
    "fullPath": "INBOX",
    "totalCount": 4213,
    "level": 0,
    "children": [
      { "name": "Work", "fullPath": "INBOX/Work", "totalCount": 512, "level": 1, "children": [] }
    ]
  }
]
```

### Üzenetek keresése {#search-messages}

```
GET /api/v1/emails
```

Archivált üzenetek keresése ugyanazzal a lehetőséggel, mint a webes felület.

| Kérési paraméter | Típus | Leírás |
| --- | --- | --- |
| `q` | string | Teljes szöveges keresés a tárgy, a levél tartalma, a küldő, a címzett, a másolat (cc) és a titkos másolat (bcc) mezőkben. Támogatja a mező szintaktikát, pl. `subject:invoice`, `from:alice@example.com`. |
| `from` | date | Legkorábbi küldési dátum (beleértve), `YYYY-MM-DD`. |
| `to` | date | Legutóbbi küldési dátum (beleértve), `YYYY-MM-DD`. |
| `accountId` | int | Korlátozás egyetlen fiókra (annak kell legyen látható a hívó számára). |
| `folder` | string | Korlátozás egyetlen mappára a teljes elérési út alapján. |
| `direction` | string | `incoming` vagy `outgoing`. |
| `page` | int | 1-al kezdődő oldalszám (alapértelmezett `1`). |
| `pageSize` | int | Eredmények oldalonként (alapértelmezett `Api:DefaultPageSize`, maximum `Api:MaxPageSize`). |
| `sortBy` | string | Az alábbiak közül: `sentDate` (alapértelmezett), `receivedDate`, `subject`, `from`, `to`. |
| `sortOrder` | string | `asc` vagy `desc` (alapértelmezett `desc`). |

[`EmailSummaryDto`](#emailsummarydto) [oldaltérkép alapú csomagot](#pagination) ad vissza.
Egy `Search` típusú [hozzáférési naplózási](#access-logging) bejegyzést rögzít.

```bash
curl -H "Authorization: Bearer $KEY" \
  "https://host/api/v1/emails?q=subject:invoice&from=2026-01-01&pageSize=50"
```

```json
{
  "items": [
    {
      "id": 9876,
      "accountId": 1,
      "subject": "Invoice #4711",
      "from": "billing@vendor.com",
      "to": "support@example.com",
      "sentDate": "2026-03-02T11:04:00Z",
      "isOutgoing": false,
      "hasAttachments": true,
      "folderName": "INBOX"
    }
  ],
  "page": 1,
  "pageSize": 50,
  "totalItems": 3,
  "totalPages": 1
}
```

### Üzenet lekérése {#get-message}

```
GET /api/v1/emails/{id}
```

Visszaadja a teljes üzenetet a törzsekkel (bodies) együtt. A törzs ugyanazt a visszaható lépések láncát használja, mint a web UI: `OriginalBodyHtml` (nyers bytes) → `BodyUntruncatedHtml` →
`HtmlBody`, és az errezaaléllitó folyamatot a szöveges törzs esetében is. `404`-et ad vissza, ha az üzenet
nem létezik, vagy olyan fiókhoz tartozik, amelyhez a hívó nincs jogosult. Egy `Open` típusú hozzáférési logot generál.

Egy [`EmailDetailDto`](#emaildetaildto)-t ad vissza.

### Melléklet letöltése {#download-attachment}

```
GET /api/v1/emails/{id}/attachments/{attachmentId}
```

A melléklet bytes adatainak streamelését végzi a tárolt content type és fájlnév paraméterekkel. `404`-t ad vissza, ha az üzenet vagy a melléklet nem található, vagy nem látható a hívó számára. `403` (problem+json) értéket ad vissza, ha `Api:AllowAttachmentDownloads=false`.
A `Download` típusú hozzáférést naplózza egy hozzáférési naplóbejegyzésben.

```bash
curl -H "Authorization: Bearer $KEY" -OJ \
  https://host/api/v1/emails/9876/attachments/12
```

### Üzenet letöltése (.eml) {#download-message-eml}

```
GET /api/v1/emails/{id}/eml
```

Az üzenetet `message/rfc822` formátumban adja vissza, az archivált mezőkből újraépítve:
címzettek, a tárolt nyers fejlécek (`Received`, `Authentication-Results`,
`X-Spam-*`, …), törzsszövegek és csatolmányok. Minden archivált e-mailnél működik. Ez
ugyanaz az újraépítés, amelyet a webes felület fiókexportálása végez, így az **nem**
egyenértékű byte szinten a megadott üzenettel: a DKIM aláírások nem fogják hitelesíteni hozzá.
Ehhez használja a [`/raw`](#download-original-message)-t.

`404`-t ad vissza, ha az üzenet nem létezik vagy nem látható a hívó számára, és
`403` (problem+json) értéket, ha `Api:AllowMessageDownloads=false`. A `Download` típusú hozzáférési naplóbejegyzést
rögzíti.

```bash
curl -H "Authorization: Bearer $KEY" -OJ \
  https://host/api/v1/emails/9876/eml
```

### Eredeti üzenet letöltése {#download-original-message}

```
GET /api/v1/emails/{id}/raw
```

Az eredeti üzenetet úgy adja vissza, ahogy azt megkapolta (`message/rfc822`), spamszűréshez,
DKIM-ellenőrzéshez vagy forenszikus vizsgálatokhoz. Az eredetit csak akkor tárolja, ha
az e-mail archiválásakor a `RawMessages:Enabled` be volt állítva; lásd:
[Original Message Storage Settings](Setup.md#-original-message-storage-settings).
Azt, hogy egy e-mail rendelkezik-e eredetivel, a `hasRawMessage` mutatja a
[`EmailDetailDto`](#emaildetaildto)-ben.

| Válasz fejléc | Jelentés |
| --- | --- |
| `X-Raw-Message-Sha256` | A visszaadott byteok SHA-256 értéke, amelyet az üzenet tárolásakor rögzítettek |
| `X-Raw-Message-Source` | `imap`, `graph`, `eml-file` (pontos másolatok) vagy `serialized` (a parser által újrakészített, a sorvégek CRLF formátumba normalizált) |
| `X-Raw-Message-Storage` | `postgres` vagy `filesystem` — jelzi, honnan voltak beolvasva a byteok (lásd: [Storage backend](RawMessages.md#storage-backend)) |

A byte-ok az adatbázisban vagy egy fájlban is lehetnek, attól függően, hogy az üzenet archiválásakor mi volt a `RawMessages:Storage`; az endpoint üzenetenként megoldja ezt, így mindkét típus ugyanúgy érhető el. `RawMessages:FileSystem:VerifyChecksumOnRead` (alapértelmezett `true`) esetén a fájlt
újra-hasheli az elküldés előtt, és az üzenet, amelynek tartalma már nem egyezik a
rögzített ellenőrzősummával, **nem** kerül kiszolgálásra.

`404`-at ad vissza, ha az üzenet nem létezik vagy nem látható a hívó számára,
`404`-et a `No original message is stored for this email.` hibaírással, ha létezik, de nincs eredeti üzenet mellé, és `500`-et a
`Stored original message failed its checksum.` címmel, ha a tárolt tartalom már nem egyezik az archiváláskor
rögzített ellenőrzősummával. `403`-at (problem+json) ad vissza, ha
`Api:AllowMessageDownloads=false`. A `Download` típusú hozzáférést naplózza.

```bash
curl -H "Authorization: Bearer $KEY" -o 9876.eml \
  https://host/api/v1/emails/9876/raw
sha256sum 9876.eml          # matches X-Raw-Message-Sha256
spamassassin -t < 9876.eml  # or: rspamc < 9876.eml
```

### Stats {#stats}

```
GET /api/v1/stats
```

Visszaadja az hívó számára látható összesített archívum statisztikákat: összes archivált e-mailt, látható postaicskákat, az e-mailekhez tartozó csatolmányokat, valamint a PostgreSQL adatbázis teljes méretét megabájtban. Nem adminisztrátor felhasználók esetén a számok csak az ők által hozzájuk rendelt postaicskáktól függően jelennek meg (ugyanazzal a korlátozással, mint a webes dashboard esetén); adminisztrátorok az összesített globális értékeket látják.

Nem adminisztrátor API kulcsok esetén `databaseSizeInMB` egy üres karakterlánc: az adatbázis mérete az egész példányt írja le, nem pedig a kulcs körét. Az e-mailek, a fiókok és a csatolmányok mindig a kulcs által elérhető fiókokhoz igazodnak.

```bash
curl -H "Authorization: Bearer $KEY" https://host/api/v1/stats
```

```json
{
  "emails": 160132,
  "accounts": 4,
  "attachments": 43540,
  "databaseSizeInMB": "5432"
}
```

### StatsDto {#statsdto}

| Mező | Típus | Megjegyzések |
| --- | --- | --- |
| `emails` | int | Az hívó számára látható archivált üzenetek |
| `accounts` | int | Az hívó számára látható e-mail fiókok |
| `attachments` | int | A látható üzenetekhez tartozó csatolmányok |
| `databaseSizeInMB` | string | A teljes PostgreSQL adatbázis mérete MB-ban; ü empty a nem admin kulcsok esetén |

### Egészség {#health}

```
GET /api/v1/health/live
GET /api/v1/health/ready
GET /api/v1/health
```

Mindhárom kulcs admin API kulcsot igényel. `health/live` 200-as választ ad bármilyen függőség érintése nélkül. `health/ready` ellenőrzi a PostgreSQL-t és az archívéma szerkezetet, és 503-at ad vissza, ha bármelyik elérhetetlen. `health` futtatja továbbá a szinkronizálási frissességellenőrzést is, és `Degraded` (HTTP 200) választ ad, ha egy engedélyezett fiók nem szinkronizált `Health:SyncStaleMinutes` alatt.

```json
{"status":"Healthy","checks":{"database":"Healthy","sync":"Healthy"}}
```

A teljes leírás, beleértve a 401/403/404 viselkedést és a Docker egészségellenőrzést (health check), a **[Health and Metrics](Monitoring.md)** dokumentációban található.

### Metrics {#metrics}

```
GET /api/v1/metrics
```

Prometheus szöveges bemutatási formátumot ritorít. Admin API kulcs és `Metrics:Enabled=true` szükséges; különben az végpont 404-et ritorít. A metrika nevek, címkék és riasztási példák a **[Health and Metrics](Monitoring.md)** szakaszban találhatóak.

### Access logs {#access-logs}

```
GET /api/v1/logs
```

Ugyanazokat a hozzáférési napló bejegyzéseket adja vissza, amelyeket a Logs oldal mutat, a legfrissebb előrétt. **admin API key** szükséges; egy érvényes, nem admin kulcs `403`-et kap. A napló olvasása magától nem ír hozzáférési napló bejegyzést.

| Query parameter | Típus | Leírás |
| --- | --- | --- |
| `from` | date | Korábbi napló dátum (beleértve), `YYYY-MM-DD` (UTC). |
| `to` | date | Későbbi napló dátum (beleértve), `YYYY-MM-DD` (UTC, a teljes napot tartalmazza). |
| `username` | string | Csak ezen a pontos felhasználónévre vonatkozó bejegyzések. |
| `type` | string | Csak erre a hozzáférési napló típusra vonatkozó bejegyzések, pl. `Deletion`, `Search`, `Login`. Ismeretlen érték esetén `400` kerül visszaadva. |
| `page` | int | 1-al kezdődő oldalszám (alapértelmezett `1`). |
| `pageSize` | int | Eredmények oldalonként (alapértelmezett `Api:DefaultPageSize`, maximum `Api:MaxPageSize`). |

[paged envelope](#pagination) formátumban ad vissza [`AccessLogDto`](#accesslogdto)-t.

```bash
curl -H "Authorization: Bearer $KEY" \
  "https://host/api/v1/logs?type=Deletion&from=2026-12-01&to=2026-12-18&pageSize=50"
```

```json
{
  "items": [
    {
      "id": 4711,
      "timestamp": "2026-12-18T09:15:00",
      "username": "alice",
      "type": "Deletion",
      "emailId": 9876,
      "emailSubject": "Invoice #4711",
      "emailFrom": "billing@vendor.com",
      "searchParameters": null,
      "mailAccountId": 1,
      "mailAccountName": "Archive",
      "deletionReason": "DSGVO-Löschantrag"
    }
  ],
  "page": 1,
  "pageSize": 50,
  "totalItems": 1,
  "totalPages": 1
}
```

## Adat típusok {#data-types}

### MailAccountDto {#mailaccountdto}

| Mező | Típus | Megjegyzés |
| --- | --- | --- |
| `id` | int | |
| `name` | string | |
| `emailAddress` | string | |
| `provider` | string | `IMAP`, `M365`, … |
| `isEnabled` | bool | |
| `lastSync` | datetime | UTC |

A hitelesítő adatokat tartalmazó mezők soha nem kerülnek szerializálásra.

### FolderNodeDto {#foldernodedto}

| Mező | Típus | Megjegyzés |
| --- | --- | --- |
| `name` | string | Levél neve |
| `fullPath` | string | Teljes elérési út |
| `totalCount` | int | Megküldött üzenetek a mappában |
| `level` | int | Bárányosodási mélység (0 = gyökér) |
| `children` | FolderNodeDto[] | Almapdarabok |

### EmailSummaryDto {#emailsummarydto}

| Mező | Típus |
| --- | --- |
| `id` | int |
| `accountId` | int |
| `subject` | string |
| `from` | string |
| `to` | string |
| `sentDate` | datetime |
| `isOutgoing` | bool |
| `hasAttachments` | bool |
| `folderName` | string |

### EmailDetailDto {#emaildetaildto}

Minden olyan, mint a [`EmailSummaryDto`](#emailsummarydto), plusz:

| Mező | Típus | Megjegyzés |
| --- | --- | --- |
| `cc` | string | |
| `bcc` | string | |
| `receivedDate` | datetime | |
| `messageId` | string | |
| `textBody` | string | A body fallback láncon keresztül oldódik fel |
| `htmlBody` | string | A body fallback láncon keresztül oldódik fel |
| `attachments` | AttachmentDto[] | Csak metaadat |
| `hasRawMessage` | bool | `true`, amikor az eredeti üzenet tárolásra kerül, és a [`/raw`](#download-original-message) visszaadja azt |

### AttachmentDto {#attachmentdto}

| Mező | Típus | Megjegyzés |
| --- | --- | --- |
| `id` | int | |
| `fileName` | string | |
| `contentType` | string | |
| `size` | long | Bájtok |

A csatolt fájl bájtokot a [download endpoint](#download-attachment) segítségével kell lekérni,
nem ebből a DTO-ból.

### AccessLogDto {#accesslogdto}

| Mező | Típus | Megjegyzés |
| --- | --- | --- |
| `id` | int | |
| `timestamp` | datetime | UTC |
| `username` | string | A felhasználó, akivel a művelet összefügg |
| `type` | string | Hozzáférési napló típusa, pl. `Login`, `Search`, `Deletion` |
| `emailId` | int? | Referált e-mail, ha a művelet egy konkrét üzenettel kapcsolatos |
| `emailSubject` | string? | Allemény/Tárgy a művelet pillanatában |
| `emailFrom` | string? | Küldő a művelet pillanatában |
| `searchParameters` | string? | Keresési összefoglaló vagy szűrő leírása |
| `mailAccountId` | int? | Referált levélbocsás |
| `mailAccountName` | string? | Feloldott levélbocsás neve; `null`, ha a fiókot törölték |
| `deletionReason` | string? | A felhasználó által megadott indok manuális törléshez; `null`, ha nincs szükség indok megadására vagy nem adtak meg |

## Naplózás {#access-logging}

Minden API-n keresztül történő adat-hozzáférés ugyanabban az hozzáférési naplóban kerül rögzítésre, amelyet a web UI is használ (a **Logs** menüpont alatt látható), a kulcs tulajdonos felhasználójához társítva:

| Endpoint | Naplózott típus |
| --- | --- |
| Search messages | `Search` |
| Get message | `Open` |
| Download attachment | `Download` |
| Download message (.eml) | `Download` |
| Download original message | `Download` |

Magát a naplót a [`GET /api/v1/logs`](#access-logs) keresztül történő olvasása nem kerül rögzítésre, így a naplózási ny迹 (audit trail) olvasása nem módosítja azt.

## OpenAPI és Swagger UI {#openapi-and-swagger-ui}

Amikor az API engedélyezve van és `Api:EnableSwaggerUi=true`:

- Az OpenAPI v1 dokumentum a **`/apidocs/spec/v1.json`** oldalon érhető el.
- A Swagger UI a **`/apidocs`** oldalon érhető el.

Mindkét elérési út kívül esik a `/api/` területen, ezért a normál web (cookie) hitelesítéssel védettek — azok megtekretéséhez bejelentkezett böngésző-űrés (session) szükséges, és nem érhetők el API kulccsal.

### Endpoint-referencia ezen az oldalon {#endpoint-reference-on-this-site}

A végpontok és az adattípusok itt is közzétesésre kerülnek, mint egy generált oldal:
**[API Reference](API-Reference.md)**. Ezt ugyanazból az OpenAPI dokumentumból — amelynek másolatát a `doc/assets/openapi-v1.json` tárolja — generálja a `tools/gen_api_reference.py`. A CI hibát ad vissza, ha a oldal és a specifikáció eltérnek egymástól, így a referencia mindig azt az API-t írja le, amely ténylegesen kerül ki a termékkel.

!!! note "Regenerálás"
    A oldal generált kimenet. Ha megváltoztatja az API-t (vagy a generátort), futtassa le a `python3 tools/gen_api_reference.py` parancsot, és commitelje az eredményt.

    A vendelt specifikáció maga újраfrisítése a `tools/README.md` részben leírt építésidejű (build-time) dokumentumgenerálás újra futtatását jelenti.
