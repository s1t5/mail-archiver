# MCP Server (Model Context Protocol) {#mcp-server-model-context-protocol}

Mail Archiver wird mit einem optionalen **MCP (Model Context Protocol) Server** ausgeliefert, der die archivierten E-Mails über den Streamable HTTP-Transport für KI-Agenten bereitstellt. Er spiegelt die schreibgeschützte [REST API](API.md) wider: gleiche Daten, gleiches pro Benutzerbasiertes Berechtigungsmodell, gleiche Zugriffsprotollierung — nur verpackt als MCP-Tools anstelle von REST-Endpunkten, sodass ein LLM-Agent diese direkt entdecken und aufrufen kann.

Das Ziel ist es, einem KI-Agenten das Arbeiten mit archivierten E-Mails zu ermöglichen, **ohne jemals Postfach-Anmeldedaten preiszugeben oder mit dem E-Mail-Anbieter zu kommunizieren.** Ein eingeschränkter API-Schlüssel pro Benutzer ist eine Berechtigung, *das Archiv zu nutzen*, nicht eine Anmeldedaten, um *das Postfach zu sein* — er erbt nur die Postfach-Berechtigungen seines Besitzers, kann sofort widerrufen werden, ohne das zugrunde liegende E-Mail-Konto zu berühren, und jeder Aufruf wird im Audit-Protokoll erfasst.

