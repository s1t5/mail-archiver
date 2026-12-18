# Read-Only REST API (v1) {#read-only-rest-api-v1}

Mail Archiver prispodaja neobvezen, **samo za branje** (read-only) REST API za programsko dostop do arhivirane pošte. Zasnovan je za primere uporabe pri avtomatizaciji in integraciji (poročanje, izvozi za e-discovery, spremljanje) brez uporabe spletnega uporabniškega interfejsa.

Namen je omogočiti skripti ali AI agentu branje arhivirane pošte **brez izpostavljanja poveril za dostop do poštovnega predala ali komunikacije s ponudnikom poštnih storitev.** Omejen API ključ za posameznika je funkcija za *branje arhive*, ne pa poverilo za *identiteto poštovnega predala* — ta dediščuje le dovoljenja za poštovni predal svojega lastnika, ne omogoča zapisovanja in ga je mogoče takoj umakniti, ne da bi pri tem posegli v osnovni poštanski račun.

> ⚠️ **API je privzeto onemogočen.** Izričajno ga je treba omogočiti v konfiguraciji (poglejte [Enabling the API](#enabling-the-api)). Ko je onemogočen, vsaka `/api/*` pot vrne `404 Not Found`.

API je **zasnovan izključno za branje**: omogoča dostop do računov, map, iskanja sporočil, podrobnosti sporočil in prenos prilog. Nikoli ne ustvarja, ne spreminja in ne izbriše podatkov.

## Kazalo vsebine {#table-of-contents}

- [Omogočanje API](#enabling-the-api)
- [Avtentizacija](#authentication)
  - [Format API ključa](#api-key-format)
  - [Življenjski cikel ključa](#key-lifecycle)
  - [Model dovoljenj](#permission-model)
  - [Razlog za varnost](#security-rationale)
- [Konvencije](#conventions)
  - [Osnovna URL in verzioniranje](#base-url-and-versioning)
  - [Straniciranje](#pagination)
  - [Napake](#errors)
  - [Omejitev števila zahtev](#rate-limiting)
- [Končališča](#endpoints)
  - [Seznam računov](#list-accounts)
  - [Seznam map](#list-folders)
  - [Iskanje sporočil](#search-messages)
  - [Pridobitev sporočila](#get-message)
  - [Prenos priloge](#download-attachment)
  - [Prenos sporočila (.eml)](#download-message-eml)
  - [Prenos izvirnega sporočila](#download-original-message)
  - [Statistika](#stats)
  - [Zdravje sistema](#health)
  - [Metrike](#metrics)
  - [Dnevnik dostopa](#access-logs)
- [Vrste podatkov](#data-types)
- [Zapisovanje dostopa](#access-logging)
- [OpenAPI in Swagger UI](#openapi-and-swagger-ui)
- [Referenčni priročnik API](API-Reference.md) — generiran priročnik končališč in vrst podatkov

## Omogočanje API {#enabling-the-api}

API je konfiguriran pod razdelkom `Api` v `appsettings.json` (ali z ustreznimi okoljskimi spremenljivimi, npr. `Api__Enabled=true`):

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


### Življenjski cikel ključa {#key-lifecycle}

1. **Ustvarjanje** — uporabnik ustvari ključ z opisnim `Name` in izbirnim
   časom poteka. Odziv pri tem enkrat prikaže ključ v besedilni obliki.
2. **Uporaba** — ključ pošljite kot bearer token. Vsaka sprejeta zahteva osveži `LastUsedAt`
   ključa (pisanjem je omejeno na največ enkrat vs ~5 minut, da se izognemo
   pisanju ob vsaki izklicu).
3. **Potek** — če je `ExpiresAt` nastavljen in je v preteklosti, je ključ zavrnjen.
4. **Odverjanje** — lastnik ključa ali administrator ključ odverja
   (nastavi `RevokedAt`); ključ je takoj in trajno zavrnjen.

Ključ je **aktiven**, ko ni odverjen, ni po tem programu in ko je njegov lastnik
še vedno aktiven. Ključ, ki je neaktiven iz katerega koli od teh razlogov, je zavrnjen z `401`.

### Model dovolil {#permission-model}

API ključ dedišči točna dovoljenja uporabnika, ki ga je lastnik.
Avtentificirana oseba ima iste zahteve (claims) kot običen spletni prijava, zato so vsi obstoječi avtoriz
| Nastavitev | Z умолчанию | Opis |
| --- | --- | --- |
| `Enabled` | `false` | Glavno stikalo. Ko je `false`, vse `/api/*` poti vrnejo `404` in dokument OpenAPI ter Swagger UI nista preslikana. |
| `AllowAttachmentDownloads` | `true` | Ko je `false`, končališče za prenos prilog vrne `403`. Metadata o prilogah jih še vedno vrača končališče za podrobnosti sporočila. |
| `AllowMessageDownloads` | `true` | Ko je `false`, končališča za celotna sporočila (`/eml` in `/raw`) vrnejo `403`. Celotno sporočilo vsebuje svoje priloge, zato morata biti **obe** to stikalo in `AllowAttachmentDownloads` nastavljeni na `true`; izklop bilo katerega od obeh onemogoči oba končališča. |
| `EnableSwaggerUi` | `true` | Ko je `true` (in je `Enabled` `true`), montira Swagger UI na `/apidocs` in dokument OpenAPI na `/apidocs/spec/v1.json`. Oba zahtevata avtentificirano **spletno (piškotkovo) sesijo** — nista del `/api/` in nista dostopna z API ključem. |
| `DefaultPageSize` | `20` | Velikost strani, ko zahteva ne vsebuje `pageSize`. |
| `MaxPageSize` | `100` | Zgornja meja; večje vrednosti `pageSize` se omejijo na to. |
| `RateLimitPerMinute` | `120` | Budžet zahtev v fiknem oknu na API ključ na minuto (poglejte [Rate limiting](#rate-limiting)). |

## Avtentikacija {#authentication}

API se avtentikira s **poslovicami API za posameznega uporabnika**, ki jih pošlje kot bearer token:

```
Authorization: Bearer ma_<43 url-safe base64 characters>
```

`/api/v1` sprejema **izključno** API ključe. Spletni piškotki niso upoštevani, zato API nima CSRF površine. Napake avtentikacije vrnejo `401` s
glavnikom `WWW-Authenticate: Bearer` in telesom [problem+json](#errors) — API se
**nikoli** ne preusmeri na stran za prijavo.

Ključe se upravlja samostojno v spletnem vmesniku pod **API Keys** (vsak uporabnik upravlja svoje ključe; administratorji lahko vidijo in prekličejo ključe katerega koli uporabnika).

### Oblika API ključa {#api-key-format}

Ključ je nize `ma_`, ki ga sledi 43 URL-varnih base64 znakov, ki kodirajo 32
naključnih bitov (256 bitov entropije):

```
ma_8Kf3pQ2sV9xT1bN6mW0rZ4yH7jL5dC8gA3eU2iO1kP
└┬┘└──────────────────────┬──────────────────────┘
prefix          43 chars base64url(32 random bytes)
```

Shranjevanje:

- **`KeyPrefix`** — prvih ~11 znakov (npr. `ma_8Kf3pQ2`), shranjenih v
  prostinski obliki. Uporabno za identifikacijo ključa v uporabniškem vmesniku in v dnevnikih. Ni skrivnost.
- **`KeyHash`** — SHA-256 celotnega ključa v hex-kodiranju, shranjen pod
  **unikatnim indeksom**. Ključ v prostinski obliki nikoli ni shranjen.

Celoten ključ je uporabniku prikazan **točno enkrat**, ob ustvarjanju. Pozneje ga ni mogoče
vzeti nazaj; izgubljen ključ je treba preklicati in zamenjati.

### Življenjska doba ključa {#key-lifecycle}

1. **Ustvari** — uporabnik ustvari ključ z opisnim `Name` in po želji
   nastavljenim časom poteka. Odziv prikaže ključ v prostinski obliki enkrat.
2. **Uporabi** — pošlji ključ kot bearer token. Vsak sprejet zahtev osveži
   `LastUsedAt` ključa (pisalni primeri so omejeni na največ enkrat vsakih ~5 minut, da se
   prepreči zapis pri vsakem klicu).
3. **Potek** — če je `ExpiresAt` nastavljen in je v preteklosti, je ključ zavrnjen.
4. **Preklič** — lastnik ključa ali administrator ključ prekliče
   (nastavi `RevokedAt`); ključ je takoj in trajno zavrnjen.

Ključ je **aktiven**, ko ni preklican, ni iztekel **in** je njegov lastnik
še vedno aktiven. Ključ, ki je neaktiven iz katerega koli od teh razlogov, je zavrnjen s `401`.

### Model dovoliljenja {#permission-model}

API ključ dedišči točna dovoljenja uporabnika, ki ga lastuje.
Avtentikacija izvaja isto določanja (claims), kot jih izda običajna spletna prijava, zato
se vsa obstoječa logika avtorizacije uporablja neposredno:

- **Administratorji** (`IsAdmin`) vidijo vse poštovne račune in vse sporočilo.
- **Navadni uporabniki** vidijo le tiste poštovne račune, ki so jim dodeljeni
  (`UserMailAccount`). Računi in sporočila zunaj tega nabora se obravnavajo kot
  **neobstojči**: zahtevki zanje vrnejo `404`, ne `403`, zato API ne
  razkriva obstoja računov, ki jih pozivalec ne more videti.

### Varnostna utemeljitev {#security-rationale}

- **Obilaženje 2FA.** API ključi po zasnovi obilažijo dvojno avtentikacijo — to je
  naravno za neinteraktivne tokene (isto velja za osebne dostopne tokene na
  GitHub/GitLab). To je ublaženo z: ključi so **privzeto izključeni**,
  so preklicljivi, lahko opcionalno izteknejo, omejeni na uporabnikova dovoljenja in je
  vsak dostop zabeležen v [access log](#access-logging).
- **Brez piškotkov na `/api`.** Avtentikacija s piškotki ni sprejeta na `/api`
  potih (routes), kar odpravlja concerns glede CSRF za API.
- **Prenos.** V produkciji vedno poskrbite, da API deluje preko HTTPS, da bearer tokeni
  niso izpostavljeni na omrežju.

## Konvencije {#conventions}

### Osnovna URL-adresna linija in različica {#base-url-and-versioning}

Vse končališče (endpoints) so pod `/api/v1`. Različica je v poti (path), tako da lahko bodo prihodnje spremembe, ki vplivajo na združljivost, dostavljane kot `/api/v2`, ne da bi pri tem motili obstoječe stranke.

Odgovori so `application/json`, razen če je drugače navedeno (prenos prilog vrača lastno vrsto vsebine (content type) priloge). Vsi časovni žetoni (timestamps) so v standardu UTC, ISO 8601 (`2026-06-11T09:30:00Z`).

### Paginacija {#pagination}

Končališča za sezname vračajo ovojnico paginacije:

```json
{
  "items": [ /* ... */ ],
  "page": 1,
  "pageSize": 20,
  "totalItems": 137,
  "totalPages": 7
}
```

- `page` je 1-zacijski. Stran izven razponi vračajo prazen niz `items` (ne napako).
- `pageSize` je privzeto `Api:DefaultPageSize` in je omejeno na `[1, Api:MaxPageSize]`.

### Napake {#errors}

Napake uporabljajo [RFC 7807](https://datatracker.ietf.org/doc/html/rfc7807)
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

| Status | Kdaj |
| --- | --- |
| `400 Bad Request` | N Wrongly formatirani parametri (npr. neanalizirabilen datum, neveljaven `sortBy`). |
| `401 Unauthorized` | Manjkajoč, napačno formatiran, zastareli, preklican ali na drug način neveljav ključ. Vključuje `WWW-Authenticate: Bearer`. |
| `403 Forbidden` | Zahtevano prenašanje prilog med `AllowAttachmentDownloads=false` ali prenašanje sporočil med `AllowMessageDownloads=false`. |
| `404 Not Found` | Vir ne obstaja **ali** je izven dovoljenih računov povzpovedatelja. Prav tako se vrne za vsako pot `/api/*`, ko `Api:Enabled=false`. |
| `429 Too Many Requests` | Prehitelo število zahtev (Rate limit exceeded). |
| `500 Internal Server Error` | Nepričakovana napaka strežnika (problem+json, nikoli HTML strani z napako). |

### Omejitev števila zahtev (Rate limiting) {#rate-limiting}

Zahtev je omejenih s politiko fiksnega okna `Api:RateLimitPerMinute` zahtev na minuto (privzeto `120`), razdeljenih glede na predpono API ključa (če ključa ni prisoten, se uporabi IP naslov stranke). Prekorašanje proračuna vrne `429`.

## Vršilnišča {#endpoints}

> Vsi primeri predpostavljajo, da je API omogočen in da `$KEY` vsebuje veljavni ključ.

### Seznam računov {#list-accounts}

```
GET /api/v1/accounts
```

Vrne e-poštne račune, ki so vidni klicatelju. Polja s pooblaščenimi podatki
(IMAP/OAuth username, password, client secret, …) **nikoli** niso vključena.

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

### Seznam map {#list-folders}

```
GET /api/v1/accounts/{id}/folders
```

Vrne drevo map za eno hesab kot urejeno strukturo. Če računa ne obstaja ali ni viden povzpraznik, vrne `404`.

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

### Išči sporočila {#search-messages}

```
GET /api/v1/emails
```

Išči arhivirana sporočila z enimi zmožnostmi kot je spletno uporabniško vmesnik.

| Parameter po pristupu | Tip | Opis |
| --- | --- | --- |
| `q` | string | Poiskava celotnega besedila nad polji subject, body, from, to, cc, bcc. Podpira sintakso polj, npr. `subject:invoice`, `from:alice@example.com`. |
| `from` | date | Najprejša poslana datum (vključno), `YYYY-MM-DD`. |
| `to` | date | Najpoznejši poslan datum (vključno), `YYYY-MM-DD`. |
| `accountId` | int | Omejitev na en račun (mora biti vidno povzivalcu). |
| `folder` | string | Omejitev na eno mapo po polni poti. |
| `direction` | string | `incoming` ali `outgoing`. |
| `page` | int | Številka strani na podlagi 1-osnovnega indeksa (privzeto `1`). |
| `pageSize` | int | Rezultati na stran (privzeto `Api:DefaultPageSize`, omejeno na `Api:MaxPageSize`). |
| `sortBy` | string | Ena od `sentDate` (privzeto), `receivedDate`, `subject`, `from`, `to`. |
| `sortOrder` | string | `asc` ali `desc` (privzeto `desc`). |

Vrne [stranico s podatki](#pagination) za [`EmailSummaryDto`](#emailsummarydto).
Zapiše v [log dostopa](#access-logging) vnos tipa `Search`.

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

### Get message {#get-message}

```
GET /api/v1/emails/{id}
```

Vrne celotno sporočilo, vključno s telesom. Za telo se uporablja ista veriga nadomeščanja kot v spletnem vmesniku: `OriginalBodyHtml` (raw bytes) → `BodyUntruncatedHtml` →
`HtmlBody`, in ustrezno za besedilno telo. Vrne `404`, če sporočilo ne obstaja ali pripada računu zunaj dovoljenj povabilca. V log zapis o dostopu zabeleži kot tip `Open`.

Vrne [`EmailDetailDto`](#emaildetaildto).

### Prenos priloge {#download-attachment}

```
GET /api/v1/emails/{id}/attachments/{attachmentId}
```

Preče izračunuje (streams) bajte priloge s njenim shranjenim tipom vsebine in imenom datoteke. Vrne
`404`, če sporočilo ali priloga ne obstaja ali pa ni vidna povabilcu. Vrne `403` (problem+json), ko `Api:AllowAttachmentDownloads=false`.
Zapiše v dostopni log vstop z vrsto `Download`.

```bash
curl -H "Authorization: Bearer $KEY" -OJ \
  https://host/api/v1/emails/9876/attachments/12
```

### Prenos sporočila (.eml) {#download-message-eml}

```
GET /api/v1/emails/{id}/eml
```

Vrne sporočilo kot `message/rfc822`, ponovno sestavljeno iz arhiviranih polj:
naslovi, shranjeni izvorni zaglavki (`Received`, `Authentication-Results`,
`X-Spam-*`, …), telesa in priloge. Deluje za vsako arhivirano e-pošto. Gre za
isto rekonstrukcijo, ki jo ustvari izvoz računa v spletnem uporabniškem vmesniku, zato **ni**
bajt po bajt enaka tistemu, ki je bilo prejeto: DKIM podpisi se proti njej ne bodo ovirali.
Za to uporabite [`/raw`](#download-original-message).

Vrne `404`, če sporočilo ne obstaja ali pa ni vidno povzpovedalcu, in
`403` (problem+json), ko `Api:AllowMessageDownloads=false`. Zabeleži v dostopni dnevnik
vrsto `Download`.

```bash
curl -H "Authorization: Bearer $KEY" -OJ \
  https://host/api/v1/emails/9876/eml
```

### Prenos originalne sporočil {#download-original-message}

```
GET /api/v1/emails/{id}/raw
```

Vrne originalno sporočilo, kot je bilo prejeto (`message/rfc822`), za analizo nezaželene vsebine,
preverjanje DKIM ali forenzične preverke. Original je shranjen le, če je bila takrat
nastavljena nastavitev `RawMessages:Enabled`, ko je bilo e-poštno sporočilo arhivirano; poglejte
[Original Message Storage Settings](Setup.md#-original-message-storage-settings).
Informacija o tem, ali ima e-poštno sporočilo original, je prikazana v `hasRawMessage` v
[`EmailDetailDto`](#emaildetaildto).

| Glava odzivnega sporočila | Pomen |
| --- | --- |
| `X-Raw-Message-Sha256` | SHA-256 vrnjenih bajt, zabeležen ob shranitvi sporočila |
| `X-Raw-Message-Source` | `imap`, `graph`, `eml-file` (točne kopije) ali `serialized` (ponovno zapisano s strani解析nika, končnice vrnic normalizirane na CRLF) |
| `X-Raw-Message-Storage` | `postgres` ali `filesystem` — od kod so bile bajte prebrane (poglejte [Storage backend](RawMessages.md#storage-backend)) |

Bajte lahko trajajo v bazi podatkov ali v datoteki, odvisno od `RawMessages:Storage`
v času, ko je bilo sporočilo arhivirano; konališče to razredi za vsako sporočilo,
tako da sta oba tipa na voljo na enak način. Z `RawMessages:FileSystem:VerifyChecksumOnRead` (privzeto `true`) se
datoteka ponovno izračuna (re-hash) pred pošiljanjem in sporočilo, katere vsebina
ne ustreza več zabeleženemu kontrolnemu sumi, **ni** poslodeno.

Vrne `404`, če sporočilo ne obstaja ali ni vidno povzivalcu,
`404` z naslovom težave `No original message is stored for this email.`, če obstaja brez originala, in `500` z naslovom
`Stored original message failed its checksum.`, ko shranjena vsebina ne ustreza več
kontrolni sumi, zabeleženi ob času arhiviranja. Vrne `403` (problem+json), ko je
`Api:AllowMessageDownloads=false`. Zabeleži v dostopni dnevnik z vrsto `Download`.

```bash
curl -H "Authorization: Bearer $KEY" -o 9876.eml \
  https://host/api/v1/emails/9876/raw
sha256sum 9876.eml          # matches X-Raw-Message-Sha256
spamassassin -t < 9876.eml  # or: rspamc < 9876.eml
```

### Statistika {#stats}

```
GET /api/v1/stats
```

Vrne agregirane statistike arhivacije, ki so vidne uporabniku: skupno število arhiviranih
e-poštnih sporočil, vidnih računov pošte, prilog v teh sporočilih in skupno
velikost PostgreSQL baze podatkov v megabajtih. Za uporabnike brez administratorskih
pravic so številke omejene na poštne račune, dodeljene njim (isto omejevanje,
ki ga uporablja spletni nadzorni panel); administratorji vidijo globalne skupne vrednosti.

Za API ključe brez administratorskih pravic je `databaseSizeInMB` prazan niz: velikost
baze podatkov opisuje celotno instanco, ne obseg ključa. Emails, Accounts in
Attachments so vedno omejeni na račune, ki jih lahko ključ dostopa.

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

| Polje | Tip | Opombe |
| --- | --- | --- |
| `emails` | int | Arhivirane sporočilo vidna povzpovedatelju |
| `accounts` | int | Poštni računi vidni povzpovedatelju |
| `attachments` | int | Priloge pri teh vidnih sporočilih |
| `databaseSizeInMB` | string | Celotna velikost PostgreSQL baze podatkov v MB; prazno za ključe brez administratorskih pravic |

### Zdravje {#health}

```
GET /api/v1/health/live
GET /api/v1/health/ready
GET /api/v1/health
```

Vsa tri zahtevajo admin API ključ. `health/live` vrne 200 brez dotika katerekoli
odvisnosti. `health/ready` preveri PostgreSQL in arhivsko shemo ter vrne 503, ko
katera izmed obeh ni na voljo. `health` prav tako izvaja preverjanje svežine sinhronizacije in vrne `Degraded`
(HTTP 200), ko aktivni račun ni sinhroniziral v okviru `Health:SyncStaleMinutes`.

```json
{"status":"Healthy","checks":{"database":"Healthy","sync":"Healthy"}}
```

Celoten opis, vključno s ponašanjem 401/403/404 in Docker zdravstvenim preverjem, je v
**[Health and Metrics](Monitoring.md)**.

### Metrike {#metrics}

```
GET /api/v1/metrics
```

Vrne format tekstualne izložbe Prometheus. Zahteva admin API ključ in `Metrics:Enabled=true`; vsonsten končališče vrne 404. Nazivi metrik, oznake in primeri alarmov so v oddelek **[Health and Metrics](Monitoring.md)**.

### Dostopni zapisi {#access-logs}

```
GET /api/v1/logs
```

Vrne isto vsebino dostopnih zapisov, ki jo prikazuje stran Logs, od najnovejših naprej. Zahteva **admin API key**; veljavni ključ brez admin pravic vrne `403`. Branje zapisa ne ustvari novega dostopnega zapisa.

| Querij parameter | Tip | Opis |
| --- | --- | --- |
| `from` | date | Najkrajši datum zapisa (vključno), `YYYY-MM-DD` (UTC). |
| `to` | date | Najpoznejši datum zapisa (vključno), `YYYY-MM-DD` (UTC, vključuje celoten dan). |
| `username` | string | Le zapisi tega natančnega uporabniškega imena. |
| `type` | string | Le zapisi tega tipa dostopnega zapisa, npr. `Deletion`, `Search`, `Login`. Neznana vrednost vrne `400`. |
| `page` | int | Številka strani (začetna od 1,默认 `1`). |
| `pageSize` | int | Rezultatov na stran (default `Api:DefaultPageSize`, omejeno na `Api:MaxPageSize`). |

Vrne [paged envelope](#pagination) za [`AccessLogDto`](#accesslogdto).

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

## Vrsti podatkov {#data-types}

### MailAccountDto {#mailaccountdto}

| Polje | Tip | Opombe |
| --- | --- | --- |
| `id` | int | |
| `name` | string | |
| `emailAddress` | string | |
| `provider` | string | `IMAP`, `M365`, … |
| `isEnabled` | bool | |
| `lastSync` | datetime | UTC |

Polja s poverilami nikoli niso serijalizirana.

### FolderNodeDto {#foldernodedto}

| Polje | Tip | Opombe |
| --- | --- | --- |
| `name` | string | Ime končnega elementa |
| `fullPath` | string | Polna pot |
| `totalCount` | int | Sporočila v mapi |
| `level` | int | Stopnja vstavljenosti (0 = korenina) |
| `children` | FolderNodeDto[] | Podmapi |

### EmailSummaryDto {#emailsummarydto}

| Polje | Tip |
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

Vse iz [`EmailSummaryDto`](#emailsummarydto) plus:

| Polje | Tip | Opombe |
| --- | --- | --- |
| `cc` | string | |
| `bcc` | string | |
| `receivedDate` | datetime | |
| `messageId` | string | |
| `textBody` | string | Razvedeno preko verige nadomeščanja v telesu (body fallback chain) |
| `htmlBody` | string | Razvedeno preko verige nadomeščanja v telesu (body fallback chain) |
| `attachments` | AttachmentDto[] | Le metapodatki |
| `hasRawMessage` | bool | `true`, ko je izvorno sporočilo shranjeno in [`/raw`](#download-original-message) ga vrne |

### AttachmentDto {#attachmentdto}

| Polje | Tip | Opombe |
| --- | --- | --- |
| `id` | int | |
| `fileName` | string | |
| `contentType` | string | |
| `size` | long | Biti |

Biti priloge se pridobijo iz [končališča za prenos](#download-attachment),
ne iz tega DTO.

### AccessLogDto {#accesslogdto}

| Polje | Tip | Opombe |
| --- | --- | --- |
| `id` | int | |
| `timestamp` | datetime | UTC |
| `username` | string | Uporabnik, ki mu je dejanja pripisano |
| `type` | string | Tip dnevnika dostopa, npr. `Login`, `Search`, `Deletion` |
| `emailId` | int? | Referenčni e-poštni zapis, če se dejanje nanaša na enega |
| `emailSubject` | string? | Zadeva ob času izvedenega dejanja |
| `emailFrom` | string? | Pošiljatelj ob času izvedenega dejanja |
| `searchParameters` | string? | Povzetek iskanja ali opis filtra |
| `mailAccountId` | int? | Referenčni poštni predal |
| `mailAccountName` | string? | Razvedeno ime poštnega predala; `null`, ko je bilo račun izbrisan |
| `deletionReason` | string? | Razlog, ki ga je uporabnik navedel za ročno izbris; `null`, ko ni bilo zahtevano ali navedeno |

## Beleženje dostopa {#access-logging}

Vsak dostop do podatkov prek API se zabeleži v isti dnevniku dostopa, ki ga uporablja spletni vmesnik (vidno pod **Logs**), in se pripiše uporabniku, ki je lastnik ključa:

| Endpoint | Zabeležen tip |
| --- | --- |
| Search messages | `Search` |
| Get message | `Open` |
| Download attachment | `Download` |
| Download message (.eml) | `Download` |
| Download original message | `Download` |

Brezčasno branje samega dnevnika dostopa prek [`GET /api/v1/logs`](#access-logs) ni zabeleženo, zato branje revizijskega sledi ne spreminja dnevnika.

## OpenAPI in Swagger UI {#openapi-and-swagger-ui}

Ko je API omogočen in `Api:EnableSwaggerUi=true`:

- OpenAPI v1 dokumentacija je na naslovu **`/apidocs/spec/v1.json`**.
- Swagger UI je na naslovu **`/apidocs`**.

Obி dve poti sta zunaj `/api/`, zato sta omejeni z običajno spletno (s piškotki) avtentikacijo — za ogled zahtevana je prijavljena sesija v brskalniku in njima ni mogoče dostopati z API ključem.

### Referenčne točke na tej strani {#endpoint-reference-on-this-site}

Končne točke in tipi podatkov so tukaj objavljeni tudi kot generirana stran:
**[API Reference](API-Reference.md)**. Generira jo `tools/gen_api_reference.py` iz istega OpenAPI dokumenta — kopija je shranjena na `doc/assets/openapi-v1.json`. CI ne uspe, ko stran in specifikacija niso v sinkronizaciji, zato referenčna dokumentacija vedno opisuje dejansko razširjeno API.

!!! note "Regeneracija"
    Stran je generiran izhod. Če spremenite API (ali generator), nato zamenjajte `python3 tools/gen_api_reference.py` in predložite (commit) rezultat.

    Osveževanje same priložene specifikacije pomeni ponovno izvedbo generiranja dokumentacije med gradnjo, kot je opisano v `tools/README.md`.
