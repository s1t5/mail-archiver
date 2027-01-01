# MCP Server (Model Context Protocol) {#mcp-server-model-context-protocol}

Mail Archiver wordt geleverd met een optionele **MCP (Model Context Protocol) server** die de gearchiveerde e-mail beschikbaar stelt voor AI-agenten via de Streamable HTTP-transport. Het spiegelt de read-only [REST API](API.md): dezelfde gegevens, hetzelfde per-gebruiker machtigingsmodel, dezelfde toegangslogging — alleen verpakt als MCP-tools in plaats van REST-endpoints, zodat een LLM-agent deze direct kan ontdekken en aanroepen.

Het doel is om een AI-agent te laten werken met gearchiveerde e-mail **zonder ooit de inloggegevens van de Postbus bloot te leggen of te communiceren met de e-mailprovider.** Een beperkte per-gebruiker API-sleutel is een mogelijkheid om *het Archief te gebruiken*, niet een inlogmiddel om *de Postbus te zijn* — het erft alleen de Postbus-machtigingen van de eigenaar, kan onmiddellijk worden ingetrokken zonder het onderliggende e-mail Account aan te raken, en elke aanroep wordt geregistreerd in het Auditlogboek.

> ⚠️ **De MCP server is standaard uitgeschakeld.** Deze moet expliciet worden ingeschakeld in de configuratie (zie [Enabling the MCP server](#enabling-the-mcp-server)). Wanneer uitgeschakeld, retourneert het `/mcp` endpoint `404 Not Found`.

De MCP server is **ontworpen als read-only** voor het Archief: het biedt tools om Accounts op te sommen, mappen op te sommen, berichten te zoeken, een bericht te lezen en een Bijlage te downloaden. Het maakt nooit gearchiveerde gegevens aan, wijzigt of verwijdert deze niet. De enige uitzondering is de optionele write tool `create_draft`, beveiligd door `Mcp:AllowDraftCreation` (standaard uit), die een nieuw concept opslaat in een live Postbus drafts map en nooit iets verzendt.

## Wat een AI-agent kan doen met de Mail Archiver MCP {#what-an-ai-agent-can-do-with-the-mail-archiver-mcp}

Met één beperkte API-sleutel krijgt een agent het volledige Archief als een set ontdekbare tools, zonder Postbus-wachtwoord, zonder IMAP- of Graph-toegang en zonder aangepaste integratiecode. Typische taken, van begin tot eind:

| Taak | Agent workflow |
| --- | --- |
| Alles vinden | `list_accounts` en dan `search_emails` op basis van volledige tekst, datumbereik, Account, Map of richting, en dan `get_email` voor de volledige body. |
| Vragen over e-mail beantwoorden | Zoeken, de resultaten lezen en samenvatten op basis van de gearchiveerde tekst en HTML-bodies, inclusief de afzender, ontvangers en datums. |
| Facturen en herinneringen bijhouden | Scannen op facturen, herinneringen en betalingsberichten, vervaldatums en bedragen extraheren, en deze doorgeven aan een agenda- of takensysteem. |
| Afspraken bijhouden | Scannen op afspraakbevestigingen, datum en tijd extraheren, en agenda-items met herinneringen aanmaken. |
| Werken met bijlagen | `get_email` toont metadata van de Bijlage, `get_attachment` geeft de bytes terug als base64, bijvoorbeeld om een PDF-factuur of een agenda-uitnodiging te lezen. |
| Forensisch onderzoek en betrouwbaarheidscontroles | `get_email_eml` herbouwt het bericht vanuit de gearchiveerde velden, `get_email_raw` geeft het opgeslagen origineel exact terug zoals ontvangen, zodat DKIM-, SPF- en ARC-controles daadwerkelijk verifiëren. |
| Een conceptantwoord opstellen | `list_folders` om de map met concepten te identificeren, `get_email` voor het origineel, en dan `create_draft` slaat een conceptantwoord in een thread op in de actieve Postbus, zodat een mens dit kan controleren en verzenden. Niets wordt automatisch verzonden. |
| Controleren wat de agent heeft gedaan | Elke aanroep wordt geschreven naar het toegangsprotocol met de eigenaar-gebruikersnaam, zichtbaar op de Logs-pagina naast REST- en web-UI-activiteit. |

Kortom: het Archief blijft de enige bron van waarheid, de agent leest het via tools in plaats van de Postbus te openen, en het enige dat de agent ooit kan terugschrijven is een concept dat een mens nog steeds moet verzenden.

## Inhoudsopgave {#table-of-contents}

- [Wat een AI-agent kan doen met de Mail Archiver MCP](#what-an-ai-agent-can-do-with-the-mail-archiver-mcp)
- [Het inschakelen van de MCP-server](#enabling-the-mcp-server)
- [Authenticatie](#authentication)
- [Transport en endpoint](#transport-and-endpoint)
- [Tools](#tools)
  - [list_accounts](#list_accounts)
  - [list_folders](#list_folders)
  - [search_emails](#search_emails)
  - [get_email](#get_email)
  - [get_attachment](#get_attachment)
  - [get_email_eml](#get_email_eml)
  - [get_email_raw](#get_email_raw)
  - [create_draft](#create_draft)
- [Rate limiting](#rate-limiting)
- [Toegang logging](#access-logging)
- [Een agent verbinden](#connecting-an-agent)
- [Beveiligingsrichtlijnen voor internetblootstelling](#security-guidance-for-internet-exposure)

## Het inschakelen van de MCP server {#enabling-the-mcp-server}

De MCP server is geconfigureerd onder de `Mcp` sectie van `appsettings.json` (of
de equivalente omgevingsvariabelen, bijv. `Mcp__Enabled=true`):

```json
"Mcp": {
  "Enabled": false,
  "AllowAttachmentDownloads": true,
  "DefaultPageSize": 20,
  "MaxResults": 100,
  "MaxAttachmentBytes": 10000000,
  "AllowMessageDownloads": true,
  "MaxMessageBytes": 10000000,
  "AllowDraftCreation": false,
  "MaxDraftBytes": 10000000,
  "RateLimitPerMinute": 120
}
```

| Instelling | Standaard | Beschrijving |
| --- | --- | --- |
| `Enabled` | `false` | Hoofdschakelaar. Wanneer `false`, geeft het `/mcp` endpoint `404` terug. |
| `AllowAttachmentDownloads` | `true` | Wanneer `false`, geeft `get_attachment` een foutmelding terug in plaats van bijlage bytes. Metadata over bijlagen wordt nog steeds geretourneerd door `get_email`. |
| `DefaultPageSize` | `20` | Paginaformaat gebruikt door `search_emails` wanneer de aanroeper `pageSize` weglaat. |
| `MaxResults` | `100` | Bovengrens voor de `search_emails` paginaformaat; grotere waarden worden begrensd. |
| `MaxAttachmentBytes` | `10000000` | Maximale bijlage grootte (in bytes) die `get_attachment` inline als base64 zal retourneren; grotere bijlagen worden geweigerd. |
| `AllowMessageDownloads` | `true` | Wanneer `false`, geven `get_email_eml` en `get_email_raw` een foutmelding terug in plaats van het bericht. Een volledig bericht bevat zijn bijlagen, dus **zowel** deze schakelaar als `AllowAttachmentDownloads` moeten `true` zijn; het uitschakelen van een van beide schakelaars deactiveert beide tools. |
| `MaxMessageBytes` | `10000000` | Maximale berichtgrootte (in bytes) die `get_email_eml` en `get_email_raw` inline zullen retourneren; grotere berichten worden geweigerd. |
| `AllowDraftCreation` | `false` | Hoofdschakelaar voor de write tool `create_draft`. Standaard uit: concepten komen terecht in een live Postbus, niet in het Archief. |
| `MaxDraftBytes` | `10000000` | Bovengrens voor de body die wordt geaccepteerd door `create_draft`; grotere bodies worden geweigerd. |
| `RateLimitPerMinute` | `120` | Vast venster aan request budget per API key per minuut (zie [Rate limiting](#rate-limiting)). |

## Authenticatie {#authentication}

De MCP-server authenticeert met **dezelfde per-gebruiker API-sleutels als de REST
API**, verzonden als een bearer token:

```
Authorization: Bearer ma_<43 url-safe base64 characters>
```

API-sleutels worden aangemaakt en beheerd in de web UI onder **API Keys**. Een sleutel
erft exact dezelfde machtigingen van de gebruiker die de eigenaar is (een admin ziet alle
accounts; een beperkte gebruiker ziet alleen de toegewezen accounts). Sleutels kunnen
worden ingetrokken of verlopen onafhankelijk van de onderliggende mailaccounts. Raadpleeg de
[sectie over REST API-authenticatie](API.md#authentication) voor de volledige levenscyclus van de sleutel
en het machtigingsmodel — MCP-sleutels zijn geen aparte credential store.

Wanneer de MCP-server is uitgeschakeld, of er geen/een ongeldig bearer token wordt gepresenteerd,
geeft de endpoint respectievelijk `404` / `401` terug (het wordt nooit doorverwezen naar de login-
pagina).

## Transport en endpoint {#transport-and-endpoint}

De MCP-server gebruikt het **Streamable HTTP**-transport en is gemount op:

```
POST /mcp
```

Het draait in **stateless**-modus (één JSON-RPC-verzoek per HTTP-verzoek), wat de aanbevolen modus is voor servers die geen server-naar-client-verzoeken nodig hebben zoals sampling of elicitation. Tools worden ontdekt via het standaard MCP `tools/list`-verzoek en aangeroepen via `tools/call`.

## Tools {#tools}

### list_accounts {#list_accounts}

Lijst de mail accounts waar de huidige API-sleutel toegang toe heeft. Retourneert `id`, `name`, `emailAddress`, `provider`, `isEnabled` en `lastSync`.

**Parameters:** geen.

**Resultaat:** array van account objecten. Gebruik de geretourneerde `id` met `list_folders`
en `search_emails`.

### list_folders {#list_folders}

Lijst de mappenboom van een enkel mail Account, met e-mailaantallen per Map.

**Parameters:**

| Name | Type | Required | Description |
| --- | --- | --- | --- |
| `accountId` | integer | yes | De mail Account id (van `list_accounts`). |

**Result:** array van folder objecten, elk met `name`, `fullPath`, `totalCount`,
`level` en recursieve `children`. Geeft een lege lijst terug als het Account niet
bestaat of de sleutel hiervoor niet is geautoriseerd.

### search_emails {#search_emails}

Zoekt gearchiveerde e-mails via een full-text query, datumbereik, Account, Map en richting.

**Parameters:**

| Name | Type | Required | Description |
| --- | --- | --- | --- |
| `q` | string | no | Full-text zoekopdracht (onderwerp, body, van/naar). |
| `from` | string (ISO-8601) | no | Verzonden op of na UTC datum/tijd filter. |
| `to` | string (ISO-8601) | no | Verzonden op of voor UTC datum/tijd filter. |
| `accountId` | integer | no | Beperk tot een enkele mail Account id. |
| `folder` | string | no | Beperk tot een enkele volledige Map pad (bijv. `INBOX`). |
| `direction` | string | no | `incoming` of `outgoing`. |
| `page` | integer | no | Paginanummer beginnend bij 1 (standaard `1`). |
| `pageSize` | integer | no | Paginagrootte; begrensd tot `[1, MaxResults]`. `0` gebruikt `DefaultPageSize`. |
| `sortBy` | string | no | `sentdate` (standaard), `receiveddate`, `subject`, `from`, `to`. |
| `sortOrder` | string | no | `asc` of `desc` (standaard `desc`). |

**Resultaat:** een gepageerd object met `items` (array van e-mail samenvattingen), `page`,
`pageSize`, `totalItems`, `totalPages`. Elke samenvatting bevat `id`, `accountId`,
`subject`, `from`, `to`, `sentDate`, `isOutgoing`, `hasAttachments` en
`folderName`. Geef een geretourneerde `id` door aan `get_email` voor de volledige body en
Bijlage lijst.

### get_email {#get_email}

Haalt de volledige inhoud van een enkele gearchiveerde e-mail op.

**Parameters:**

| Naam | Type | Vereist | Beschrijving |
| --- | --- | --- | --- |
| `id` | integer | ja | De gearchiveerde e-mail id (van `search_emails`). |

**Resultaat:** een enkel e-mail object met alle samenvattende velden plus `cc`, `bcc`,
`receivedDate`, `messageId`, `textBody`, `htmlBody` en `attachments` (array van
`{ id, fileName, contentType, size }`) en `hasRawMessage` (of
`get_email_raw` de originele kan teruggeven). Geeft `null` terug als de e-mail niet
bestaat of de sleutel niet is geautoriseerd voor het account.

### get_attachment {#get_attachment}

Downloadt een enkele e-mailbijlage als een base64-blob.

**Parameters:**

| Naam | Type | Vereist | Beschrijving |
| --- | --- | --- | --- |
| `id` | integer | ja | De id van de gearchiveerde e-mail waartoe de bijlage behoort. |
| `attachmentId` | integer | ja | De bijlage id (van `get_email`'s `attachments`). |

**Resultaat:** een object met `id`, `emailId`, `fileName`, `contentType`, `size`
en `base64Data` (de ruwe bijlage bytes, base64-gecodeerd). De tool geeft een
fout terug wanneer `Mcp:AllowAttachmentDownloads=false`, wanneer de bijlage `Mcp:MaxAttachmentBytes` overschrijdt, of wanneer de sleutel niet is geautoriseerd voor het
account van de e-mail.

### get_email_eml {#get_email_eml}

Geeft een e-mail terug als een volledig RFC 5322-bericht (`.eml`), opnieuw opgebouwd uit de
gearchiveerde velden: de opgeslagen headers (`Received`, `Authentication-Results`,
`X-Spam-*`, …), bodies en bijlagen. Werkt voor elke gearchiveerde e-mail, maar het
resultaat is niet byte-identiek aan wat is ontvangen, dus DKIM-handtekeningen zullen niet worden geverifieerd — gebruik [`get_email_raw`](#get_email_raw) hiervoor. Spiegelt
`GET /api/v1/emails/{id}/eml`.

**Parameters:**

| Naam | Type | Vereist | Beschrijving |
| --- | --- | --- | --- |
| `id` | integer | ja | De gearchiveerde e-mail id (van `search_emails`). |

**Resultaat:** een object met `emailId`, `kind` (`eml`), `source` (`null`),
`sha256`, `size`, `encoding` en `content`. `content` is de berichttekst wanneer
`encoding` `utf-8` is, en het bericht base64-gecodeerd wanneer `encoding`
`base64` is (berichten die geen geldige UTF-8 zijn, zodat geen enkele byte wordt gewijzigd). De tool
geeft een foutmelding wanneer `Mcp:AllowMessageDownloads=false`, wanneer het bericht
`Mcp:MaxMessageBytes` overschrijdt, of wanneer de sleutel niet is geautoriseerd voor het
Account van de e-mail.

### get_email_raw {#get_email_raw}

Geeft het originele bericht exact terug zoals ontvangen, voor spam-analyse,
DKIM/SPF/ARC-controles of forensisch onderzoek. Alleen beschikbaar wanneer het origineel werd opgeslagen op het moment van
Archief (`RawMessages:Enabled`, zie
[Original Message Storage Settings](Setup.md#-original-message-storage-settings));
`get_email` rapporteert het als `hasRawMessage`. Spiegelt
`GET /api/v1/emails/{id}/raw`.

**Parameters:**

| Name | Type | Required | Description |
| --- | --- | --- | --- |
| `id` | integer | yes | De gearchiveerde e-mail id (van `search_emails`). |

**Resultaat:** hetzelfde object als `get_email_eml` met `kind` `raw`, waarbij `source` is ingesteld
op hoe het origineel is vastgelegd (`imap`, `graph`, `eml-file` — exacte kopieën —
of `serialized`, herschreven door de parser met regelafsluitingen genormaliseerd naar CRLF)
en `sha256` de checksum die is opgenomen op het moment van Archief. Geeft dezelfde fouten terug als
`get_email_eml`, en een fout wanneer er geen origineel is opgeslagen voor de e-mail.

De bytes worden gelezen van waar ze zijn opgeslagen — de database of een bestand,
afhankelijk van `RawMessages:Storage` op het moment van Archief (zie
[Storage backend](RawMessages.md#storage-backend)). Met
`RawMessages:FileSystem:VerifyChecksumOnRead` (standaard `true`) wordt het bestand
opnieuw gehasht voordat het wordt geretourneerd; een bericht waarvan de inhoud niet langer overeenkomt met de
opgenomen checksum wordt geweigerd met een fout in plaats van geretourneerd.

### create_draft {#create_draft}

Maakt een conceptbericht aan in de conceptenmap van een actieve Postbus. Dit is de
enige write tool. Het verzendt nooit mail: het concept wacht in de Postbus tot
een mens het controleert, bewerkt en verzendt.

Workflow voor een agent die reageert op een gearchiveerde mail:

1. Roep `list_accounts` aan om het Account te vinden.
2. Roep `list_folders` aan voor dat Account en kies de Map die gemarkeerd is als concepten
   (bekende conceptenmap, IMAP special-use `\Drafts`, of een naam zoals
   `Drafts` / `Entwürfe`). Kies nooit `INBOX` of een verzonden map.
3. Roep `get_email` aan voor de originele mail.
4. Stel het antwoord samen en roep `create_draft` aan met de gekozen conceptenmap.

De server valideert de voorgestelde Map opnieuw tegen de actuele mappenlijst en
wijst mappen die geen concepten zijn af met de kandidaatlijst. Bij `originalEmailId` is de
onderwerptekst standaard `Re: <original subject>` en wijzen `In-Reply-To` /
`References` naar het origineel. Het concept wordt toegevoegd met de draft flag
op IMAP (`AppendAsync` met `MessageFlags.Draft`) en aangemaakt met
`IsDraft=true` op Microsoft Graph. De conceptenmap wordt nooit automatisch
aangemaakt; als er geen bestaat, geeft de aanroep een foutmelding terug met de kandidaten.
Concepten die op deze manier zijn aangemaakt, kunnen bij de volgende synchronisatie worden teruggesynchroniseerd naar het Archief,
tenzij de Map is uitgesloten.

**Parameters:**

| Naam | Type | Verplicht | Beschrijving |
| --- | --- | --- | --- |
| `accountId` | integer | ja | Mail Account id van `list_accounts`. |
| `draftFolder` | string | ja | Volledig pad van de conceptenmap zoals geretourneerd door `list_folders`. |
| `to` | string | ja | Ontvanger adressen, komma-gescheiden. |
| `cc` | string | nee | CC ontvanger adressen, komma-gescheiden. |
| `subject` | string | nee | Standaard `Re: <original subject>` wanneer `originalEmailId` is opgegeven. |
| `body` | string | ja | Concept body, tot `Mcp:MaxDraftBytes`. |
| `bodyIsHtml` | boolean | nee | `true` wanneer `body` HTML is, standaard `false`. |
| `originalEmailId` | integer | nee | Gearchiveerd e-mail id van `get_email` om op te reageren. |

**Resultaat:** `{ success, provider, accountId, draftFolder, messageId, error, candidates }`.
`candidates` vermeldt de gedetecteerde conceptenmappen wanneer de voorgestelde Map
is afgewezen of er geen is gevonden. Succes wordt gelogd op de **Logs** pagina als
`DraftCreated`. Beveiligd door `Mcp:AllowDraftCreation` (standaard `false`); Account
toegang heeft dezelfde per-user scoping als de read tools. IMPORT accounts en Bijlagen worden niet ondersteund.

## Rate limiting {#rate-limiting}

De MCP server heeft een eigen fixed-window rate-limit beleid (`"Mcp"`), gepartitioneerd
op basis van de niet-geheime API-key prefix (de eerste 11 tekens van de `ma_...` token),
waarbij wordt teruggevallen op het client IP wanneer er geen bearer token aanwezig is. Het budget wordt
geconfigureerd via `Mcp:RateLimitPerMinute` (standaard `120` per minuut). Wanneer dit
wordt overschreden, geeft de endpoint `429 Too Many Requests` terug met een `Retry-After`
header. Dit staat los van het rate-limit beleid van de REST API.

## Toegangslenging {#access-logging}

Elke tool call wordt gelogd via dezelfde `IAccessLogService` als de REST API,
met de eigenaar gebruikersnaam en het bijbehorende toegangstype (`Search`, `Open`,
`Download`). MCP-activiteit is daarom zichtbaar op de **Logs** pagina naast
REST API- en web-UI-activiteit, voor één enkel auditlogboek.

## Een agent verbinden {#connecting-an-agent}

De MCP-server spreekt de standaard MCP Streamable HTTP-transport, dus elke MCP-client die HTTP ondersteunt, kan verbinden. De URL is de basis-URL van de applicatie plus `/mcp`, bijv. `http://localhost:5179/mcp`, en de API-sleutel wordt geleverd via de `Authorization: Bearer ma_...`-header.

Voor agents die zijn geconfigureerd via de standaard MCP-client JSON, ziet een vermelding er als volgt uit:

```json
{
  "mcpServers": {
    "mail-archiver": {
      "url": "https://archive.example.com/mcp",
      "headers": {
        "Authorization": "Bearer ma_<your-api-key>"
      }
    }
  }
}
```

## Beveiligingsrichtlijnen voor blootstelling aan het internet {#security-guidance-for-internet-exposure}

De MCP-server is ontworpen zodat, met de standaardinstellingen en de hieronder beschreven hardening, gearchiveerde e-mail het systeem niet kan verlaten zonder een geldige per-gebruiker API-sleutel die expliciet aan een account is uitgegeven. De onderstaande punten zijn **verplichte leesstof voordat u `/mcp` aan het internet blootstelt**.

### Verplicht (blokkeer exploitatie / data-exfiltratie) {#mandatory-block-exploitation-data-exfiltration}

1. **Alleen HTTPS.** Beëindig TLS aan de rand (reverse proxy). Een bearer API-sleutel over gewone HTTP kan worden onderschept en hergebruikt.
2. **Houd `Mcp:Enabled=false` aan, tenzij u het daadwerkelijk gebruikt.** Wanneer uitgeschakeld, geeft `/mcp` `404` terug en is er geen code pad bereikbaar; dit is de veilige standaard en de veilige staat voor implementaties die geen toegang nodig hebben via AI-agents.
3. **Rate limiting wordt afgedwongen op het eindpunt.** Het `"Mcp"`-beleid (`Mcp:RateLimitPerMinute`, standaard `120`) wordt toegepast op het gekoppelde `/mcp`-eindpunt. Het wordt gepartitioneerd door de niet-geheime API-sleutel-prefix (de eerste 11 tekens van de `ma_...`-token) of het client-IP wanneer er geen bearer token aanwezig is. **Verlaag `RateLimitPerMinute`** voor blootstelling aan het internet (bijv. `30`–`60`) — MCP tool calls zijn zwaarder dan REST calls en het eindpunt moet niet met een hoog budget worden achtergelaten wanneer onbetrouwbare clients erbij kunnen.
4. **Reverse-proxy `X-Forwarded-For` moet zorgvuldig worden vertrouwd.** De rate limiter valt terug op `RemoteIpAddress`, wat onder een proxy de proxy-IP is, tenzij `UseForwardedHeaders` de echte client-IP krijgt gevoed. Zorg ervoor dat uw proxy `X-Forwarded-For` correct instelt en dat alleen uw proxy dit kan instellen; anders kan een aanvaller de rate-limit partitie vervalsen.
5. **Plaats `/mcp` niet achter een CDN-cache.** MCP-responses zijn per-request JSON-RPC en mogen nooit worden gecachet — caching zou zowel het protocol breken als het resultaat van de ene gebruiker naar een andere lekken. Markeer `/mcp` als niet-cachebaar aan de rand (`Cache-Control: no-store`).

### API-sleutel hygiëne (blokkeer ongeautoriseerde toegang) {#api-key-hygiene-block-unauthorized-access}

6. **Geef speciale, kortlevende sleutels uit voor MCP-agents.** Een enkele `ma_...` sleutel is geldig voor zowel `/api` als `/mcp`; er is momenteel geen per-protocol scope. Daarom:
   - Maak een **aparte sleutel per agent** aan (hergebruik geen rapportagescript-sleutel voor een externe LLM-agent).
   - Stel altijd een korte `ExpiresAt` in en roteer deze; trek de sleutel onmiddellijk in wanneer de agent wordt uitgefaseerd.
   - Geef de voorkeur aan sleutels die eigendom zijn van een **beperkte (niet-admin) gebruiker** wiens enige toegewezen accounts de accounts zijn die de agent nodig heeft. Een admin-sleutel geeft zicht op *alle* mailaccounts; een beperkte sleutel beperkt de impact bij een incident.
7. **Behandel de API-sleutel als een wachtwoord.** Het is een bearer-credential. Embed het nooit in client-zijde code, log het nooit, en commit het nooit naar een repo. Plaats het in de secret store van de MCP-client en roteer bij een vermoedelijke compromittering.
8. **Controleer op de Logs-pagina.** Elke tool call wordt opgenomen in `AccessLogs` (`Search`, `Open`, `Download`) onder de eigende gebruiker. Controleer periodiek de MCP-activiteit op onverwachte patronen (volume pieken, lezen buiten werktijden, massale downloads).

### Vertrouwensmodel voor geretourneerde data (blokkeer schade aan downstream systemen) {#trust-model-for-returned-data-block-downstream-harm}

9. **E-mailberichten en bijlagen zijn onbetrouwde inhoud**, precies zoals ze arriveerden in de Postbus. Ze kunnen malware, phishing-links of actieve HTML/JavaScript bevatten.
   - `get_email` geeft `htmlBody` terug **ruw en ongesanitiseerd**. Render dit **niet** naar een mens zonder sanitizing (DOMPurify / `HtmlSanitizer` / een sandbox). Het renderen van ruwe gearchiveerde HTML is een stored-XSS vector.
   - `get_attachment` geeft de ruwe bytes terug met de originele `contentType`. Open of voer bijlagen **niet** automatisch uit; behandel het `contentType` veld als onbetrouwbare metadata, niet als een veilige instructie.
   - `get_email_eml` en `get_email_raw` geven het volledige bericht terug inclusief elke bijlage. Dezelfde regels gelden voor elk van de onderdelen.
10. **Laat de agent geen schrijfacties uitvoeren op basis van e-mailinhoud zonder bevestiging.** Een kwaadaardige e-mail kan prompt-injection tekst bevatten gericht op de consumerende LLM. Dwing permissies en bevestiging af in de eigen logica van de agent — de system prompt is geen beveiligingsgrens.

### Aanbevelingen voor defense-in-depth {#defense-in-depth-recommendations}

11. **Beperk `/mcp` op de netwerklaag** indien mogelijk (bijv. staat alleen het IP / VPN-bereik van de agent host toe bij de reverse proxy), naast API-sleutel authenticatie. Dit is de meest effectieve controle voor blootstelling aan het internet.
12. **Verlaag `Mcp:AllowAttachmentDownloads` naar `false`** als uw agents geen bijlage-bytes nodig hebben — exfiltratie van bijlagen is het pad met het hoogste datavolume. Metadata (bestandsnaam, content type, grootte) wordt nog steeds geretourneerd via `get_email`.
13. **Verlaag `Mcp:MaxAttachmentBytes`** naar de kleinste waarde die uw agents daadwerkelijk nodig hebben (standaard `10000000` ≈ 10 MB). Dit begrenst de grootste enkele response die een API-sleutel per request kan ophalen. Hetzelfde geldt voor `Mcp:MaxMessageBytes`, of stel `Mcp:AllowMessageDownloads` in op `false` wanneer agents geen volledige berichten nodig hebben.
14. **Verlaag `Mcp:MaxResults` en `Mcp:DefaultPageSize`** om het grootste zoekresultaat te begrenzen dat een API-sleutel per request kan ophalen (standaard `100` / `20`).
15. **Monitor `AccessLogs` en rate-limit afwijzingen** (`429`) operationeel. Een plotselinge piek vanuit een enkele sleutel-prefix is een signaal om die sleutel in te trekken.