> ⚠️ **Der MCP-Server ist standardmäßig deaktiviert.** Er muss explizit in der Konfiguration aktiviert werden (siehe [Enabling the MCP server](#enabling-the-mcp-server)). Wenn er deaktiviert ist, gibt der `/mcp`-Endpunkt `404 Not Found` zurück.

Der MCP-Server ist für das Archiv **per Design schreibgeschützt**: Er stellt Tools bereit, um Konten aufzulisten, Ordner aufzulisten, Nachrichten zu suchen, eine Nachricht zu lesen und einen Anhang herunterzuladen. Er erstellt, modifiziert oder löscht niemals archivierte Daten. Die einzige Ausnahme ist das optionale Schreib-Tool `create_draft`, das durch `Mcp:AllowDraftCreation` (standardmäßig deaktiviert) geschützt ist und einen neuen Entwurf in einem Live-Postfach-Entwurfsordner speichert, aber niemals etwas versendet.

## Was ein KI-Agent mit dem Mail Archiver MCP tun kann {#what-an-ai-agent-can-do-with-the-mail-archiver-mcp}

Mit einem eingeschränkten API-Key erhält ein Agent das gesamte Archiv als eine Menge von entdeckbaren Tools, ohne Postfach-Passwort, ohne IMAP- oder Graph-Zugriff und ohne benutzerdefinierten Integrationscode. Typische Aufgaben, von Anfang bis Ende:

| Aufgabe | Agenten-Workflow |
| --- | --- |
| Alles finden | `list_accounts` dann `search_emails` nach Volltext, Datumsbereich, Konto, Ordner oder Richtung, dann `get_email` für den vollständigen Inhalt. |
| Fragen zu E-Mails beantworten | Suchen, Treffer lesen und aus den archivierten Text- und HTML-Inhalten zusammenfassen, wobei Absender, Empfänger und Daten als Anhang beigefügt sind. |
| Rechnungen und Erinnerungen verfolgen | Nach Rechnungen, Erinnerungen und Zahlungsbenachrichtigungen scannen, Fälligkeitsdaten und Beträge extrahieren und diese an ein Kalender- oder Task-System übergeben. |
| Termine verfolgen | Nach Terminbestätigungen scannen, Datum und Uhrzeit extrahieren und Kalendereinträge mit Erinnerungen erstellen. |
| Mit Anhängen arbeiten | `get_email` listet Metadaten des Anhangs auf, `get_attachment` gibt die Bytes als base64 zurück, zum Beispiel um eine PDF-Rechnung oder eine Kalendereinladung zu lesen. |
| Forensik und Vertrauensprüfungen | `get_email_eml` baut die Nachricht aus den archivierten Feldern wieder auf, `get_email_raw` gibt das gespeicherte Original exakt so zurück, wie es empfangen wurde, sodass DKIM-, SPF- und ARC-Prüfungen tatsächlich verifizieren. |
| Eine Antwort entwerfen | `list_folders` um den Entwurfs-Ordner zu identifizieren, `get_email` für das Original, dann speichert `create_draft` einen threadbasierten Antwortentwurf im Live-Postfach, damit ein Mensch ihn prüfen und senden kann. Nichts wird automatisch gesendet. |
| Auditieren, was der Agent getan hat | Jeder Aufruf wird mit dem zugehörigen Benutzernamen in das Zugriffsprotokoll geschrieben, sichtbar auf der Logs-Seite neben der REST- und Web-UI-Aktivität. |

Kurz gesagt: Das Archiv bleibt die einzige Quelle der Wahrheit (Single Source of Truth), der Agent liest es über Tools, anstatt das Postfach zu öffnen, und das Einzige, was er jemals zurückschreiben kann, ist ein Entwurf, den ein Mensch noch senden muss.

## Inhaltsverzeichnis {#table-of-contents}

- [Was ein KI-Agent mit dem Mail Archiver MCP tun kann](#what-an-ai-agent-can-do-with-the-mail-archiver-mcp)
- [Aktivieren des MCP-Servers](#enabling-the-mcp-server)
- [Authentifizierung](#authentication)
- [Transport und Endpunkt](#transport-and-endpoint)
- [Tools](#tools)
  - [list_accounts](#list_accounts)
  - [list_folders](#list_folders)
  - [search_emails](#search_emails)
  - [get_email](#get_email)
  - [get_attachment](#get_attachment)
  - [get_email_eml](#get_email_eml)
  - [get_email_raw](#get_email_raw)
  - [create_draft](#create_draft)
- [Rate Limiting](#rate-limiting)
- [Zugriffsprotollierung](#access-logging)
- [Verbinden eines Agenten](#connecting-an-agent)
- [Sicherheitshinweise für die Internetexposition](#security-guidance-for-internet-exposure)

## Aktivieren des MCP-Servers {#enabling-the-mcp-server}

Der MCP-Server wird unter dem Abschnitt `Mcp` von `appsettings.json` (oder den entsprechenden Umgebungsvariablen, z. B. `Mcp__Enabled=true`) konfiguriert:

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

| Einstellung | Standard | Beschreibung |
| --- | --- | --- |
| `Enabled` | `false` | Hauptschalter. Wenn `false`, gibt der `/mcp`-Endpunkt `404` zurück. |
| `AllowAttachmentDownloads` | `true` | Wenn `false`, gibt `get_attachment` einen Fehler anstelle von Anhang-Bytes zurück. Metadaten über Anhänge werden weiterhin von `get_email` zurückgegeben. |
| `DefaultPageSize` | `20` | Seitengröße, die von `search_emails` verwendet wird, wenn der Aufrufer `pageSize` weglässt. |
| `MaxResults` | `100` | Obergrenze für die `search_emails`-Seitengröße; größere Werte werden begrenzt. |
| `MaxAttachmentBytes` | `10000000` | Maximale Anhanggröße (in Bytes), die `get_attachment` inline als base64 zurückgibt; größere Anhänge werden abgelehnt. |
| `AllowMessageDownloads` | `true` | Wenn `false`, geben `get_email_eml` und `get_email_raw` einen Fehler anstelle der Nachricht zurück. Eine vollständige Nachricht enthält ihre Anhänge, daher müssen **sowohl** dieser Schalter als auch `AllowAttachmentDownloads` auf `true` stehen; das Ausschalten eines von beiden deaktiviert beide Tools. |
| `MaxMessageBytes` | `10000000` | Maximale Nachrichtengröße (in Bytes), die `get_email_eml` und `get_email_raw` inline zurückgeben; größere Nachrichten werden abgelehnt. |
| `AllowDraftCreation` | `false` | Hauptschalter für das Write-Tool `create_draft`. Standardmäßig aus: Entwürfe landen in einem Live-Postfach, nicht im Archiv. |
| `MaxDraftBytes` | `10000000` | Obergrenze für den vom `create_draft` akzeptierten Body; größere Bodies werden abgelehnt. |
| `RateLimitPerMinute` | `120` | Festes Zeitfenster-Anfragebudget pro API-Key pro Minute (siehe [Rate limiting](#rate-limiting)). |

## Authentifizierung {#authentication}

Der MCP-Server authentifiziert sich mit den **gleichen pro Benutzer spezifischen API-Schlüsseln wie die REST-API**, die als Bearer-Token gesendet werden:

```
Authorization: Bearer ma_<43 url-safe base64 characters>
```

API-Schlüssel werden in der Web-UI unter **API Keys** erstellt und verwaltet. Ein Schlüssel erbt die exakten Berechtigungen des Benutzers, dem er gehört (ein Admin sieht alle Konten; ein eingeschränkter Benutzer sieht nur seine zugewiesenen Konten). Schlüssel können unabhängig von den zugrunde liegenden Mail-Konten widerrufen werden oder ablaufen. Siehe den [Abschnitt zur REST-API-Authentifizierung](API.md#authentication) für den vollständigen Schlüssel-Lebenszyklus und das Berechtigungsmodell — MCP-Schlüssel sind kein separater Credential-Store.

Wenn der MCP-Server deaktiviert ist oder kein/ein ungültiger Bearer-Token übergeben wird, gibt der Endpunkt jeweils `404` / `401` zurück (er leitet niemals auf die Login-Seite weiter).

## Transport und Endpunkt {#transport-and-endpoint}

Der MCP-Server verwendet den **Streamable HTTP**-Transport und ist unter folgendem Pfad montiert:

```
POST /mcp
```

Er läuft im **stateless**-Modus (eine JSON-RPC-Anfrage pro HTTP-Anfrage), was der empfohlene Modus für Server ist, die keine Server-zu-Client-Anfragen wie Sampling oder Elicitation benötigen. Tools werden über die Standard-MCP-`tools/list`-Anfrage entdeckt und über `tools/call` aufgerufen.

## Tools {#tools}

### list_accounts {#list_accounts}

Listet die Mail-Konten auf, auf die der aktuelle API-Schlüssel zugreifen darf. Gibt `id`, `name`, `emailAddress`, `provider`, `isEnabled` und `lastSync` zurück.

**Parameter:** keine.

**Ergebnis:** Array von Konto-Objekten. Verwenden Sie das zurückgegebene `id` mit `list_folders` und `search_emails`.

### list_folders {#list_folders}

Listet den Ordnerbaum eines einzelnen E-Mail-Kontos mit E-Mail-Anzahlen pro Ordner auf.

**Parameter:**

| Name | Typ | Erforderlich | Beschreibung |
| --- | --- | --- | --- |
| `accountId` | integer | ja | Die E-Mail-Konto-ID (aus `list_accounts`). |

**Ergebnis:** Array von Ordner-Objekten, jedes mit `name`, `fullPath`, `totalCount`,
`level` und rekursivem `children`. Gibt eine leere Liste zurück, wenn das Konto nicht
existiert oder der Schlüssel nicht dafür autorisiert ist.

### search_emails {#search_emails}

Durchsucht archivierte E-Mails nach Volltextabfrage, Datumsbereich, Konto, Ordner und Richtung.

**Parameter:**

| Name | Typ | Erforderlich | Beschreibung |
| --- | --- | --- | --- |
| `q` | string | nein | Volltext-Suchabfrage (Betreff, Textkörper, von/an). |
| `from` | string (ISO-8601) | nein | UTC-Datum/Zeit-Filter für "gesendet am oder nach". |
| `to` | string (ISO-8601) | nein | UTC-Datum/Zeit-Filter für "gesendet am oder vor". |
| `accountId` | integer | nein | Beschränkung auf eine einzige Mail-Konto-ID. |
| `folder` | string | nein | Beschränkung auf einen vollständigen Pfad eines einzelnen Ordners (z. B. `INBOX`). |
| `direction` | string | nein | `incoming` oder `outgoing`. |
| `page` | integer | nein | Seitennummer (beginnend bei 1, Standard `1`). |
| `pageSize` | integer | nein | Seitengröße; begrenzt auf `[1, MaxResults]`. `0` verwendet `DefaultPageSize`. |
| `sortBy` | string | nein | `sentdate` (Standard), `receiveddate`, `subject`, `from`, `to`. |
| `sortOrder` | string | nein | `asc` oder `desc` (Standard `desc`). |

**Ergebnis:** ein paginiertes Objekt mit `items` (Array von E-Mail-Zusammenfassungen), `page`, `pageSize`, `totalItems`, `totalPages`. Jede Zusammenfassung enthält `id`, `accountId`, `subject`, `from`, `to`, `sentDate`, `isOutgoing`, `hasAttachments` und `folderName`. Übergeben Sie eine zurückgegebene `id` an `get_email`, um den vollständigen Textkörper und die Anhangliste zu erhalten.

### get_email {#get_email}

Ruft den vollständigen Inhalt einer einzelnen archivierten E-Mail ab.

**Parameter:**

| Name | Typ | Erforderlich | Beschreibung |
| --- | --- | --- | --- |
| `id` | integer | ja | Die archivierte E-Mail-ID (aus `search_emails`). |

**Ergebnis:** ein einzelnes E-Mail-Objekt mit allen Zusammenfassungsfeldern plus `cc`, `bcc`,
`receivedDate`, `messageId`, `textBody`, `htmlBody` und `attachments` (Array von
`{ id, fileName, contentType, size }`) und `hasRawMessage` (ob
`get_email_raw` das Original zurückgeben kann). Gibt `null` zurück, wenn die E-Mail nicht
existiert oder der Schlüssel für das Konto nicht autorisiert ist.

### get_attachment {#get_attachment}

Lädt einen einzelnen E-Mail-Anhang als Base64-Blob herunter.

**Parameter:**

| Name | Typ | Erforderlich | Beschreibung |
| --- | --- | --- | --- |
| `id` | integer | ja | Die ID der archivierten E-Mail, zu der der Anhang gehört. |
| `attachmentId` | integer | ja | Die Anhang-ID (aus `get_email`'s `attachments`). |

**Ergebnis:** ein Objekt mit `id`, `emailId`, `fileName`, `contentType`, `size`
und `base64Data` (die rohen Anhang-Bytes, base64-kodiert). Das Tool gibt einen
Fehler zurück, wenn `Mcp:AllowAttachmentDownloads=false`, wenn der Anhang
`Mcp:MaxAttachmentBytes` überschreitet oder wenn der Schlüssel nicht für das Konto der E-Mail
autorisiert ist.

### get_email_eml {#get_email_eml}

Gibt eine E-Mail als vollständige RFC 5322-Nachricht (`.eml`) zurück, die aus den archivierten Feldern neu aufgebaut wurde: den gespeicherten Headern (`Received`, `Authentication-Results`, `X-Spam-*`, …), Bodies und Anhängen. Funktioniert für jede archivierte E-Mail, aber das Ergebnis ist nicht byte-identisch mit dem Empfangenen, daher werden DKIM-Signaturen nicht verifiziert werden können — verwenden Sie [`get_email_raw`](#get_email_raw) dafür. Spiegelt `GET /api/v1/emails/{id}/eml`.

**Parameter:**

| Name | Typ | Erforderlich | Beschreibung |
| --- | --- | --- | --- |
| `id` | integer | ja | Die ID der archivierten E-Mail (aus `search_emails`). |

**Ergebnis:** ein Objekt mit `emailId`, `kind` (`eml`), `source` (`null`), `sha256`, `size`, `encoding` und `content`. `content` ist der Nachrichtentext, wenn `encoding` `utf-8` ist, und die Nachricht base64-kodiert, wenn `encoding` `base64` ist (Nachrichten, die nicht gültiges UTF-8 sind, sodass kein Byte verändert wird). Das Tool gibt einen Fehler zurück, wenn `Mcp:AllowMessageDownloads=false`, wenn die Nachricht `Mcp:MaxMessageBytes` überschreitet oder wenn der Schlüssel nicht für das Konto der E-Mail autorisiert ist.

### get_email_raw {#get_email_raw}

Gibt die ursprüngliche Nachricht exakt so zurück, wie sie empfangen wurde, zur Spam-Analyse, zu DKIM/SPF/ARC-Prüfungen oder zur Forensik. Nur verfügbar, wenn das Original zum Zeitpunkt der Archivierung gespeichert wurde (`RawMessages:Enabled`, siehe [Original Message Storage Settings](Setup.md#-original-message-storage-settings)); `get_email` meldet es als `hasRawMessage`. Spiegelt `GET /api/v1/emails/{id}/raw`.

**Parameter:**

| Name | Typ | Erforderlich | Beschreibung |
| --- | --- | --- | --- |
| `id` | integer | ja | Die archivierte E-Mail-ID (aus `search_emails`). |

**Ergebnis:** dasselbe Objekt wie `get_email_eml` mit `kind` `raw`, wobei `source` so gesetzt ist, wie das Original erfasst wurde (`imap`, `graph`, `eml-file` — exakte Kopien — oder `serialized`, vom Parser neu geschrieben mit auf CRLF normalisierten Zeilenendungen) und `sha256` der zum Zeitpunkt der Archivierung aufgezeichnete Prüfsummenwert. Gibt dieselben Fehler wie `get_email_eml` zurück, sowie einen Fehler, wenn für die E-Mail kein Original gespeichert ist.

Die Bytes werden von dort gelesen, wo sie gespeichert wurden — der Datenbank oder einer Datei, abhängig von `RawMessages:Storage` zum Zeitpunkt der Archivierung (siehe [Storage backend](RawMessages.md#storage-backend)). Mit `RawMessages:FileSystem:VerifyChecksumOnRead` (Standard `true`) wird die Datei vor der Rückgabe erneut gehasht; eine Nachricht, deren Inhalt nicht mehr mit der aufgezeichneten Prüfsumme übereinstimmt, wird mit einem Fehler abgelehnt, anstatt zurückgegeben zu werden.

### create_draft {#create_draft}

Erstellt eine Entwurfsnachricht im Entwurfsordner eines aktiven Postfachs. Dies ist das einzige Schreibwerkzeug. Es versendet niemals E-Mails: Der Entwurf wartet im Postfach darauf, dass ein Mensch ihn überprüft, bearbeitet und versendet.

Workflow für einen Agenten, der auf eine archivierte Mail antwortet:

1. Rufe `list_accounts` auf, um das Konto zu finden.
2. Rufe `list_folders` für dieses Konto auf und wähle den als Entwürfe markierten Ordner (bekannter Entwurfsordner, IMAP special-use `\Drafts`, oder ein Name wie `Drafts` / `Entwürfe`). Wähle niemals `INBOX` oder einen gesendeten Ordner.
3. Rufe `get_email` für die ursprüngliche Mail auf.
4. Verfasse die Antwort und rufe `create_draft` mit dem gewählten Entwurfsordner auf.

Der Server validiert den vorgeschlagenen Ordner erneut gegen die Liste der aktiven Ordner und lehnt Nicht-Entwurfsordner mit der Kandidatenliste ab. Bei `originalEmailId` ist das Betreff-Feld standardmäßig `Re: <original subject>` und `In-Reply-To` / `References` verweist auf das Original. Der Entwurf wird mit dem Draft-Flag auf IMAP (`AppendAsync` mit `MessageFlags.Draft`) angehängt und mit `IsDraft=true` auf Microsoft Graph erstellt. Der Entwurfsordner wird nie automatisch erstellt; wenn keiner existiert, gibt der Aufruf einen Fehler mit den Kandidaten zurück. Entwürfe, die auf diese Weise erstellt wurden, können beim nächsten Abgleich wieder in das Archiv synchronisiert werden, sofern der Ordner nicht ausgeschlossen ist.

**Parameter:**

| Name | Typ | Erforderlich | Beschreibung |
| --- | --- | --- | --- |
| `accountId` | integer | ja | Mail-Konto-ID von `list_accounts`. |
| `draftFolder` | string | ja | Vollständiger Pfad des Entwurfsordners, wie von `list_folders` zurückgegeben. |
| `to` | string | ja | Empfängeradressen, kommagetrennt. |
| `cc` | string | nein | CC-Empfängeradressen, kommagetrennt. |
| `subject` | string | nein | Standardmäßig `Re: <original subject>`, wenn `originalEmailId` angegeben ist. |
| `body` | string | ja | Entwurfs-Body, bis zu `Mcp:MaxDraftBytes`. |
| `bodyIsHtml` | boolean | nein | `true`, wenn `body` HTML ist, Standard `false`. |
| `originalEmailId` | integer | nein | Archivierte E-Mail-ID von `get_email`, um darauf zu antworten. |

**Ergebnis:** `{ success, provider, accountId, draftFolder, messageId, error, candidates }`.
`candidates` listet die erkannten Entwurfsordner auf, wenn der vorgeschlagene Ordner abgelehnt wurde oder keiner gefunden wurde. Der Erfolg wird auf der **Logs**-Seite als `DraftCreated` protokolliert. Gesteuert durch `Mcp:AllowDraftCreation` (Standard `false`); der Kontozugriff unterliegt derselben pro Benutzer gestuften Einschränkung wie die Lesewerkzeuge. IMPORT-Konten und Anhänge werden nicht unterstützt.

## Ratenbegrenzung {#rate-limiting}

Der MCP-Server hat eine eigene Fixed-Window-Rate-Limit-Policy (`"Mcp"`), die nach dem nicht-geheimen API-Key-Präfix (die ersten 11 Zeichen des `ma_...`-Tokens) partitioniert ist und auf die Client-IP zurückgreift, wenn kein Bearer-Token vorhanden ist. Das Budget wird über `Mcp:RateLimitPerMinute` (Standard `120` pro Minute) konfiguriert. Wenn das Limit überschritten wird, gibt der Endpunkt `429 Too Many Requests` mit einem `Retry-After`-Header zurück. Dies ist unabhängig von der Rate-Limit-Policy der REST-API.

## Zugriffsprotokollierung {#access-logging}

Jeder Tool-Aufruf wird über das gleiche `IAccessLogService` wie die REST API protokolliert,
zusammen mit dem Besitzer-Benutzernamen und dem entsprechenden Zugriffstyp (`Search`, `Open`,
`Download`). Die MCP-Aktivität ist daher auf der Seite **Logs** neben der REST API und der Web-UI-Aktivität sichtbar, für ein einzelnes Audit-Protokoll.

## Verbindung eines Agenten {#connecting-an-agent}

Der MCP-Server nutzt den standardmäßigen MCP Streamable HTTP-Transport, sodass jeder MCP-Client, der HTTP unterstützt, eine Verbindung herstellen kann. Die URL ist die Basis-URL der Anwendung plus `/mcp`, z. B. `http://localhost:5179/mcp`, und der API-Schlüssel wird über den `Authorization: Bearer ma_...`-Header bereitgestellt.

Für über den standardmäßigen MCP-Client-JSON konfigurierte Agenten sieht ein Eintrag wie folgt aus:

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

## Sicherheitsrichtlinien für die Internetexposition {#security-guidance-for-internet-exposure}

Der MCP-Server ist so konzipiert, dass mit den Standardeinstellungen und der unten beschriebenen Härtung archivierte E-Mails das System nicht verlassen können, ohne dass ein gültiger, pro Benutzer ausgestellter API-Key vorliegt, der explizit einem Konto zugewiesen wurde. Die folgenden Punkte sind **obligatorische Lektüre, bevor `/mcp` dem Internet ausgesetzt wird**.

### Obligatorisch (Blockierung von Exploitation / Datenexfiltration) {#mandatory-block-exploitation-data-exfiltration}

1. **Nur HTTPS.** Terminieren Sie TLS am Edge (Reverse Proxy). Ein Bearer-API-Key über unverschlüsseltes HTTP kann abgefangen und wiederverwendet werden.
2. **Behalten Sie `Mcp:Enabled=false` bei, es sei denn, Sie verwenden es tatsächlich.** Wenn es deaktiviert ist, gibt `/mcp` `404` zurück und kein Code-Pfad ist erreichbar; dies ist der sichere Standard und der sichere Zustand für Bereitstellungen, die keinen Zugriff durch KI-Agenten benötigen.
3. **Rate Limiting wird am Endpunkt erzwungen.** Die `"Mcp"`-Richtlinie (`Mcp:RateLimitPerMinute`, Standard `120`) wird auf den gemappten `/mcp`-Endpunkt angewendet. Sie ist nach dem nicht-geheimen API-Key-Präfix (die ersten 11 Zeichen des `ma_...`-Tokens) oder der Client-IP partitioniert, wenn kein Bearer-Token vorhanden ist. **Stellen Sie `RateLimitPerMinute` herunter** für die Internetexposition (z. B. `30`–`60`) — MCP-Tool-Aufrufe sind schwerfälliger als REST-Aufrufe, und der Endpunkt sollte nicht mit einem hohen Budget belassen werden, wenn nicht vertrauenswürdige Clients ihn erreichen können.
4. **Reverse-Proxy `X-Forwarded-For` muss sorgfältig geprüft werden.** Der Rate-Limiter fällt auf `RemoteIpAddress` zurück, was unter einem Proxy die Proxy-IP ist, es sei denn, `UseForwardedHeaders` erhält die echte Client-IP. Stellen Sie sicher, dass Ihr Proxy `X-Forwarded-For` korrekt setzt und dass nur Ihr Proxy dies tun kann; andernfalls kann ein Angreifer die Rate-Limit-Partition fälschen.
5. **Platzieren Sie `/mcp` nicht hinter einem CDN-Cache.** MCP-Antworten sind pro Anfrage JSON-RPC und dürfen niemals zwischengespeichert werden — Caching würde sowohl das Protokoll unterbrechen als auch das Ergebnis eines Benutzers an einen anderen durchsickern lassen. Markieren Sie `/mcp` am Edge als nicht cachebar (`Cache-Control: no-store`).

### API-Key-Hygiene (Blockierung unbefugten Zugriffs) {#api-key-hygiene-block-unauthorized-access}

6. **Stellen Sie dedizierte, kurzlebige Keys für MCP-Agenten aus.** Ein einzelner `ma_...`-Key ist sowohl für `/api` als auch für `/mcp` gültig; es gibt heute keine protokollspezifische Scope-Trennung. Daher:
   - Erstellen Sie einen **separaten Key pro Agent** (verwenden Sie keinen Key eines Reporting-Skripts für einen externen LLM-Agenten).
   - Setzen Sie immer ein kurzes `ExpiresAt` und rotieren Sie es; widerrufen Sie ihn sofort, wenn der Agent außer Betrieb genommen wird.
   - Bevorzugen Sie Keys, die einem **eingeschränkten (Nicht-Admin) Benutzer** gehören, dessen einzige zugewiesenen Konten diejenigen sind, die der Agent benötigt. Ein Admin-Key gewährt Sichtbarkeit auf *alle* E-Mail-Konten; ein eingeschränkter Key begrenzt den Schadensradius.
7. **Behandeln Sie den API-Key wie ein Passwort.** Er ist eine Bearer-Credential. Betten Sie ihn niemals in clientseitigen Code ein, protokollieren Sie ihn niemals und committen Sie ihn niemals in ein Repo. Speichern Sie ihn im Secret Store des MCP-Clients und rotieren Sie ihn bei Verdacht auf Kompromittierung.
8. **Audit auf der Logs-Seite.** Jeder Tool-Aufruf wird in `AccessLogs` (`Search`, `Open`, `Download`) unter dem Besitzer-Benutzer aufgezeichnet. Überprüfen Sie regelmäßig die MCP-Aktivität auf unerwartete Muster (Volumenspitzen, Lesezugriffe außerhalb der Geschäftszeiten, Massen-Downloads).

### Vertrauensmodell für zurückgegebene Daten (Blockierung von Folgeschäden) {#trust-model-for-returned-data-block-downstream-harm}

9. **E-Mail-Bodies und Anhänge sind nicht vertrauenswürdige Inhalte**, genau wie sie waren, als sie im Postfach ankamen. Sie können Malware, Phishing-Links oder aktives HTML/JavaScript enthalten.
   - `get_email` gibt `htmlBody` **roh und unsanitized** zurück. Rendern Sie es **nicht** für einen Menschen ohne Bereinigung (DOMPurify / `HtmlSanitizer` / eine Sandbox). Das Rendern von rohem archiviertem HTML ist ein Stored-XSS-Vektor.
   - `get_attachment` gibt die Rohbytes mit dem ursprünglichen `contentType` zurück. Öffnen oder führen Sie Anhänge **nicht** automatisch aus; behandeln Sie das `contentType`-Feld als nicht vertrauenswürdige Metadaten, nicht als sichere Anweisung.
   - `get_email_eml` und `get_email_raw` geben die vollständige Nachricht inklusive jedes Anhangs zurück. Dieselben Regeln gelten für jeden ihrer Teile.
10. **Lassen Sie den Agenten keine Schreibaktionen basierend auf E-Mail-Inhalten ohne Bestätigung durchführen.** Eine bösartige E-Mail kann Prompt-Injection-Text enthalten, der auf das konsumierende LLM abzielt. Erzwingen Sie Berechtigungen und Bestätigungen in der eigenen Logik des Agenten — der System-Prompt ist keine Sicherheitsgrenze.

### Defense-in-Depth-Empfehlungen {#defense-in-depth-recommendations}

11. **Beschränken Sie `/mcp` auf der Netzwerkschicht**, sofern möglich (z. B. nur die IP / den VPN-Bereich des Agent-Hosts am Reverse Proxy zulassen), zusätzlich zur API-Key-Authentifizierung. Dies ist die effektivste Einzelmaßnahme für die Internetexposition.
12. **Senken Sie `Mcp:AllowAttachmentDownloads` auf `false`**, wenn Ihre Agenten keine Anhang-Bytes benötigen — die Exfiltration von Anhängen ist der datenintensivste Pfad. Metadaten (Dateiname, Content-Type, Größe) werden weiterhin über `get_email` zurückgegeben.
13. **Senken Sie `Mcp:MaxAttachmentBytes`** auf den kleinsten Wert, den Ihre Agenten tatsächlich benötigen (Standard `10000000` ≈ 10 MB). Dies begrenzt die größte einzelne Antwort, die ein API-Key pro Anfrage abrufen kann. Dasselbe gilt für `Mcp:MaxMessageBytes`, oder setzen Sie `Mcp:AllowMessageDownloads` auf `false`, wenn Agenten keine vollständigen Nachrichten benötigen.
14. **Senken Sie `Mcp:MaxResults` und `Mcp:DefaultPageSize`**, um das größte Suchergebnis zu begrenzen, das ein API-Key pro Anfrage abrufen kann (Standard `100` / `20`).
15. **Überwachen Sie `AccessLogs` und Rate-Limit-Ablehnungen** (`429`) im Betrieb. Ein plötzlicher Anstieg bei einem einzelnen Key-Präfix ist ein Signal, diesen Key zu widerrufen.
