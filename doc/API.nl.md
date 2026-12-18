# Read-Only REST API (v1) {#read-only-rest-api-v1}

Mail Archiver wordt geleverd met een optionele, **read-only** REST API voor programmeurstoegang
tot gearchiveerde mail. Het is ontworpen voor automatisering en integratie-use-cases
(rapportage, e-discovery exports, monitoring) zonder door de web UI te gaan.

Het doel is om een script of AI-agent gearchiveerde mail te laten lezen **zonder ooit
de credentials van de Postbus te onthullen of te communiceren met de mailprovider.** Een gescopeerde
per-gebruiker API-key is een mogelijkheid om *het Archief te lezen*, niet een credential om
*de Postbus te zijn* — het erft alleen de Postbus machtigingen van de eigenaar, verleent geen schrijfweg, en kan onmiddellijk worden ingetrokken zonder het onderliggende mailaccount aan te raken.

> ⚠️ **De API is standaard uitgeschakeld.** Het moet expliciet worden ingeschakeld in
> de configuratie (zie [Enabling the API](#enabling-the-api)). Wanneer uitgeschakeld,
> geeft elke `/api/*` route `404 Not Found` terug.

De API is **read-only door ontwerp**: het legt accounts, mappen, berichtzoekopdrachten,
berichtdetails en bijlage downloads bloot. Het maakt nooit gegevens aan, wijzigt of
verwijdert deze.

## Inhoudsopgave {#table-of-contents}

- [De API inschakelen](#enabling-the-api)
- [Authenticatie](#authentication)
  - [API key formaat](#api-key-format)
  - [Key levenscyclus](#key-lifecycle)
  - [Machtigingsmodel](#permission-model)
  - [Beveiligingsonderbouwing](#security-rationale)
- [Conventies](#conventions)
  - [Base URL en versiering](#base-url-and-versioning)
  - [Paginering](#pagination)
  - [Fouten](#errors)
  - [Rate limiting](#rate-limiting)
- [Endpoints](#endpoints)
  - [Lijst met accounts](#list-accounts)
  - [Lijst met mappen](#list-folders)
  - [Berichten zoeken](#search-messages)
  - [Bericht ophalen](#get-message)
  - [Bijlage downloaden](#download-attachment)
  - [Bericht downloaden (.eml)](#download-message-eml)
  - [Origineel bericht downloaden](#download-original-message)
  - [Stats](#stats)
  - [Health](#health)
  - [Metrics](#metrics)
  - [Toegangslogs](#access-logs)
- [Datatypen](#data-types)
- [Toegangslogging](#access-logging)
- [OpenAPI en Swagger UI](#openapi-and-swagger-ui)
- [API Referentie](API-Reference.md) — gegenereerde endpoint en data-type referentie

## Het inschakelen van de API {#enabling-the-api}

De API is geconfigureerd onder de `Api`-sectie van `appsettings.json` (of de
gelijkwaardige omgevingsvariabelen, bijv. `Api__Enabled=true`):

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

1. **Create** — een gebruiker maakt een sleutel aan met een beschrijvende `Name` en een optionele
   vervaldatum. De respons toont de plaintext sleutel één keer.
2. **Use** — stuur de sleutel als bearer token. Elke geaccepteerde aanvraag ververst de
   `LastUsedAt` van de sleutel (schrijfacties worden beperkt tot maximaal één keer per ~5 minuten om
   te voorkomen dat er bij elke aanroep wordt geschreven).
3. **Expire** — als `ExpiresAt` is ingesteld en in het verleden ligt, wordt de sleutel geweigerd.
4. **Revoke** — de eigenaar van de sleutel of een administrator trekt de sleutel in
   (`RevokedAt` is ingesteld); deze wordt onmiddellijk en permanent geweigerd.

Een sleutel is **active** wanneer deze niet is ingetrokken, niet is verlopen, **en** de eigenaar
nog actief is. Een sleutel die om een van deze redenen inactief is, wordt geweigerd met `401`.

### Permission model {#permission-model}

Een API-sleutel erft exact dezelfde machtigingen als de gebruiker die de eigenaar is. De
geauthenticeerde principal draagt dezelfde claims als een normale web-login, dus
alle bestaande autorisatie

| Instelling | Standaard | Beschrijving |
| --- | --- | --- |
| `Enabled` | `false` | Master switch. Wanneer `false`, retourneren alle `/api/*` routes `404` en zijn het OpenAPI-document / Swagger UI niet in kaart gebracht. |
| `AllowAttachmentDownloads` | `true` | Wanneer `false`, retourneert het attachment download-endpoint `403`. Metadata over bijlagen wordt nog steeds geretourneerd door het message detail-endpoint. |
| `AllowMessageDownloads` | `true` | Wanneer `false`, retourneren de complete-message endpoints (`/eml` en `/raw`) `403`. Een volledig bericht bevat zijn bijlagen, dus **zowel** deze switch als `AllowAttachmentDownloads` moeten `true` zijn; het uitschakelen van een van beide schakelt beide endpoints uit. |
| `EnableSwaggerUi` | `true` | Wanneer `true` (en `Enabled` is `true`), wordt Swagger UI gemount op `/apidocs` en het OpenAPI-document op `/apidocs/spec/v1.json`. Beide vereisen een geauthenticeerde **web (cookie) sessie** — ze maken geen deel uit van `/api/` en zijn niet bereikbaar met een API-sleutel. |
| `DefaultPageSize` | `20` | Paginaformaat dat wordt gebruikt wanneer een aanvraag `pageSize` weglaat. |
| `MaxPageSize` | `100` | Bovengrens; grotere `pageSize` waarden worden beperkt tot deze waarde. |
| `RateLimitPerMinute` | `120` | Fixed-window request budget per API-sleutel per minuut (zie [Rate limiting](#rate-limiting)). |

## Authenticatie {#authentication}

De API authenticeert met **per-gebruiker API-sleutels** die als bearer token worden verzonden:

```
Authorization: Bearer ma_<43 url-safe base64 characters>
```

`/api/v1` accepteert **alleen** API-sleutels. Browsercookies worden niet geaccepteerd, waardoor de API geen CSRF-oppervlak heeft. Authenticatiefouten retourneren `401` met een `WWW-Authenticate: Bearer` header en een [problem+json](#errors) body — de API
**leidt nooit** door naar de inlogpagina.

Sleutels worden via self-service beheerd in de web UI onder **API Keys** (elke gebruiker beheert zijn eigen sleutels; beheerders kunnen de sleutels van elke gebruiker inzien en intrekken).

### API-sleutelformaat {#api-key-format}

Een sleutel is de string `ma_` gevolgd door 43 URL-veilige base64-tekens die 32 willekeurige bytes coderen (256 bits entropie):

```
ma_8Kf3pQ2sV9xT1bN6mW0rZ4yH7jL5dC8gA3eU2iO1kP
└┬┘└──────────────────────┬──────────────────────┘
prefix          43 chars base64url(32 random bytes)
```

Opslag:

- **`KeyPrefix`** — de eerste ~11 tekens (bijv. `ma_8Kf3pQ2`), opgeslagen in
  plaintext. Wordt gebruikt om een sleutel te identificeren in de UI en in logs. Geen geheim.
- **`KeyHash`** — de hex-gecodeerde SHA-256 van de volledige sleutel, opgeslagen onder een
  **unieke index**. De plaintext sleutel wordt nooit opgeslagen.

De volledige sleutel wordt de gebruiker **exact één keer** getoond, op het moment van aanmaken. Deze kan daarna niet meer worden opgehaald; een verloren sleutel moet worden ingetrokken en vervangen.

### Levenscyclus van de sleutel {#key-lifecycle}

1. **Aanmaken** — een gebruiker maakt een sleutel aan met een beschrijvende `Name` en een optionele
   verloopdatum. De respons toont de plaintext sleutel één keer.
2. **Gebruiken** — stuur de sleutel als bearer token. Elke geaccepteerde aanvraag ververst de
   `LastUsedAt` van de sleutel (schrijfacties worden beperkt tot maximaal één keer elke ~5 minuten om
   een schrijfactie bij elke aanroep te voorkomen).
3. **Verlopen** — als `ExpiresAt` is ingesteld en in het verleden ligt, wordt de sleutel geweigerd.
4. **Intrekken** — de eigenaar van de sleutel of een beheerder trekt de sleutel in
   (`RevokedAt` is ingesteld); deze wordt onmiddellijk en permanent geweigerd.

Een sleutel is **actief** wanneer deze niet is ingetrokken, niet is verlopen, **en** de eigenaar
nog actief is. Een sleutel die om een van deze redenen inactief is, wordt geweigerd met `401`.

### Machtigingsmodel {#permission-model}

Een API-sleutel erft exact de machtigingen van de gebruiker die de eigenaar is. De
geauthenticeerde principal draagt dezelfde claims als een normale weblogin, dus
alle bestaande autorisatielogica blijft ongewijzigd van toepassing:

- **Beheerders** (`IsAdmin`) zien alle mailaccounts en alle berichten.
- **Reguliere gebruikers** zien alleen de mailaccounts die aan hen zijn toegewezen
  (`UserMailAccount`). Accounts en berichten buiten die set worden behandeld als
  **niet-bestaand**: aanvragen hiervoor retourneren `404`, niet `403`, zodat de API
  niet de aanwezigheid van accounts lekt die een aanroeper niet kan zien.

### Beveiligingsonderbouwing {#security-rationale}

- **2FA bypass.** API-sleutels omzeilen per ontwerp tweestapsverificatie — dit is
  inherent aan niet-interactieve tokens (hetzelfde geldt voor personal access tokens
  op GitHub/GitLab). Dit wordt beperkt door: sleutels die **standaard uit staan**,
  intrekbaar zijn, optioneel verlopen, beperkt zijn tot de machtigingen van de gebruiker, en waarbij elke
  toegang wordt geregistreerd in het [access log](#access-logging).
- **Geen cookies op `/api`.** Cookie-authenticatie wordt niet geaccepteerd op `/api`
  routes, wat CSRF-zorgen voor de API wegneemt.
- **Transport.** Serveer de API in productie altijd via HTTPS zodat bearer tokens
  niet op de lijn worden blootgesteld.

## Conventies {#conventions}

### Base URL en versiering {#base-url-and-versioning}

Alle endpoints vallen onder `/api/v1`. De versie zit in het pad, zodat toekomstige
breaking changes als `/api/v2` kunnen worden uitgebracht zonder bestaande clients te verstoren.

Responses zijn `application/json` tenzij anders vermeld (bijlage downloads geven de
eigen content type van de bijlage terug). Alle timestamps zijn UTC, ISO 8601
(`2026-06-11T09:30:00Z`).

### Paginering {#pagination}

List endpoints retourneren een pagineringsenvelop:

```json
{
  "items": [ /* ... */ ],
  "page": 1,
  "pageSize": 20,
  "totalItems": 137,
  "totalPages": 7
}
```

- `page` is 1-gebaseerd. Pagina's buiten het bereik retourneren een lege `items` array (geen
  fout).
- `pageSize` staat standaard op `Api:DefaultPageSize` en wordt begrensd tot
  `[1, Api:MaxPageSize]`.

### Fouten {#errors}

Fouten gebruiken [RFC 7807](https://datatracker.ietf.org/doc/html/rfc7807)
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

| Status | Wanneer |
| --- | --- |
| `400 Bad Request` | Ongeldige parameters (bijv. niet-analyseerbare datum, ongeldige `sortBy`). |
| `401 Unauthorized` | Ontbrekende, foutieve, verlopen, ingetrokken of anderszins ongeldige sleutel. Inclusief `WWW-Authenticate: Bearer`. |
| `403 Forbidden` | Bijlage downloads aangevraagd terwijl `AllowAttachmentDownloads=false`, of bericht downloads terwijl `AllowMessageDownloads=false`. |
| `404 Not Found` | Resource bestaat niet **of** valt buiten de toegestane accounts van de aanroeper. Ook geretourneerd voor elke `/api/*` route wanneer `Api:Enabled=false`. |
| `429 Too Many Requests` | Rate limit overschreden. |
| `500 Internal Server Error` | Onverwachte serverfout (problem+json, nooit de HTML foutpagina). |

### Rate limiting {#rate-limiting}

Verzoeken worden beperkt door een fixed-window beleid van `Api:RateLimitPerMinute`
verzoeken per minuut (standaard `120`), gepartitioneerd door API key prefix (terugval naar client IP wanneer er geen sleutel aanwezig is). Het overschrijden van het budget retourneert `429`.

## Endpoints {#endpoints}

> Alle voorbeelden gaan ervan uit dat de API is ingeschakeld en dat `$KEY` een geldige sleutel bevat.

### Accounts opsommen {#list-accounts}

```
GET /api/v1/accounts
```

Geeft de mail accounts terug die zichtbaar zijn voor de aanroeper. Credential velden
(IMAP/OAuth username, password, client secret, …) worden **nooit** opgenomen.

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

### Mapen opsommen {#list-folders}

```
GET /api/v1/accounts/{id}/folders
```

Geeft de mappenboom voor één Account terug als een geneste structuur. Geeft `404` terug als
de Account niet bestaat of niet zichtbaar is voor de aanroeper.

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

### Berichten zoeken {#search-messages}

```
GET /api/v1/emails
```

Zoekt gearchiveerde berichten met dezelfde mogelijkheden als de web UI.

| Query parameter | Type | Beschrijving |
| --- | --- | --- |
| `q` | string | Full-text query over onderwerp, body, van, naar, cc, bcc. Ondersteunt field syntax, bijv. `subject:invoice`, `from:alice@example.com`. |
| `from` | date | Eerste verzenddatum (inclusief), `YYYY-MM-DD`. |
| `to` | date | Laatste verzenddatum (inclusief), `YYYY-MM-DD`. |
| `accountId` | int | Beperken tot één Account (moet zichtbaar zijn voor de aanroeper). |
| `folder` | string | Beperken tot één Map via het volledige pad. |
| `direction` | string | `incoming` of `outgoing`. |
| `page` | int | Paginanummer op basis van 1 (standaard `1`). |
| `pageSize` | int | Resultaten per pagina (standaard `Api:DefaultPageSize`, begrensd tot `Api:MaxPageSize`). |
| `sortBy` | string | Een van `sentDate` (standaard), `receivedDate`, `subject`, `from`, `to`. |
| `sortOrder` | string | `asc` of `desc` (standaard `desc`). |

Geeft een [paged envelope](#pagination) van [`EmailSummaryDto`](#emailsummarydto) terug.
Logt een [access log](#access-logging) entry van type `Search`.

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

### Bericht ophalen {#get-message}

```
GET /api/v1/emails/{id}
```

Geeft het volledige bericht terug inclusief bodies. De body gebruikt dezelfde fallback-keten als de web UI: `OriginalBodyHtml` (ruwe bytes) → `BodyUntruncatedHtml` →
`HtmlBody`, en het equivalent voor de tekstbody. Geeft `404` terug als het bericht
niet bestaat of toebehoort aan een account buiten de machtigingen van de aanroeper. Logt een toegangseintrag in het auditlogboek van het type `Open`.

Geeft een [`EmailDetailDto`](#emaildetaildto) terug.

### Bijlage downloaden {#download-attachment}

```
GET /api/v1/emails/{id}/attachments/{attachmentId}
```

Streamt de bytes van de bijlage met de opgeslagen content type en bestandsnaam. Geeft
`404` terug als het bericht of de bijlage niet bestaat of niet zichtbaar is voor de
aanroeper. Geeft `403` (problem+json) terug wanneer `Api:AllowAttachmentDownloads=false`.
Registreert een auditlogboek-invoer van het type `Download`.

```bash
curl -H "Authorization: Bearer $KEY" -OJ \
  https://host/api/v1/emails/9876/attachments/12
```

### Download bericht (.eml) {#download-message-eml}

```
GET /api/v1/emails/{id}/eml
```

Geeft het bericht terug als `message/rfc822`, opnieuw opgebouwd uit de gearchiveerde velden:
adressen, de opgeslagen ruwe headers (`Received`, `Authentication-Results`,
`X-Spam-*`, …), bodies en bijlagen. Werkt voor elke gearchiveerde e-mail. Het is
dezelfde reconstructie die de account export van de web UI produceert, dus het is **niet**
byte-identiek aan wat is ontvangen: DKIM-handtekeningen zullen hier niet tegen geverifieerd kunnen worden.
Gebruik [`/raw`](#download-original-message) hiervoor.

Geeft `404` terug als het bericht niet bestaat of niet zichtbaar is voor de aanroeper, en
`403` (problem+json) wanneer `Api:AllowMessageDownloads=false`. Logt een toegangseintree van het type `Download` in het auditlogboek.

```bash
curl -H "Authorization: Bearer $KEY" -OJ \
  https://host/api/v1/emails/9876/eml
```

### Download origineel bericht {#download-original-message}

```
GET /api/v1/emails/{id}/raw
```

Geeft het originele bericht terug zoals ontvangen (`message/rfc822`), voor spam-analyse,
DKIM-verificatie of forensische controles. Het origineel wordt alleen opgeslagen wanneer
`RawMessages:Enabled` was ingesteld op het moment dat de e-mail werd gearchiveerd; zie
[Original Message Storage Settings](Setup.md#-original-message-storage-settings).
Of een e-mail een origineel heeft, wordt aangegeven door `hasRawMessage` in
[`EmailDetailDto`](#emaildetaildto).

| Response header | Betekenis |
| --- | --- |
| `X-Raw-Message-Sha256` | SHA-256 van de geretourneerde bytes, geregistreerd toen het bericht werd opgeslagen |
| `X-Raw-Message-Source` | `imap`, `graph`, `eml-file` (exacte kopieën) of `serialized` (opnieuw geschreven door de parser, regeleinden genormaliseerd naar CRLF) |
| `X-Raw-Message-Storage` | `postgres` of `filesystem` — waar de bytes vandaan zijn gelezen (zie [Storage backend](RawMessages.md#storage-backend)) |

De bytes kunnen zich in de database bevinden of in een bestand, afhankelijk van
`RawMessages:Storage` op het moment dat het bericht werd gearchiveerd; het eindpunt
lost dat per bericht op, zodat beide soorten op dezelfde manier worden geserveerd. Met
`RawMessages:FileSystem:VerifyChecksumOnRead` (standaard `true`) wordt het bestand
opnieuw gehasht voordat het wordt verzonden, en een bericht waarvan de inhoud niet langer overeenkomt met de
geregistreerde checksum wordt **niet** geserveerd.

Geeft `404` terug als het bericht niet bestaat of niet zichtbaar is voor de aanroeper,
`404` met de probleemtitel `No original message is stored for this email.`
wanneer het wel bestaat maar geen origineel heeft, en `500` met de titel
`Stored original message failed its checksum.` wanneer de opgeslagen inhoud niet langer
overeenkomt met de checksum die op het moment van archiveren is geregistreerd. Geeft `403` (problem+json) terug wanneer
`Api:AllowMessageDownloads=false`. Logt een toegangseintree van het type `Download`.

```bash
curl -H "Authorization: Bearer $KEY" -o 9876.eml \
  https://host/api/v1/emails/9876/raw
sha256sum 9876.eml          # matches X-Raw-Message-Sha256
spamassassin -t < 9876.eml  # or: rspamc < 9876.eml
```

### Statistieken {#stats}

```
GET /api/v1/stats
```

Geeft geaggregeerde Archiefstatistieken terug die zichtbaar zijn voor de aanroeper: het totaal aantal gearchiveerde e-mails, zichtbare mail Accounts, Bijlagen bij die e-mails, en de totale PostgreSQL database grootte in megabytes. Voor niet-beheerders zijn de tellingen beperkt tot de mail Accounts die aan hen zijn toegewezen (dezelfde afbakening die het webdashboard toepast); beheerders zien globale totalen.

Voor niet-beheerder API-sleutels is `databaseSizeInMB` een lege string: de database grootte beschrijft de gehele instantie, niet de scope van de sleutel. E-mails, Accounts en Bijlagen zijn altijd beperkt tot de Accounts waar de sleutel toegang toe heeft.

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

| Veld | Type | Opmerkingen |
| --- | --- | --- |
| `emails` | int | Gearchiveerde berichten zichtbaar voor de aanroeper |
| `accounts` | int | Mail Accounts zichtbaar voor de aanroeper |
| `attachments` | int | Bijlagen op die zichtbare berichten |
| `databaseSizeInMB` | string | Totale grootte van de PostgreSQL database in MB; leeg voor niet-admin sleutels |

### Gezondheid {#health}

```
GET /api/v1/health/live
GET /api/v1/health/ready
GET /api/v1/health
```

Alle drie vereisen een admin API-sleutel. `health/live` geeft 200 terug zonder een afhankelijkheid aan te raken. `health/ready` controleert PostgreSQL en het archiefschema en geeft 503 terug wanneer een van beide niet beschikbaar is. `health` voert ook de sync freshness check uit en geeft `Degraded` (HTTP 200) terug wanneer een ingeschakeld account niet binnen `Health:SyncStaleMinutes` heeft gesynchroniseerd.

```json
{"status":"Healthy","checks":{"database":"Healthy","sync":"Healthy"}}
```

De volledige beschrijving, inclus_ de 401/403/404 gedrag en de Docker health check, is te vinden in **[Health and Metrics](Monitoring.md)**.

### Metrieken {#metrics}

```
GET /api/v1/metrics
```

Geeft Prometheus tekst-expositieformaat terug. Vereist een admin API-sleutel en
`Metrics:Enabled=true`; anders geeft het eindpunt 404 terug. De metrieknamen, labels en
alert-voorbeelden staan in **[Health and Metrics](Monitoring.md)**.

### Toeganglogs {#access-logs}

```
GET /api/v1/logs
```

Geeft dezelfde toeganglogboekvermeldingen terug die de pagina Logs laat zien, nieuwste eerst. Vereist een
**admin API-sleutel**; een geldige niet-admin sleutel krijgt `403`. Het lezen van het logboek schrijft zelf geen
toeganglogboekvermelding.

| Queryparameter | Type | Beschrijving |
| --- | --- | --- |
| `from` | date | Eerste logdatum (inclusief), `YYYY-MM-DD` (UTC). |
| `to` | date | Laatste logdatum (inclusief), `YYYY-MM-DD` (UTC, inclusief de hele dag). |
| `username` | string | Alleen vermeldingen van deze exacte gebruikersnaam. |
| `type` | string | Alleen vermeldingen van dit type toeganglogboek, bijv. `Deletion`, `Search`, `Login`. Een onbekende waarde geeft `400` terug. |
| `page` | int | Paginanummer op basis van 1 (standaard `1`). |
| `pageSize` | int | Resultaten per pagina (standaard `Api:DefaultPageSize`, begrensd tot `Api:MaxPageSize`). |

Geeft een [gepagineerde envelop](#pagination) terug van [`AccessLogDto`](#accesslogdto).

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

## Datatypen {#data-types}

### MailAccountDto {#mailaccountdto}

| Veld | Type | Opmerkingen |
| --- | --- | --- |
| `id` | int | |
| `name` | string | |
| `emailAddress` | string | |
| `provider` | string | `IMAP`, `M365`, … |
| `isEnabled` | bool | |
| `lastSync` | datetime | UTC |

Er worden nooit velden met inloggegevens geserialiseerd.

### FolderNodeDto {#foldernodedto}

| Veld | Type | Opmerkingen |
| --- | --- | --- |
| `name` | string | Leaf name |
| `fullPath` | string | Volledig pad |
| `totalCount` | int | Berichten in map |
| `level` | int | Nesting diepte (0 = root) |
| `children` | FolderNodeDto[] | Sub-mappen |

### EmailSummaryDto {#emailsummarydto}

| Veld | Type |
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

Alles van [`EmailSummaryDto`](#emailsummarydto) plus:

| Veld | Type | Opmerkingen |
| --- | --- | --- |
| `cc` | string | |
| `bcc` | string | |
| `receivedDate` | datetime | |
| `messageId` | string | |
| `textBody` | string | Opgelost via de body fallback chain |
| `htmlBody` | string | Opgelost via de body fallback chain |
| `attachments` | AttachmentDto[] | Alleen metadata |
| `hasRawMessage` | bool | `true` wanneer het originele bericht is opgeslagen en [`/raw`](#download-original-message) het teruggeeft |

### AttachmentDto {#attachmentdto}

| Veld | Type | Opmerkingen |
| --- | --- | --- |
| `id` | int | |
| `fileName` | string | |
| `contentType` | string | |
| `size` | long | Bytes |

Bijlage bytes worden verkregen van het [download endpoint](#download-attachment),
niet van deze DTO.

### AccessLogDto {#accesslogdto}

| Veld | Type | Opmerkingen |
| --- | --- | --- |
| `id` | int | |
| `timestamp` | datetime | UTC |
| `username` | string | Gebruiker waaraan de actie wordt toegeschreven |
| `type` | string | Access log type, bijv. `Login`, `Search`, `Deletion` |
| `emailId` | int? | Verwezen e-mail, wanneer de actie hier betrekking op heeft |
| `emailSubject` | string? | Onderwerp op het moment van de actie |
| `emailFrom` | string? | Afzender op het moment van de actie |
| `searchParameters` | string? | Zoeksamenvatting of filterbeschrijving |
| `mailAccountId` | int? | Verwezen Postbus |
| `mailAccountName` | string? | Opgeloste Postbus naam; `null` toen het account werd verwijderd |
| `deletionReason` | string? | Reden die de gebruiker gaf voor een handmatige verwijdering; `null` wanneer er geen vereist was of werd opgegeven |

## Toegangslogging {#access-logging}

Elke gegevenstoegang via de API wordt geregistreerd in hetzelfde toegangslogboek dat wordt gebruikt door de web UI (zichtbaar onder **Logs**), toegewezen aan de eigenaar van de sleutel:

| Endpoint | Gelogd type |
| --- | --- |
| Search messages | `Search` |
| Get message | `Open` |
| Download attachment | `Download` |
| Download message (.eml) | `Download` |
| Download original message | `Download` |

Het lezen van het toegangslogboek zelf via [`GET /api/v1/logs`](#access-logs) wordt niet geregistreerd, dus het lezen van het auditlogboek verandert het niet.

## OpenAPI en Swagger UI {#openapi-and-swagger-ui}

Wanneer de API is ingeschakeld en `Api:EnableSwaggerUi=true`:

- Het OpenAPI v1-document wordt aangeboden op **`/apidocs/spec/v1.json`**.
- Swagger UI wordt aangeboden op **`/apidocs`**.

Beide paden bevinden zich buiten `/api/` en worden daarom beveiligd door de normale web(cookie)authenticatie — een ingelogde browsersessie is vereist om ze te bekijken, en ze kunnen niet worden bereikt met een API-sleutel.

### Endpoint-referentie op deze site {#endpoint-reference-on-this-site}

De endpoints en datatypen worden hier ook gepubliceerd als een gegenereerde pagina:
**[API Reference](API-Reference.md)**. Deze wordt gerenderd vanuit hetzelfde OpenAPI-document — een kopie wordt bijgehouden op `doc/assets/openapi-v1.json` — door
`tools/gen_api_reference.py`. CI faalt wanneer de pagina en de specificatie niet meer in Synchronisatie zijn, dus de referentie beschrijft altijd de API die daadwerkelijk wordt geleverd.

!!! note "Regenereren"
    De pagina is gegenereerde output. Wijzig de API (of de generator), voer dan
    `python3 tools/gen_api_reference.py` uit en commit het resultaat.

    Het verversen van de meegeleverde specificatie zelf betekent het opnieuw uitvoeren van de documentgeneratie tijdens de build, zoals beschreven in `tools/README.md`.
