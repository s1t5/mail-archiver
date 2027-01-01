# 🛠️ Mail Archiver Setup Guide {#mail-archiver-setup-guide}

[← Zurück zum Dokumentationsindex](index.md)

## 📋 Übersicht {#overview}

Dieser Leitfaden bietet detaillierte Anweisungen zur Einrichtung der Mail Archiver Anwendung unter Verwendung von Docker Compose.

## 🛠️ Voraussetzungen {#prerequisites}

- [Docker](https://www.docker.com/products/docker-desktop)
- [Docker Compose](https://docs.docker.com/compose/install/)

## 🚀 Installationsschritte {#installation-steps}

1. Installieren Sie die Voraussetzungen auf Ihrem System.

2. Erstellen Sie eine `docker-compose.yml`-Datei mit dem folgenden Inhalt:

```yaml
services:
  mailarchive-app:
    image: s1t5/mailarchiver:latest
    restart: always
    environment:
      # Database Connection
      - ConnectionStrings__DefaultConnection=Host=postgres;Database=MailArchiver;Username=mailuser;Password=masterkey;

      # Authentication Settings
      - Authentication__Username=admin
      - Authentication__Password=secure123!
      - Authentication__SessionTimeoutMinutes=60
      - Authentication__CookieName=MailArchiverAuth
      - Authentication__CookieSameSite=Lax

      # REST API Settings (read-only, disabled by default)
      - Api__Enabled=false
      - Api__AllowAttachmentDownloads=true
      - Api__AllowMessageDownloads=true
      - Api__EnableSwaggerUi=true
      - Api__DefaultPageSize=20
      - Api__MaxPageSize=100
      - Api__RateLimitPerMinute=120

      # MCP Server Settings (Model Context Protocol for AI agents, disabled by default; create_draft is the only write tool)
      - Mcp__Enabled=false
      - Mcp__AllowAttachmentDownloads=true
      - Mcp__DefaultPageSize=20
      - Mcp__MaxResults=100
      - Mcp__MaxAttachmentBytes=10000000
      - Mcp__AllowMessageDownloads=true
      - Mcp__MaxMessageBytes=10000000
      - Mcp__AllowDraftCreation=false
      - Mcp__MaxDraftBytes=10000000
      - Mcp__RateLimitPerMinute=120

      # MailSync Settings
      - MailSync__IntervalMinutes=15
      - MailSync__TimeoutMinutes=0
      - MailSync__ConnectionTimeoutSeconds=180
      - MailSync__CommandTimeoutSeconds=300
      - MailSync__AlwaysForceFullSync=false
      - MailSync__IgnoreSelfSignedCert=false
      - MailSync__MaxConcurrentSyncs=1
      - MailSync__InterAccountDelaySeconds=0
      - MailSync__MaxIssuesPerKind=20
      - MailSync__FullSyncIntervalHours=24
      - MailSync__ExcludeSubfolders=false
      - MailSync__GlobalExcludedFolders__0=Calendar
      - MailSync__GlobalExcludedFolders__1=Contacts

      # Original Message Storage (complete .eml per email, disabled by default)
      - RawMessages__Enabled=false
      - RawMessages__Storage=postgres
      - RawMessages__MaxMessageSizeMb=50
      - RawMessages__IncludeGraph=true
      - RawMessages__FileSystem__BasePath=RawMessages
      - RawMessages__FileSystem__ShardDepth=2
      - RawMessages__FileSystem__VerifyChecksumOnRead=true
      - RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds=300
      - RawMessages__IntegrityCheck__Enabled=false
      - RawMessages__IntegrityCheck__IntervalHours=168

      # BatchRestore Settings
      - BatchRestore__AsyncThreshold=50
      - BatchRestore__MaxSyncEmails=150
      - BatchRestore__MaxAsyncEmails=50000
      - BatchRestore__SessionTimeoutMinutes=30
      - BatchRestore__DefaultBatchSize=50

      # Tenant Management Settings
      - TenantManagement__MaxSelectedMailboxes=1000

      # Mailcow Settings
      - Mailcow__MaxSelectedMailboxes=1000

      # BatchOperation Settings
      - BatchOperation__BatchSize=50
      - BatchOperation__PauseBetweenEmailsMs=50
      - BatchOperation__PauseBetweenBatchesMs=250

      # Bandwidth Tracking Settings (for IMAP rate limit handling)
      - BandwidthTracking__Enabled=false
      - BandwidthTracking__DailyLimitMb=25000
      - BandwidthTracking__WarningThresholdPercent=80
      - BandwidthTracking__PauseHoursOnLimit=24
      - BandwidthTracking__TrackUploadBytes=false

      # Selection Settings
      - Selection__MaxSelectableEmails=250

      # View Settings (Privacy & Display)
      - View__DefaultToPlainText=true
      - View__BlockExternalResources=false

      # Dashboard Settings (statistics cache, counter parts, chart periods)
      - Dashboard__CacheSeconds=60
      - Dashboard__RefreshIntervalMinutes=15
      - Dashboard__ShowDirectionSplits=true
      - Dashboard__SelectablePeriods=true

      # Jobs Settings (background jobs page)
      - Jobs__RefreshSeconds=30

      # Npgsql Settings
      - Npgsql__CommandTimeout=900

      # Upload Settings for MBox and EML files
      - Upload__MaxFileSizeGB=10
      - Upload__KeepAliveTimeoutHours=4
      - Upload__RequestHeadersTimeoutHours=2

      # Local Import Settings (for CLI imports from mounted volumes)
      - LocalImport__AllowedPaths__0=/data/import

      # CSV Import Settings (for bulk IMAP account import)
      - CsvImport__MaxRows=5000
      - CsvImport__MaxFileSizeBytes=10000000

      # Deletion Policy Settings (Optional - controls whether email deletion is allowed)
      - DeletionPolicy__DeletionAllowed=true
      - DeletionPolicy__RequireReason=false

      # TimeZone Settings
      - TimeZone__DisplayTimeZoneId=Etc/UCT

      # Database Maintenance Settings (Optional)
      - DatabaseMaintenance__Enabled=false
      - DatabaseMaintenance__DailyExecutionTime=02:00
      - DatabaseMaintenance__TimeoutMinutes=30

      # Attachment Deduplication Settings (Optional - feature is always on)
      - AttachmentDeduplication__BatchSize=200
      - AttachmentDeduplication__DelayBetweenBatchesMs=0
      - AttachmentDeduplication__StartupDelaySeconds=20
      - AttachmentDeduplication__OrphanCleanupIntervalHours=12
      - AttachmentDeduplication__CommandTimeoutSeconds=300

      # Account Storage Settings (Optional - per-account storage display)
      - AccountStorage__Enabled=true
      - AccountStorage__DailyExecutionTime=02:30
      - AccountStorage__BackfillDelayMs=5000
      - AccountStorage__RefreshBatchDelayMs=1000
      - AccountStorage__CommandTimeoutSeconds=300

      # ReleaseNotes Settings (Version Update Splash Screen)
      - ReleaseNotes__Enabled=true
      - ReleaseNotes__UpdateHintEnabled=true
      - ReleaseNotes__UpdateCheckIntervalHours=6
      - ReleaseNotes__RequestTimeoutSeconds=10

      # Logging Settings (Optional - defaults to Information level)
      - Logging__LogLevel__Default=Information
      - Logging__LogLevel__Microsoft_AspNetCore=Warning
      - Logging__LogLevel__Microsoft_EntityFrameworkCore_Database_Command=Warning

      # Security Settings
      - AllowedHosts=mailarchiver.example.com;www.mailarchiver.example.com

      # OIDC Configuration (see OIDC_Implementation.md for detailed setup)
      - OAuth__Enabled=true
      - OAuth__Authority=https://example.com
      - OAuth__ClientId=YOUR-CLIENT-ID
      - OAuth__ClientSecret=YOUR-CLIENT-SECRET
      - OAuth__DisplayName=PocketID SSO
      - OAuth__ClientScopes__0=openid
      - OAuth__ClientScopes__1=profile
      - OAuth__ClientScopes__2=email
      - OAuth__DisablePasswordLogin=false
      - OAuth__AutoRedirect=false
      - OAuth__AutoApproveUsers=false
      - OAuth__AdminEmails__0=admin@example.com
    ports:
      - "5000:5000"
    networks:
      - postgres
    volumes:
      # Uncomment the following line to mount a directory for local file imports
      # (also configure LocalImport__AllowedPaths__0=/data/import in environment variables)
      # - /path/to/your/mbox/files:/data/import
      - ./data-protection-keys:/app/DataProtection-Keys
      # Only with RawMessages__Storage=filesystem: keep the original messages outside the
      # container, otherwise they are lost when the container is recreated.
      # - ./raw-messages:/app/RawMessages
    depends_on:
      postgres:
        condition: service_healthy

  postgres:
    image: postgres:17-alpine
    restart: always
    environment:
      POSTGRES_DB: MailArchiver
      POSTGRES_USER: mailuser
      POSTGRES_PASSWORD: masterkey
    volumes:
      - ./postgres-data:/var/lib/postgresql/data
    networks:
      - postgres
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U mailuser -d MailArchiver"]
      interval: 10s
      timeout: 5s
      retries: 5
      start_period: 10s

networks:
  postgres:
```

3. Bearbeiten Sie die Datenbankkonfiguration in der `docker-compose.yml` und legen Sie ein sicheres Passwort in der Variable `POSTGRES_PASSWORD` und der `ConnectionString` fest.

4. Wenn Sie eine Authentifizierung verwenden möchten (was dringend empfohlen wird), definieren Sie eine `Authentication__Username` und `Authentication__Password`, die für den Admin-Benutzer verwendet wird.

5. Passen Sie die Umgebungsvariable `TimeZone__DisplayTimeZoneId` an Ihre bevorzugte Zeitzone an (Standard ist "Etc/UCT"). Sie können jeden IANA-Zeitzonenbezeichner verwenden (z. B. "Europe/Berlin", "Asia/Tokyo").

6. Konfigurieren Sie optional die Umgebungsvariablen `Logging__LogLevel`, um die Detailgenauigkeit der Anwendungsprotokolle zu steuern. Weitere Informationen zu den verfügbaren Optionen finden Sie im Abschnitt "Logging Settings" unten.

7. Konfigurieren Sie einen Reverse Proxy Ihrer Wahl mit https und Authentifizierung, um den Zugriff auf die Anwendung abzusichern.

> ⚠️ **Achtung**: Die Anwendung selbst bietet keinen verschlüsselten Zugriff über https! Dies muss über einen Reverse Proxy eingerichtet werden!

8. Erster Start der Container:
```bash
docker compose up -d
```

9. Container neu starten:
```bash
docker compose restart
```

10. Zugriff auf die Anwendung

11. Melden Sie sich mit Ihren definierten Zugangsdaten an und fügen Sie Ihr erstes E-Mail-Konto hinzu:
   - Navigieren Sie zum Abschnitt "Email Accounts"
   - Klicken Sie auf "New Account"
   - Geben Sie Ihre Serverdetails und Zugangsdaten ein
   - Speichern und mit der Archivierung beginnen!
   - Wenn Sie möchten, erstellen Sie weitere Benutzer und weisen Sie Konten zu.

## 📚 Erklärungen zu Umgebungsvariablen {#environment-variable-explanations}

### 🗄️ Datenbankverbindung {#database-connection}
- `ConnectionStrings__DefaultConnection`: Der Verbindungsstring zur PostgreSQL-Datenbank. Ändern Sie die Werte für `Host`, `Database`, `Username` und `Password` nach Bedarf.

### 🔐 Authentifizierungseinstellungen {#authentication-settings}
- `Authentication__Username`: Der Benutzername für das Admin-Konto.
- `Authentication__Password`: Das Passwort für das Admin-Konto.
- `Authentication__SessionTimeoutMinutes`: Das Sitzungs-Timeout in Minuten. Dies gilt für das nicht-persistente Login-Cookie; Benutzer, die im Login-Formular **Remember Me** auswählen, erhalten stattdessen ein persistentes Cookie, das für fest 7 Tage gültig ist. Siehe [User Management → Remember Me](UserManagement.md#staying-signed-in-the-remember-me-checkbox).
- `Authentication__CookieName`: Der Name des Authentifizierungs-Cookies.
- `Authentication__CookieSameSite`: Konfiguriert das SameSite-Attribut für Authentifizierungs-, Sitzungs- und CSRF-Schutz-Cookies. Gültige Werte sind:
  - `Strict` (Standard): Maximale Sicherheit. Cookies werden nur bei Same-Site-Anfragen gesendet. Dies kann Probleme verursachen, wenn man von externen Links zur Anwendung navigiert (z. B. durch Klicken auf einen Link von einer anderen Website), da die bestehende Sitzung nicht erkannt wird.
  - `Lax`: Empfohlen bei der Verwendung eines Reverse Proxy. Cookies werden bei Top-Level-Navigationen und Same-Site-Anfragen gesendet, sodass Benutzer externen Links zur Anwendung folgen können, während der CSRF-Schutz für POST-Anfragen erhalten bleibt.
  - `None`: Cookies werden mit allen Anfragen gesendet. Erfordert HTTPS und das `Secure`-Attribut. Verwenden Sie dies nur, wenn Sie spezifische Cross-Site-Anforderungen haben und die Sicherheitsimplikationen verstehen.

### 🔌 REST API Einstellungen {#rest-api-settings}

Die optionale schreibgeschützte REST API ist **standardmäßig deaktiviert**. Siehe den [REST API guide](API.md) für die vollständige Referenz.
- `Api__Enabled`: Hauptschalter für die schreibgeschützte REST API (Standard `false`). Wenn `false`, geben alle `/api/*`-Routen `404` zurück.
- `Api__AllowAttachmentDownloads`: Erlaubt das Herunterladen von Anhang-Bytes über die API (Standard `true`). Wenn `false`, gibt der Anhang-Endpunkt `403` zurück.
- `Api__AllowMessageDownloads`: Erlaubt das Herunterladen vollständiger Nachrichten über die API, sowohl der neu aufgebauten `/eml` als auch der ursprünglichen `/raw` (Standard `true`). Wenn `false`, geben beide Endpunkte `403` zurück. Eine vollständige Nachricht enthält ihre Anhänge, daher müssen **sowohl** dieser Schalter als auch `Api__AllowAttachmentDownloads` auf `true` stehen; das Deaktivieren eines der beiden deaktiviert beide Endpunkte.
- `Api__EnableSwaggerUi`: Stellt die Swagger UI unter `/apidocs` und das OpenAPI-Dokument unter `/apidocs/spec/v1.json` bereit (Standard `true`). Beides erfordert eine angemeldete Browser-Sitzung.
- `Api__DefaultPageSize`: Standardmäßige Seitengröße für List-Endpunkte, wenn nicht spezifiziert (Standard `20`).
- `Api__MaxPageSize`: Maximal zulässige Seitengröße; größere Anfragen werden begrenzt (Standard `100`).
- `Api__RateLimitPerMinute`: Festes Zeitfenster-Budget pro API-Schlüssel pro Minute (Standard `120`).

### 🤖 MCP Server Einstellungen {#mcp-server-settings}

Der optionale MCP (Model Context Protocol) Server stellt KI-Agenten denselben E-Mail-Zugriff wie die REST API über den Streamable HTTP Transport zur Verfügung. Er ist **standardmäßig deaktiviert**. Alle Tools sind schreibgeschützt, mit Ausnahme des optionalen `create_draft` Schreib-Tools, das durch `Mcp__AllowDraftCreation` begrenzt wird und niemals E-Mails versendet. Weitere Informationen finden Sie im [MCP Guide](MCP.md). MCP verwendet exakt dieselben API-Keys wie die REST API (`ma_...` Bearer-Token) und dieselbe pro Benutzer angewendete Konto-Zugriffsbeschränkung.
- `Mcp__Enabled`: Hauptschalter für den MCP Server (Standard `false`). Wenn `false`, gibt der `/mcp` Endpunkt `404` zurück.
- `Mcp__AllowAttachmentDownloads`: Erlaubt dem `get_attachment` Tool, Anhang-Bytes zurückzugeben (Standard `true`). Wenn `false`, gibt das Tool einen Fehler zurück.
- `Mcp__DefaultPageSize`: Standardmäßige Seitengröße, die von `search_emails` verwendet wird, wenn der Aufrufer `pageSize` weglässt (Standard `20`).
- `Mcp__MaxResults`: Obergrenze für die Seitengröße von `search_emails`; größere Werte werden begrenzt (Standard `100`).
- `Mcp__MaxAttachmentBytes`: Maximale Anhanggröße (in Bytes), die das `get_attachment` Tool inline als base64 zurückgibt; größere Anhänge werden abgelehnt (Standard `10000000` ≈ 10 MB).
- `Mcp__AllowMessageDownloads`: Erlaubt den `get_email_eml` und `get_email_raw` Tools, vollständige Nachrichten zurückzugeben (Standard `true`). Wenn `false`, geben die Tools einen Fehler zurück. Eine vollständige Nachricht enthält ihre Anhänge, daher müssen **sowohl** dieser Schalter als auch `Mcp__AllowAttachmentDownloads` auf `true` stehen; das Deaktivieren eines der beiden deaktiviert beide Tools.
- `Mcp__MaxMessageBytes`: Maximale Nachrichtengröße (in Bytes), die die `get_email_eml` und `get_email_raw` Tools inline zurückgeben; größere Nachrichten werden abgelehnt (Standard `10000000` ≈ 10 MB).
- `Mcp__AllowDraftCreation`: Hauptschalter für das Schreib-Tool `create_draft` (Standard `false`). Wenn `false`, gibt das Tool einen Fehler zurück. Entwürfe landen im Live-Postfach-Ordner für Entwürfe und es wird niemals etwas versendet.
- `Mcp__MaxDraftBytes`: Obergrenze für den Entwurfs-Body, der von `create_draft` akzeptiert wird (Standard `10000000` ≈ 10 MB); größere Bodies werden abgelehnt.
- `Mcp__RateLimitPerMinute`: Festes Zeitfenster-Anfragebudget pro API-Key pro Minute (Standard `120`).

### 📨 MailSync-Einstellungen {#mailsync-settings}
- `MailSync__IntervalMinutes`: Das Intervall in Minuten zwischen der E-Mail-Synchronisierung. Dies ist der globale Standardwert; jedes Konto kann diesen individuell auf der Erstellen/Bearbeiten-Seite überschreiben (leer lassen, um diesen Standardwert zu verwenden).
- `MailSync__FullSyncIntervalHours`: Optionaler globaler Standardwert für automatische vollständige Resyncs, in Stunden. Wenn nicht festgelegt (Standard), wird keine automatische vollständige Synchronisierung ausgeführt, es sei denn, ein pro Konto spezifischer `FullSyncIntervalHours`-Wert ist auf der Erstellen/Bearbeiten-Seite gesetzt. Werte pro Konto überschreiben diesen globalen Standardwert.
- `MailSync__TimeoutMinutes`: Zeitüberschreitung der Synchronisierung pro Konto in Minuten. Eine Synchronisierung, die länger läuft, stoppt an der nächsten Nachrichten-Grenze, behält ihre Checkpoints bei und setzt die Ausführung beim nächsten Durchlauf fort; der Job wird als `Timed Out` gemeldet und `LastSync` wird nicht fortgeschritten. Gilt nur für geplante Synchronisierungen; eine über die UI gestartete Synchronisierung (manuelle Synchronisierung oder vollständige Resync) läuft ohne Zeitüberschreitung. `0` (der Standard) oder jeder nicht-positive Wert bedeutet keine Zeitüberschreitung. Überprüfen Sie den Wert vor dem Upgrade, wenn Sie große Postfächer synchronisieren. Siehe [Synchronization.md](Synchronization.md#-stopping-a-sync-early).
- `MailSync__ConnectionTimeoutSeconds`: Die Verbindungszeitüberschreitung für IMAP-Verbindungen in Sekunden.
- `MailSync__CommandTimeoutSeconds`: Die Befehlszeitüberschreitung für IMAP-Befehle in Sekunden.
- `MailSync__AlwaysForceFullSync`: Ob immer eine vollständige Synchronisierung erzwungen werden soll (true/false).
- `MailSync__IgnoreSelfSignedCert`: Ob selbstsignierte Zertifikate zu ignorieren sind (true/false).
- `MailSync__MaxConcurrentSyncs`: Wie viele Konten-Synchronisierungen gleichzeitig laufen dürfen. Standard `1` (sequenziell, abwärtskompatibel). Der Scheduler füllt Slots auf, sobald sie frei werden, anstatt auf einen ganzen Batch zu warten, sodass ein langsames Postfach nicht länger die anderen aufhält. Erhöhen Sie den Wert, um mehrere Konten gleichzeitig zu synchronisieren — beachten Sie dabei die Ratenbegrenzungen der Anbieter und die lokale Ressourcenauslastung. Siehe [Synchronization.md](Synchronization.md#-how-accounts-are-scheduled).
- `MailSync__InterAccountDelaySeconds`: Optionaler Stufenverzögerungswert in Sekunden, der am Ende jeder Konto-Synchronisierungsaufgabe angewendet wird. Standard `0` (keine Verzögerung). Nützlich, um Burst-Starts zu vermeiden, wenn `MaxConcurrentSyncs > 1`.
- `MailSync__MaxIssuesPerKind`: Wie viele Probleme jeder Art ein Synchronisierungsjob für die Kontoseite speichert. Fehlgeschlagene Ordner, fehlende Ordner und fehlgeschlagene Nachrichten werden separat budgetiert, sodass eine Flut einer Art die anderen nicht aus der Ansicht drängen kann; alles über das Budget hinaus wird gezählt, anstatt gespeichert zu werden. Standard `20`. `0` schaltet die Details aus und lässt nur die Zähler übrig. Siehe [Synchronization.md](Synchronization.md#-observing-the-sync).
- `MailSync__GlobalExcludedFolders__<n>`: Ordner, die für **jedes** Konto von der Synchronisierung ausgeschlossen sind, zusätzlich zur eigenen Liste der ausgeschlossenen Ordner des jeweiligen Kontos. Standardmäßig leer, sodass bestehende Setups unbeeinflusst bleiben. Die beiden Listen sind **additiv** — ein Ordner wird übersprungen, wenn er mit entweder einer der Listen übereinstimmt — und beide verwenden dieselben Matching-Regeln: exakter Treffer auf den vollständigen Pfad, exakter Treffer auf den Ordnernamen, ein Pfad-Suffix-Treffer (sodass `Drafts` auch `INBOX/Drafts` und `INBOX.Drafts` trifft) und alles unterhalb des Ordners, den ein Eintrag benennt, wenn `MailSync__ExcludeSubfolders` aktiviert ist. Das Matching ist nicht case-sensitiv. Nützlich beim Importieren vieler Postfächer vom selben Server, wo die Alternative die Pflege einer identischen Ausschlussliste für jedes Konto ist. Standardmäßig ist kein Ordner ausgeschlossen; welche Namen es wert sind, aufgelistet zu werden, hängt vom Server und dessen Sprache ab. Beispiel für einen Postfach-Baum, der auch Kalender- und Kontaktordner enthält:
  ```yaml
      - MailSync__GlobalExcludedFolders__0=Calendar
      - MailSync__GlobalExcludedFolders__1=Calendars
      - MailSync__GlobalExcludedFolders__2=Contacts
      - MailSync__GlobalExcludedFolders__3=AddressBook
      - MailSync__GlobalExcludedFolders__4=Tasks
      - MailSync__GlobalExcludedFolders__5=TaskList
      - MailSync__GlobalExcludedFolders__6=Notes
      - MailSync__GlobalExcludedFolders__7=NoteList
      - MailSync__GlobalExcludedFolders__8=Journal
  ```
- `MailSync__ExcludeSubfolders`: Ob ein Ausschluss-Eintrag auch die Ordner unterhalb des benannten Ordners abdeckt. Dies gilt gleichermaßen für die Liste pro Konto und die installationsweite Liste sowie für beide Anbieter. Standard `false`, was dem Verhalten vor der Einführung der Option entspricht: Ein Eintrag `Deleted Items` trifft nur auf diesen Ordner zu, und ein Baum wird aus dem Archiv ausgeschlossen, indem sein Stamm und jeder darunter liegende Ordner benannt wird. Setzen Sie `true`, um einen Eintrag auch auf den darunter liegenden Baum anzuwenden — ein Eintrag `Deleted Items` hält dann auch `Deleted Items/2024` und den Rest dieses Zweigs aus dem Archiv heraus. Die Regel verankert am Pfadtrenner, sodass sie ganze Ordner erfasst und niemals Teile eines Namens: `Archive` deckt `Archive` und `Archive/Team` ab und lässt einen Mail-Ordner namens `Team Archive Review` unberührt. Ein `.` zählt ebenfalls als Trenner, auf die gleiche Weise, wie die Pfad-Suffix-Regel ihn behandelt.

### 📧 Einstellungen zur Speicherung der Originalnachricht {#original-message-storage-settings}

Standardmäßig bewahrt das Archiv nur die analysierten Teile einer E-Mail auf, sodass ein exportiertes `.eml` eine Rekonstruktion ist: Transfer-Kodierungen, MIME-Grenzen und Header-Folding unterscheiden sich von der empfangenen Nachricht, und DKIM-Signaturen lassen sich nicht mehr verifizieren. Mit `RawMessages:Enabled` wird auch das vollständige Original gespeichert.

| Parameter | Standard | Zweck |
|-----------|---------|---------|
| `RawMessages__Enabled` | `false` | Speichert das Original jeder neu archivierten E-Mail. |
| `RawMessages__Storage` | `postgres` | Wo die Bytes liegen: `postgres` oder `filesystem`. |
| `RawMessages__MaxMessageSizeMb` | `50` | Größere Nachrichten werden ohne ihr Original archiviert. `0` = kein Limit. |
| `RawMessages__IncludeGraph` | `true` | Speichert auch Originale für Microsoft 365 (Graph) Konten. |
| `RawMessages__FileSystem__BasePath` | `RawMessages` | Verzeichnis für die Nachrichten-Dateien. Muss auf ein gemountetes Volume in Docker verweisen. |
| `RawMessages__FileSystem__ShardDepth` | `2` | Verzeichnisebenen, über die die E-Mail-ID verteilt ist. |
| `RawMessages__FileSystem__VerifyChecksumOnRead` | `true` | Überprüft den SHA-256 bei jedem Download. |
| `RawMessages__FileSystem__OrphanCleanupEnabled` | `true` | Entfernt Nachrichten-Dateien, auf die keine E-Mail verweist. |
| `RawMessages__FileSystem__OrphanCleanupIntervalHours` | `24` | Wie oft dieser Bereinigungslauf ausgeführt wird. |
| `RawMessages__FileSystem__OrphanCleanupGraceHours` | `24` | Dateien, die jünger als dieser Wert sind, werden nie entfernt. |
| `RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds` | `300` | Verzögerung vor dem ersten Bereinigungslauf nach dem Start, damit ein Import, der noch schreibt, nicht gesammelt wird. |
| `RawMessages__IntegrityCheck__Enabled` | `false` | Führt einen geplanten Integritätsdurchlauf über jedes gespeicherte Original aus. |
| `RawMessages__IntegrityCheck__IntervalHours` | `168` | Wie oft ein vollständiger Durchlauf ausgeführt wird. |
| `RawMessages__IntegrityCheck__BatchSize` | `200` | Nachrichten werden pro Batch verifiziert; der Checkpoint schreitet pro Batch voran. |
| `RawMessages__IntegrityCheck__StartupDelaySeconds` | `300` | Verzögerung vor dem ersten Durchlauf nach dem Start. |

Mit `RawMessages__IntegrityCheck__Enabled` hasht ein Hintergrunddurchlauf jedes gespeicherte Original und vergleicht es mit der zum Zeitpunkt der Archivierung aufgezeichneten Prüfsumme, auf beiden Storage-Backends. Der Durchlauf ist in Batches unterteilt und neustart-sicher: Cursor und Zähler befinden sich in einer einzigen State-Zeile, sodass ein Neustart dort fortgesetzt wird, wo der vorherige Durchlauf gestoppt hat, und ein abgeschlossener Durchlauf nach `IntervalHours` von vorne beginnt. Abweichungen, fehlende Dateien und Originale, die nicht gelesen oder dekomprimiert werden können, werden auf Error-Level mit der E-Mail-ID protokolliert. Ein fehlgeschlagener Durchlauf wird fünf Minuten später ab seinem Checkpoint erneut versucht.

!!! warning "Filesystem-Backend benötigt ein gemountetes Volume"
    Mit `RawMessages__Storage=filesystem` liegen die Nachrichten-Dateien außerhalb der Datenbank.
    Ohne einen Bind-Mount liegen sie in der beschreibbaren Ebene des Containers und gehen bei der nächsten Neuerstellung des Containers verloren, während die Datenbankzeilen überleben. Sichern Sie das Verzeichnis zusammen mit dem Datenbank-Dump.

Siehe **[Original Message Storage](RawMessages.md)** für die vollständige Beschreibung: wo das Original bereitgestellt wird, die Storage-Backends, wie man bestehende Nachrichten mit `--migrate-raw-storage` zwischen ihnen verschiebt und was gesichert werden muss.

### 📈 Monitoring-Einstellungen {#monitoring-settings}

| Parameter | Standard | Zweck |
|-----------|---------|---------|
| `Health__SyncStaleMinutes` | `0` | Aktivierte Konten, die älter als dies sind, erzeugen den Bericht `/api/v1/health` `Degraded`. `0` deaktiviert die Prüfung. |
| `Metrics__Enabled` | `false` | Aktiviert den Prometheus-Metriken-Endpunkt und dessen Refresh-Loop. |
| `Metrics__RefreshMinutes` | `5` | Wie oft der Metriken-Snapshot neu erstellt wird. Werte unter 1 werden auf 1 angehoben. |

Die Health- und Metriken-Endpunkte erfordern einen Admin-API-Schlüssel und `Api__Enabled=true`. Der Liveness-Check des Containers selbst ist unauthentifiziert und benötigt keine Konfiguration. Siehe **[Health and Metrics](Monitoring.md)** für die Endpunkte, Metriknamen, Prometheus-Konfiguration und den Docker-Health-Check.

### 📤 BatchRestore-Einstellungen {#batchrestore-settings}
- `BatchRestore__AsyncThreshold`: Die Anzahl der E-Mails, die die asynchrone Verarbeitung auslöst.
- `BatchRestore__MaxSyncEmails`: Die maximale Anzahl an E-Mails für die synchrone Verarbeitung.
- `BatchRestore__MaxAsyncEmails`: Die maximale Anzahl an E-Mails für die asynchrone Verarbeitung.
- `BatchRestore__SessionTimeoutMinutes`: Das Sitzungs-Timeout für die Batch-Wiederherstellung in Minuten.
- `BatchRestore__DefaultBatchSize`: Die Standard-Batch-Größe für E-Mail-Operationen.

### 🏢 Tenant-Management-Einstellungen {#tenant-management-settings}
- `TenantManagement__MaxSelectedMailboxes`: Maximale Anzahl an Postfächern, die in einem einzigen Tenant-Management-Vorgang hinzugefügt werden können. Standard ist `1000`. Erhöhen Sie diesen Wert für sehr große Tenants oder senken Sie ihn, um versehentliche Massenimporte zu verhindern. Wenn das Limit überschritten wird, wird der Vorgang mit einem Validierungsfehler abgelehnt und es werden keine Konten erstellt. Weitere Details finden Sie im [M365 Tenant Import Guide](M365TenantImport.md).

### 🐄 Mailcow-Einstellungen {#mailcow-settings}
- `Mailcow__MaxSelectedMailboxes`: Maximale Anzahl an Postfächern, die in einem einzigen Mailcow-Aktivierungslauf bereitgestellt werden können. Standard ist `1000`. Verringern Sie diesen Wert, um eine versehentliche Massenbereitstellung zu verhindern, oder erhöhen Sie ihn für große Instanzen. Wenn das Limit überschritten wird, werden keine Konten erstellt. Weitere Details finden Sie unter [Mailcow-Instanzen](Mailcow.md).
- Die Mailcow-Integration erfordert zusätzlich `Security__CredentialEncryptionKey` (siehe [Sicherheitseinstellungen](#-security-settings)). Das Verbinden einer Instanz und das Aktivieren von Postfächern werden beide abgelehnt, solange die Verschlüsselung der Anmeldedaten deaktiviert ist, sodass der API-Schlüssel und die generierten App-Passwörter niemals im Klartext gespeichert werden können.
- Ein ausgehender Zugriff auf die Mailcow HTTPS API und auf den IMAP-Host über TLS (normalerweise Port `993`) ist erforderlich.

### 📦 📦 BatchOperation-Einstellungen {#batchoperation-settings}
- `BatchOperation__BatchSize`: Die Batch-Größe für E-Mail-Operationen.
- `BatchOperation__PauseBetweenEmailsMs`: Die Pause zwischen einzelnen E-Mails in Millisekunden.
- `BatchOperation__PauseBetweenBatchesMs`: Die Pause zwischen Batches in Millisekunden.

### 📤 📤 Offload-Einstellungen {#offload-settings}

Einstellungen für das [date-windowed offload](Offload.md). Alle Standardwerte bilden das Verhalten der Anwendung nach, das bestand, bevor die Funktion existierte, sodass eine Installation, die diesen Abschnitt nicht konfiguriert, nicht beeinträchtigt wird.
- `Offload__MaxConcurrentJobs`: Wie viele Wiederherstellung oder Offload-Jobs gleichzeitig ausgeführt werden dürfen. Standard ist `1`, was die strikt serielle Verarbeitung beibehält, die die Warteschlange bisher verwendet hat. Unabhängig von diesem Wert wird maximal ein Job pro Ziel-Postfach ausgeführt.
- `Offload__PrefetchMaxMessages`: Obergrenze für die Anzahl der Nachrichten, die aus einem Ziel-Postfach zur Duplikatprüfung indiziert werden. Standard ist `500000`. Oberhalb dieses Wertes wird die Prüfung auf einen einzelnen Ordner eingegrenzt und protokolliert, dass der Umfang reduziert wurde.
- `Offload__ExcludedSourceFolders__0`, `__1`, ...: Quell-Ordner, die niemals ausgelagert werden, vor dem Umbenennen abgeglichen werden und Unterordner abdecken. Standardmäßig leer.
- `Offload__FolderRenameMap__<SourceFolder>`: Schreibt die führenden Segmente eines Quell-Ordner-Pfads um, zum Beispiel `Offload__FolderRenameMap__Sent Items=Sent`. Standardmäßig leer.
- `Offload__MarkAsSeen`: Ob angehängte E-Mails als gelesen markiert werden. Standard ist `true`, was dem bestehenden Wiederherstellungs-Verhalten entspricht.

Beide Ordner-Einstellungen werden absichtlich leer ausgeliefert: Das Umschreiben oder Löschen von Ordnern ohne Aufforderung würde jeden überraschen, der bereits den Wiederherstellungs-Pfad nutzt. Ein Durchlauf ohne Konfiguration migriert daher alles, einschließlich Spam-Ordner, und erstellt einen zweiten Satz spezieller Ordner neben den eigenen des Ziels.

### 📊 Bandwidth Tracking Settings {#bandwidth-tracking-settings}
- `BandwidthTracking__Enabled`: Aktivieren oder deaktivieren Sie das Bandbreiten-Tracking für die IMAP-Rate-Limit-Handhabung (true/false). Standard ist `false`. Wenn aktiviert, verfolgt das System die Bandbreitennutzung pro Konto und kann die Synchronisierung pausieren, wenn die Limits des Anbieters erreicht werden. Weitere Informationen finden Sie unter [Rate Limit Handling](RateLimitHandling.md).
- `BandwidthTracking__DailyLimitMb`: Tägliches Download-Limit in Megabyte pro Konto. Standard ist `25000` (25 GB). Bei Anbietern mit Bandbreitenbeschränkungen setzen Sie diesen Wert passend zu deren Rate Limit (z. B. `2500` für Anbieter mit ~2500 MB täglichen Limits). Das System pausiert die Synchronisierung, wenn dieses Limit erreicht wird.
- `BandwidthTracking__WarningThresholdPercent`: Prozentsatz des täglichen Limits, bei dem Warnmeldungen protokolliert werden. Standard ist `80`. Wenn die Bandbreitennutzung diesen Prozentsatz erreicht, werden Warnungen protokolliert, um die Annäherung an die Limits zu überwachen.
- `BandwidthTracking__PauseHoursOnLimit`: Anzahl der Stunden, um die Synchronisierung zu pausieren, wenn das tägliche Limit erreicht ist. Standard ist `24`. Nach diesem Zeitraum wird das Limit-Flag automatisch gelöscht und die Synchronisierung wird fortgesetzt.
- `BandwidthTracking__TrackUploadBytes`: Ob auch die Upload-Bandbreite verfolgt werden soll (true/false). Standard ist `false`. Die meisten IMAP-Anbieter beschränken nur Downloads, daher ist dies in der Regel nicht erforderlich.

### 🎯 Auswahl-Einstellungen {#selection-settings}
- `Selection__MaxSelectableEmails`: Die maximale Anzahl an E-Mails, die gleichzeitig ausgewählt werden können.

### 👁️ Ansichtseinstellungen (Datenschutz & Anzeige) {#view-settings-privacy-display}
- `View__DefaultToPlainText`: Steuert den Standard-E-Mail-Ansichtsmodus für Datenschutz und Tracking-Prävention (true/false). Standard ist `false`.
  - Wenn auf `true` gesetzt: E-Mails werden standardmäßig in der Nur-Text-Ansicht geöffnet, was das automatische Laden von Tracking-Pixeln, externen Bildern und Web-Beacons verhindert. Dies wird für Benutzer empfohlen, die auf E-Mail-Tracking und Datenschutz achten.
  - Wenn auf `false` gesetzt: E-Mails werden standardmäßig in der HTML-Ansicht geöffnet, wobei die formatierte E-Mail mit Bildern und Styling angezeigt wird.
  - Benutzer können zwischen HTML- und Nur-Text-Ansichten über eine Schaltfläche auf der E-Mail-Detailseite umschalten (nur sichtbar, wenn beide Formate verfügbar sind).
  - Der Link "Vollansicht" berücksichtigt den aktuell ausgewählten Ansichtsmodus.

- `View__BlockExternalResources`: Blockiert externe Ressourcen (Remote-Bilder, externe CSS, externe Skripte, Web-Fonts usw.) in HTML-E-Mail-Ansichten, um Tracking zu verhindern und den Datenschutz zu verbessern (true/false). Standard ist `false`.
  - Wenn auf `true` gesetzt: Externe Ressourcen werden beim Anzeigen von HTML-E-Mails herausgefiltert. Es werden nur Inline-Inhalte und Data-URIs (einschließlich Inline-Anhänge über `cid:`-Referenzen) angezeigt.
  - Wenn auf `false` gesetzt: HTML-E-Mails werden mit all ihren ursprünglichen externen Ressourcen angezeigt.
  - **Wichtig**: Diese Einstellung beeinflusst nur die **Anzeige** der E-Mail. Archivierte E-Mails werden vollständig unverändert in der Datenbank gespeichert, wobei alle ursprünglichen Inhalte erhalten bleiben.
  - Zu den blockierten Ressourcen gehören:
    - Remote-Bilder (Tracking-Pixel, auf Servern gehostete externe Bilder)
    - Externe CSS-Stylesheets
    - Externe Schriftarten via @font-face
    - Externe CSS-Imports via @import
    - Externe Hintergrundbilder
  - Zulässige Ressourcen:
    - Eingebettete Inline-Bilder als data: URIs
    - Inline-Anhänge, die über cid: URIs referenziert werden
    - Inline-CSS-Styles und Style-Tags
  - Diese Einstellung arbeitet unabhängig von `DefaultToPlainText` und bietet eine zusätzliche Ebene des Datenschutzes beim Betrachten von HTML-E-Mails.

### 📊 Dashboard-Einstellungen {#dashboard-settings}

- `Dashboard__ShowDirectionSplits`: Ob die Counter-Karten ihre eingehenden und ausgehenden Teile enthalten und die Konto-Karte die Anzahl der unterschiedlichen Domains. Standard ist `true`. Setzen Sie dies auf `false`, dann werden diese Zahlen nicht berechnet, sondern anstatt berechnet und ausgeblendet: Die Counter lesen eine einfache Anzahl, und die Anhang-Anzahl hört auf, sich mit der Mail zu verknüpfen, an der sie hängt, was die einzige Abfrage ist, die diese Teile hinzufügen.
- `Dashboard__SelectablePeriods`: Ob die Dashboard-Diagramme eine Auflösung, einen Zeitraum und Pfeile zum Bewegen anbieten. Standard ist `true`. Setzen Sie dies auf `false`, dann zeigen die Diagramme die letzten zwölf Monate nach Monat und die Absender des gesamten Archivs; der Chart-Endpoint antwortet, als ob er nicht existierte, und das älteste Sendedatum wird nicht nachgeschlagen.
- `Dashboard__CacheSeconds`: Wie lange berechnete Dashboard-Statistiken (Gesamtsummen mit ihren eingehenden und ausgehenden Aufteilungen, pro Konto gezählte Werte, die Chart-Serien, Top-Absender, aktuelle E-Mails, Datenbankgröße) im In-Memory-Cache des Servers vorgehalten werden. Standard ist `60` Sekunden. Setzen Sie dies auf `0`, um das Caching zu deaktivieren und die Statistiken immer neu zu berechnen. Jede Chart-Auswahl von Auflösung und Zeitraum wird einzeln gecacht, sodass ein Dashboard, zwischen Auswahlen gewechselt wird, einen Eintrag pro Auswahl hält. Höhere Werte reduzieren die Datenbanklast in großen Umgebungen auf Kosten veralteter Zahlen. Sync-Status-Badges, Speicherwerte und die Liste der aktuellen E-Mails werden immer live abgerufen und sind von diesem Cache nicht betroffen.
- `Dashboard__RefreshIntervalMinutes`: Wie oft der `DashboardStatsRefreshService` Hintergrunddienst die rechenintensiven Dashboard-Aggregate (Gesamtzahlen mit ihren eingehenden und ausgehenden Aufteilungen, pro Konto gezählte Werte, die Anzahl der Konto-Domains, die Standard-Chart-Serie mit ihren Top-Absendern, Datenbankgröße) in die `DashboardStatsCache` Datenbanktabelle neu berechnet. Bei Installationen mit mehreren Millionen Mails liest das Dashboard diese vorbereiteten Werte, anstatt das gesamte Archiv im Request-Pfad zu aggregieren, was eine ~10-sekündige Erstladung in Millisekunden verwandelt. Der Chart-Endpoint beantwortet die Standardauswahl (Monate über ein Jahr, eingehende Absender, der aktuelle Zeitraum) aus derselben Zeile, sodass die Rückkehr dazu die Zahlen des ersten Paints anzeigt; jede andere Auswahl wird bei der Anfrage berechnet und im oben genannten In-Memory-Cache vorgehalten. Standard ist `15` Minuten. Setzen Sie dies auf `0`, um die Hintergrundaktualisierung zu deaktivieren; das Dashboard berechnet die Statistiken dann wieder live (wobei der oben genannte In-Memory-Cache weiterhin Anwendung findet). Die angezeigten Werte können dem tatsächlichen Archivzustand um bis zu dem konfigurierten Intervall hinterherhinken. Eine Zeile, die mit anderen `ShowDirectionSplits` oder `SelectablePeriods` Werten als den aktuellen berechnet wurde, wird nicht verwendet; das Dashboard berechnet live bis zur nächsten Aktualisierung.

### 🔄 Jobs Settings {#jobs-settings}
- `Jobs__RefreshSeconds`: Wie oft die Seite für Hintergrund-Jobs automatisch neu geladen wird, während ein Browser-Tab sie geöffnet hat. Standard ist `30` Sekunden. Setzen Sie den Wert auf `0`, um das automatische Neuladen zu deaktivieren und manuell zu aktualisieren. Jeder Reload baut die Seite aus allen acht Job-Quellen neu auf. Bei Installationen mit vielen Konten hält ein längeres Intervall die Last niedrig, multipliziert mit jedem geöffneten Tab auf der Seite.

### 🗃️ Npgsql-Einstellungen {#npgsql-settings}
- `Npgsql__CommandTimeout`: Das Zeitlimit für Datenbankbefehle in Sekunden.

### 📥 Upload-Einstellungen {#upload-settings}
- `Upload__MaxFileSizeGB`: Die maximale Dateigröße für Uploads in GB.
- `Upload__KeepAliveTimeoutHours`: Der Keep-Alive-Timeout für Uploads in Stunden.
- `Upload__RequestHeadersTimeoutHours`: Der Timeout für Request-Header in Stunden.

### 📂 Lokale Import-Einstellungen {#local-import-settings}
- `LocalImport__AllowedPaths__0`, `LocalImport__AllowedPaths__1`, etc.: Whitelist lokaler Verzeichnisse, aus denen die CLI-Importbefehle (`--import-mbox`, `--import-eml`) Dateien lesen dürfen. Jeder Eintrag ist ein Pfad innerhalb des Containers. Sie müssen Ihre Importdateien mithilfe von Docker-Volumes in eines dieser Verzeichnisse mounten. Standard: `/data/import` (automatisch auf `/app/uploads` als Fallback gesetzt).
  - Wenn Sie `docker exec` verwenden, um den Importbefehl auszuführen, muss der über `--file` bereitgestellte Dateipfad innerhalb eines dieser erlaubten Pfade liegen.
  - Diese Sicherheitsmaßnahme verhindert den beliebigen Dateisystemzugriff durch CLI-Befehle.
  - Es können mehrere Pfade für verschiedene Importquellen konfiguriert werden.
  - Siehe [CLI-Befehle](CLI.md) für detaillierte Gebrauchsanweisungen.

### 📬 SMTP Ingest Einstellungen {#smtp-ingest-settings}
Der optionale SMTP-Listener akzeptiert E-Mails, die von einem vorgeschalteten MTA gepusht werden, und archiviert sie in die gemappten Konten. Er ist standardmäßig deaktiviert und versendet niemals E-Mails. Siehe den [SMTP Ingest guide](SmtpIngest.md) für Mapping-Regeln, den Mailcow Journaling Walkthrough und TLS.
- `SmtpIngest__Enabled`: Schaltet den Listener ein (Standard `false`).
- `SmtpIngest__Endpoints__0__Address`, `SmtpIngest__Endpoints__0__Port`, etc.: Listening Sockets. Wiederholen Sie den Block für mehr als einen Endpunkt. Standardadresse `127.0.0.1`, Standardport `2525`.
- `SmtpIngest__Endpoints__0__ImplicitTls`: `true` erwartet TLS ab dem ersten Byte (SMTPS); `false` mit einem Zertifikat bietet STARTTLS (Standard `false`).
- `SmtpIngest__Endpoints__0__CertificatePath`, `SmtpIngest__Endpoints__0__CertificatePassword`: PFX/PKCS#12 Zertifikat und dessen Passwort. Ohne ein Zertifikat ist der Port Klartext.
- `SmtpIngest__MaxMessageSizeMb`: Größte akzeptierte Nachricht in MB (Standard `100`).
- `SmtpIngest__DefaultFolder`: Ordnername, unter dem die archivierte E-Mail gespeichert wird (Standard `INBOX`).
- `SmtpIngest__AcceptUnknownRecipients`: `true` akzeptiert einen nicht gemappten Empfänger und verwirft die Nachricht mit einer `250` Antwort nach DATA; `false` lehnt sie bei RCPT mit `550` ab (Standard `true`).
- `SmtpIngest__RequireAuthentication`, `SmtpIngest__Username`, `SmtpIngest__Password`: Erfordern AUTH mit einem einzeln konfigurierten Credential (Standard `false`). Jeder Endpunkt benötigt ein Zertifikat (`CertificatePath`): `AUTH` wird nur über TLS angeboten, und ohne Zertifikat wird jede Nachricht mit `530` abgelehnt. Siehe [Authentication needs TLS](SmtpIngest.md#authentication-needs-tls).
- `SmtpIngest__DeliveryLogRetentionDays`: Alter in Tagen, nach dem Zeilen im Delivery Log durch Datenbankwartung entfernt werden (Standard `30`, `0` behält sie).

### 📄 CSV-Import-Einstellungen {#csv-import-settings}
- `CsvImport__MaxRows`: Maximale Anzahl der in einem einzelnen Massenimport verarbeiteten CSV-Zeilen (Postfächer). Standard ist `5000`. Erhöhen Sie diesen Wert für große Bereitstellungen; senken Sie ihn, um die Auswirkungen eines einzelnen Importlaufs auf die Datenbanklast zu begrenzen.
- `CsvImport__MaxFileSizeBytes`: Maximal zulässige Größe (in Bytes) der hochgeladenen CSV-Datei. Standard ist `10000000` (10 MB). Passen Sie diesen Wert bei Bedarf an Ihre Upload-Limits an.
- Weitere detaillierte Anweisungen zur Verwendung des Massenimports von IMAP-Konten via CSV finden Sie im [Account Import Guide](Account-Import.md).

### 📤 Audit-Export-Einstellungen {#audit-export-settings}

Einstellungen für die Seite zum Export der Audit-Daten (nur für Administratoren, erreichbar von der Logs-Seite). Der Export erstellt ein ZIP-Paket mit tabellarischen Massendaten (INDEX.XML + CSV-Tabellen + DTD) aus dem bestehenden Archiv für externe Audit-Tools. Weitere Einzelheiten zur Verwendung finden Sie im [Audit Data Export Guide](AuditExport.md).

- `AuditExport__DataSupplierName`: Standardwert für das Formularfeld „Data supplier name“, das Ihre Organisation in der exportierten Indexdatei identifiziert. Standard: leer.
- `AuditExport__DataSupplierLocation`: Standardwert für das Formularfeld „Data supplier location“ (z. B. Unternehmenssitz). Standard: leer.
- `AuditExport__Comment`: Standardwert für das Formularfeld „Comment“, das als Freitext in die exportierte Indexdatei aufgenommen wird. Standard: leer.
- `AuditExport__OutputDirectory`: Verzeichnis, in dem die generierten ZIP-Dateien gespeichert werden. Relative Pfade werden relativ zum App-Content-Root aufgelöst. Standard: `exports/audit`.
- `AuditExport__RetentionDays`: Anzahl der Tage, nach denen abgeschlossene Exportdateien durch die tägliche Bereinigung gelöscht werden. Standard: `30`.
- `AuditExport__MaxRangeYears`: Maximal zulässige Zeitspanne zwischen dem Start- und Enddatum des Exportzeitraums. Standard: `10`.
- Die Formularfelder sind mit diesen Standardwerten vorbefüllt, können aber pro Export bearbeitet werden.
- Jeder Export schreibt einen Start-Eintrag und einen Ergebnis-Eintrag in das Audit-Protokoll (Typ „Audit Data Export“), sodass der Verlauf ohne eine Änderung des DB-Schemas revisionssicher ist.

### 🔒 Einstellungen zur Löschrichtlinie {#deletion-policy-settings}

- `DeletionPolicy__DeletionAllowed`: Steuert, ob das manuelle Löschen archivierter E-Mails erlaubt ist (true/false). Standard ist `true`. Wenn auf `false` gesetzt:
  - Alle archivierten E-Mails werden beim Start über den Database Compliance Trigger gesperrt (`IsLocked = true`), was jegliche Änderung oder Löschung auf Datenbankebene verhindert.
  - Das manuelle Löschen (einzeln und in Massen) wird auf Anwendungsebene mit einer Fehlermeldung blockiert.
  - Der Spaltenstandardwert wird so angepasst, dass auch neu importierte E-Mails gesperrt werden.
  - Der aktuelle Richtlinienstatus wird bei jedem Start in der AccessLogs-Tabelle protokolliert (auf der Logs-Seite als "Deletion Policy"-Einträge sichtbar), um die Revisionssicherheit zu gewährleisten.
  - Die lokale Aufbewahrungs-Löschung ist ausgenommen: E-Mails, die unter einen konfigurierten Aufbewahrungszeitraum fallen, werden weiterhin gelöscht (sie werden unmittelbar vor der Löschung innerhalb des Aufbewahrungsprozesses entsperrt).
- `DeletionPolicy__MaxBulkDeleteEmails`: Obergrenze für eine filterbasierte Massenlöschung (*Delete all matches*). Standard ist `100000`. Ein Filter, der auf mehr E-Mails passt, wird mit einer Meldung abgelehnt, die dazu auffordert, den Filter einzugrenzen; der Job wird niemals stillschweigend gekürzt. E-Mails, die durch die Aufbewahrungsrichtlinie gesperrt sind, werden übersprungen und im Job-Status gemeldet, anstatt entsperrt zu werden. Der Job prüft diesen Grenzwert und `DeletionPolicy__DeletionAllowed` beim Start erneut, sodass ein vor einer Richtlinienänderung in der Warteschlange befindlicher Job stoppt, anstatt mit der alten Einstellung zu laufen.
- `DeletionPolicy__RequireReason`: Wenn `true`, erfordert jede manuelle E-Mail-Löschung (Einzel-Löschung, Ausgewählte löschen, Alle Treffer löschen) einen nicht leeren Grund von maximal 500 Zeichen. Der gekürzte Grund wird im Zugriffsprotokolleintrag der Löschung (`AccessLogs.DeletionReason`) gespeichert, auf der Logs-Seite angezeigt und über die Admin REST API zurückgegeben. Standard ist `false`, wodurch der bestehende Löschvorgang unverändert bleibt.
- **Immutability-Schutz:** Wenn `IsLocked = true`, blockiert der Database Compliance Trigger (`prevent_locked_email_changes`) JEDE Änderung an der E-Mail-Zeile — alle Spalten sind geschützt, nicht nur eine feste Liste von Feldern. Die einzigen ausgenommenen Spalten sind `IsLocked` selbst (damit das Entsperren für die Aufbewahrungs-Löschung und die Anwendung der Richtlinie beim Start weiterhin möglich bleibt) und `FolderName` (damit die IMAP-Synchronisierung den Ordner aktualisieren kann, wenn eine E-Mail serverseitig verschoben wird). Der Schutz ist spaltenunabhängig (JSONB-basierter Vergleich) und deckt automatisch zukünftige Schema-Erweiterungen ab.

### 🕐 Zeitzonen-Einstellungen {#timezone-settings}
- `TimeZone__DisplayTimeZoneId`: Die Zeitzone, die zur Anzeige von E-Mail-Zeitstempeln in der Benutzeroberfläche verwendet wird. Verwendet IANA-Zeitzonenbezeichner (z. B. "Europe/Berlin", "Asia/Tokyo"). Der Standardwert ist "Etc/UCT" zur Abwärtskompatibilität. Beim Importieren werden die Zeitstempel der E-Mails zu diesem Zweck für die Anzeige in diese Zeitzone konvertiert.

### 🎉 ReleaseNotes Settings (Versionsaktualisierungs-Splash-Screen) {#releasenotes-settings-version-update-splash-screen}
- `ReleaseNotes__AppVersion`: Der Versionsstring, den diese Instanz meldet. Er wird mit GitHub-Release-Tags abgeglichen und entscheidet, ob eine neuere Version existiert. Wenn dieser leer ist, greift das Changelog auf die Version der kompilierten Assembly zurück und der Update-Hinweis bleibt deaktiviert.
- `ReleaseNotes__Enabled`: Aktiviert oder deaktiviert den Versionsaktualisierungs-Splash-Screen (true/false). Standard ist `true`. Wenn aktiviert, sehen Administratoren nach einem Anwendungsupdate ein einmaliges Changelog-Modal, das die aus GitHub Releases für die aktuelle Version abgerufenen Release Notes anzeigt. Jeder Administrator kann das Modal schließen, und es erscheint nur bei einer neuen Version erneut. Setzen Sie `false`, um diese Funktion einschließlich des Update-Hinweises vollständig zu deaktivieren.
- `ReleaseNotes__UpdateHintEnabled`: Zeigt Administratoren einen kleinen Toast in der unteren rechten Ecke an, wenn GitHub eine neuere stabile Version als die installierte Version veröffentlicht (true/false). Standard ist `true`. Der Toast verlinkt auf dieses Release und wird pro Version im Browser geschlossen. Entwürfe (Drafts) und Pre-Releases werden ignoriert. Erfordert `ReleaseNotes__AppVersion`; ohne diesen wird kein Hinweis angezeigt.
- `ReleaseNotes__UpdateCheckIntervalHours`: Wie oft die GitHub-Release-Liste aktualisiert wird, in Stunden. Standard ist `6`. Ein kürzeres Intervall macht ein neues Release in einer laufenden Instanz früher sichtbar, ein längeres Interfordert weniger GitHub-API-Aufrufe. Minimum ist `1`.
- `ReleaseNotes__RequestTimeoutSeconds`: Timeout für eine GitHub-API-Anfrage, in Sekunden. Standard ist `10`. Wenn die Zeit abläuft, bleiben das Changelog und der Update-Hinweis für diesen Versuch deaktiviert, anstatt die Anfrage offen zu halten; der nächste Check erfolgt erneut.

### 🔧 Datenbank-Wartungseinstellungen {#database-maintenance-settings}
- `DatabaseMaintenance__Enabled`: Automatische tägliche Datenbankwartung aktivieren oder deaktivieren (true/false). Standard ist `false`. Wenn aktiviert, führt das System automatisch VACUUM ANALYZE-Operationen aus, um die Datenbankleistung zu optimieren und Bloat zu verhindern. Weitere Details finden Sie im [Datenbank-Wartungsleitfaden](DatabaseMaintenance.md).
- `DatabaseMaintenance__DailyExecutionTime`: Die Tageszeit, zu der die Datenbankwartung durchgeführt werden soll, im 24-Stunden-Format (HH:mm). Standard ist `02:00`. Wählen Sie eine Zeit während geringer Systemaktivität.
- `DatabaseMaintenance__TimeoutMinutes`: Maximal zulässige Zeit für Wartungsoperationen in Minuten. Standard ist `30`. Erhöhen Sie diesen Wert für größere Datenbanken.

### 🧬 Attachment Deduplication Einstellungen {#attachment-deduplication-settings}

Die Anhang-Deduplizierung speichert jede eindeutige Anhang-Nutzlast nur einmal (adressiert über den Inhalt mittels SHA-256) und ist eine **Kernfunktion, die immer aktiviert ist** – es gibt absichtlich keinen Ein/Aus-Schalter. Nur die unten stehenden Batch/Zeitplan-Parameter können angepasst werden. Weitere Details finden Sie im [Attachment Deduplication Guide](AttachmentDeduplication.md).

- `AttachmentDeduplication__BatchSize`: Anzahl der pro Transaktion migrierten bestehenden Anhänge während der einmaligen Hintergrundmigration bestehender Daten. Standard ist `200`. Größere Werte migrieren schneller, verbrauchen aber mehr Arbeitsspeicher/DB-Last pro Batch.
- `AttachmentDeduplication__DelayBetweenBatchesMs`: Optionale Pause (in Millisekunden) zwischen Migrations-Batches, um die Datenbanklast auf ausgelasteten Systemen zu drosseln. Standard ist `0` (keine Pause).
- `AttachmentDeduplication__StartupDelaySeconds`: Verzögerung (in Sekunden) nach dem Anwendungsstart, bevor die Hintergrundmigration beginnt, um der Schema-Migration Zeit zur Fertigstellung zu geben. Standard ist `20`.
- `AttachmentDeduplication__OrphanCleanupIntervalHours`: Intervall (in Stunden) der permanent aktiven Garbage Collection, die Anhang-Nutzlasten entfernt, die nicht mehr von einer E-Mail referenziert werden. Standard ist `12`. Dies läuft unabhängig von `DatabaseMaintenance__Enabled`.
- `AttachmentDeduplication__CommandTimeoutSeconds`: Datenbank-Befehls-Timeout (in Sekunden) für die Migrations-Batch-Operationen (INSERT mit SHA-256 Hashing und UPDATE). Standard ist `300` (5 Minuten). Erhöhen Sie diesen Wert für sehr große Datenbanken oder Anhänge oder senken Sie ihn, wenn Sie eine schnellere Fehlererkennung wünschen. Wenn ein Batch weiterhin einen Timeout verursacht, versucht der Dienst es automatisch mit der halben Batch-Größe erneut.

### 💾 `AccountStorageRefreshService` Kontospeicher-Einstellungen {#account-storage-settings}

Die Anzeige des Speichers pro Konto zeigt die Datenbank-Speichernutzung (alle Mail-Felder + Anhänge) für jedes Konto in der Dashboard-Tabelle „Account Overview“ und der MailAccounts „Show All“-Tabelle an. Ein autarker Hintergrunddienst (`AccountStorageRefreshService`) berechnet die Werte, indem er die PostgreSQL `pg_column_size` pro Spalte addiert (deckt alle Felder einer Mail ab, ohne die Mail-Bodies zu lesen) und diese in der `AccountStorageCache`-Tabelle zwischenspeichert. Dieser Dienst läuft unabhängig von `DatabaseMaintenance__Enabled`.

- `AccountStorage__Enabled`: Aktivieren oder deaktivieren Sie den Speicher-Aktualisierungsdienst (true/false). Standard ist `true`. Wenn aktiviert, führt der Dienst beim Start eine fortsetzbare Nachfüllung (Backfill) ausstehender Konten durch (crash-sicher via `AccountStorageBackfillState`) und danach eine tägliche vollständige Aktualisierung. Wenn deaktiviert, werden die Speicherwerte nur aktualisiert, wenn E-Mails synchronisiert, importiert oder gelöscht werden, aber die angezeigten Werte können im Laufe der Zeit veraltet sein.
- `AccountStorage__DailyExecutionTime`: Tageszeit (24-Stunden-Format `HH:mm`) für die tägliche vollständige Aktualisierung aller Konten. Standard ist `02:30`. Wählen Sie eine Zeit während der geringen Systemaktivität.
- `AccountStorage__BackfillDelayMs`: Verzögerung (in Millisekunden) zwischen den Konten während des anfänglichen Nachfüllens beim Start. Standard ist `5000`. Niedrigere Werte beschleunigen das Nachfüllen, erhöhen aber die Datenbanklast; erhöhen Sie diesen Wert für sehr große Archive, um eine Überlastung der Datenbank zu vermeiden.
- `AccountStorage__RefreshBatchDelayMs`: Verzögerung (in Millisekunden) zwischen den Konten während der täglichen vollständigen Aktualisierung. Standard ist `1000`. Niedrigere Werte beschleunigen die Aktualisierung, erhöhen aber die Datenbanklast; erhöhen Sie diesen Wert für sehr große Archive.
- `AccountStorage__CommandTimeoutSeconds`: Datenbank-Befehl-Timeout (in Sekunden) für die Berechnung des Speichers pro Konto (`pg_column_size` über alle Zeilen eines Kontos). Standard ist `300` (5 Minuten). Die Berechnung liest jede Mail-Zeile einschließlich der TOAST-Daten, was bei sehr großen Archiven (250k+ E-Mails) weit über eine Minute dauern kann; der vorherige 30-Sekunden-Npgsql-Standard führte dazu, dass die Aktualisierung lautlos fehlschlug und das Dashboard veraltete Werte anzeigte. Erhöhen Sie diesen Wert, wenn die Berechnung bei Ihrem Archiv weiterhin in einen Timeout läuft.

> 💡 **Hinweis**: Speicherwerte werden unmittelbar nach jeder Mail-Synchronisierung, jedem Import oder jeder Löschung aufgrund der Aufbewahrung aktualisiert, sodass die angezeigten Werte auch ohne die tägliche Aktualisierung aktuell bleiben. Die tägliche Aktualisierung dient als Sicherheitsnetz, um Ausnahmefälle (z. B. direkte Datenbankänderungen) abzufangen.

### 📝 Logging-Einstellungen {#logging-settings}
- `Logging__LogLevel__Default`: Die Standard-Logstufe für die Anwendung. Verfügbare Stufen sind: `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical`, `None`. Standard ist `Information`.
- `Logging__LogLevel__Microsoft_AspNetCore`: Logstufe für ASP.NET Core Framework-Nachrichten. Standard ist `Warning`.
- `Logging__LogLevel__Microsoft_EntityFrameworkCore_Database_Command`: Logstufe für Entity Framework Datenbankbefehle. Standard ist `Warning`.

### 🛡️ Sicherheitseinstellungen {#security-settings}
- `AllowedHosts`: Eine durch Semikolon getrennte Liste von Hostnamen, die die Anwendung bedienen darf. Dies hilft, HTTP Host-Header-Angriffe zu verhindern. Beispiel: `AllowedHosts=mailarchiver.example.com;www.mailarchiver.example.com`. **Wichtig**: Verwenden Sie `*` nicht in Produktionsumgebungen, da dies die Host-Header-Validierung deaktiviert.

#### 🔐 Verschlüsselung von Anmeldedaten im Ruhezustand {#credential-encryption-at-rest}
Anmeldedaten für das Mail-Konto (IMAP-Passwort, M365 Client Secret und MSA OAuth-Token) können in der Datenbank verschlüsselt werden. Der Verschlüsselungsschlüssel wird **außerhalb** der Datenbank aufbewahrt (Umgebungsvariable / Docker Secret), sodass ein Datenbank-Dump allein nicht ausreicht, um die Anmeldedaten zu lesen.

- `Security__CredentialEncryptionKey`: Base64-kodierter 256-Bit (32 Byte) Key-Encryption-Key. Erzeugen Sie einen mit:
  ```bash
  openssl rand -base64 32
  ```
  Setzen Sie den Wert als Umgebungsvariable (empfohlen: `Security__CredentialEncryptionKey` in Ihrer Compose-Datei oder Container-Umgebung). Die Anwendung unterstützt keine Docker Secrets im `_FILE`-Stil — wenn Sie ein Docker Secret verwenden, mounten Sie es und laden Sie dessen Inhalt in der Umgebungsvariable in Ihrem Entrypoint. Committen Sie den Schlüssel niemals in `appsettings.json`. Wenn ein Schlüssel konfiguriert ist, werden Anmeldedaten beim Schreiben verschlüsselt, und ein Hintergrunddienst verschlüsselt einmalig vorhandene Anmeldedaten im Klartext.
- `Security__EncryptAccountCredentials`: Aktiviert oder deaktiviert die Verschlüsselung neuer/aktualisierter Anmeldedatenwerte (true/false). Standard ist `true`. Wenn kein Schlüssel konfiguriert ist, werden Anmeldedaten im Klartext gespeichert und beim Start wird eine Warnung protokolliert — bestehende Installationen sind nicht betroffen, bis ein Schlüssel bereitgestellt wird.
- `Security__CredentialEncryptionBackfill`: Ob der Hintergrunddienst beim Start vorhandene Anmeldedaten im Klartext verschlüsseln soll (true/false). Standard ist `true`. Ohne konfigurierten Schlüssel erfolgt keine Aktion.
- `Security__CredentialEncryptionKeyPrevious`: Optionaler vorheriger Schlüssel, der nur verwendet wird, um mit ihm verschlüsselte Werte zu entschlüsseln (für die Schlüsselrotation). Neue Werte werden immer mit `Security__CredentialEncryptionKey` verschlüsselt.

  > ⚠️ **Schlüsselrotation**: Bewahren Sie nach der Rotation `Security__CredentialEncryptionKeyPrevious` so lange konfiguriert auf, **bis jedes Anmeldedatum neu geschrieben wurde** (z. B. durch Bearbeiten des Kontos oder eine automatische OAuth-Token-Aktualisierung) — bestehende mit dem alten Schlüssel verschlüsselte Werte werden *nicht* automatisch mit dem neuen Schlüssel neu verschlüsselt. Sobald Sie den vorherigen Schlüssel entfernen, wird jedes Anmeldedatum, das noch mit ihm verschlüsselt ist, unlesbar und muss erneut eingegeben werden. Solange er konfiguriert ist, muss er genauso sicher aufbewahrt werden wie der aktuelle Schlüssel.

> ⚠️ **Bewahren Sie den Schlüssel sicher auf**: Ohne den Schlüssel können verschlüsselte Anmeldedaten nicht wiederhergestellt werden und müssen erneut eingegeben werden. Sichern Sie ihn zusammen mit (aber getrennt von) Ihren Datenbank-Sicherungen.
>
> 💡 **Bestehende Installationen**: Aktualisieren Sie sicher — solange kein `Security__CredentialEncryptionKey` gesetzt ist, ändert sich nichts. Setzen Sie den Schlüssel, wenn Sie bereit sind; bestehende Anmeldedaten im Klartext bleiben lesbar und werden im Hintergrund verschlüsselt.

### 🔐 OIDC-Konfiguration {#oidc-configuration}

Für detaillierte Einrichtungshinweise zur OpenID Connect-Authentifizierung lesen Sie den [OIDC Implementation Guide](OIDC_Implementation.md).

#### Grundlegende OIDC-Einstellungen {#basic-oidc-settings}
- `OAuth__Enabled`: OIDC-Authentifizierung aktivieren oder deaktivieren (true/false)
- `OAuth__Authority`: Die OpenID Connect Authority-URL (z. B. https://sts.windows.net/{TENANT-ID}/ für Azure AD)
- `OAuth__ClientId`: Die vom Identity Provider zugewiesene Client ID
- `OAuth__ClientSecret`: Das vom Identity Provider zugewiesene Client Secret
- `OAuth__DisplayName`: Optionaler Anzeigename, der auf der OIDC-Login-Schaltfläche und der Auto-Redirect-Seite angezeigt wird (z. B. `PocketID SSO`). Wenn dieser weggelassen wird, wird die generische Bezeichnung „Login with OAuth“ verwendet.
- `OAuth__ClientScopes__0`: Erster vom Identity Provider angeforderter Scope (openid)
- `OAuth__ClientScopes__1`: Zweiter vom Identity Provider angeforderter Scope (profile)
- `OAuth__ClientScopes__2`: Dritter vom Identity Provider angeforderter Scope (email)
- `OAuth__ResponseMode`: Optionaler Response Mode der Autorisierungsanfrage (`query`, `fragment` oder `form_post`). Standard ist `form_post`, der ASP.NET Core Standard. Setzen Sie dies auf `query` für Anbieter, die `form_post` nicht unterstützen, wie z. B. den Synology SSO Server. Siehe [Provider Compatibility](OIDC_Implementation.md#provider-compatibility).
- `OAuth__AutoApproveUsers`: Neue OIDC-Benutzer automatisch genehmigen, ohne dass eine manuelle Admin-Genehmigung erforderlich ist (true/false). Standard ist `false`.

#### Einstellungen zur Benutzerbereitstellung {#user-provisioning-settings}
- `OAuth__AutoApproveUsers`: Neue OIDC-Benutzer automatisch genehmigen, ohne dass eine manuelle Admin-Genehmigung erforderlich ist (true/false). Standard ist `false`. Wenn aktiviert, werden Benutzer, die sich über den OIDC-Provider authentifizieren, sofort aktiviert und können auf die Anwendung zugreifen. Wenn deaktiviert (Standard), werden neue OIDC-Benutzer als inaktiv erstellt und erfordern eine manuelle Aktivierung durch einen Administrator. Weitere Informationen finden Sie unter [Auto-Approve OIDC Users](OIDC_Implementation.md#auto-approve-oidc-users).
- `OAuth__AdminEmails__0`, `OAuth__AdminEmails__1`, etc.: E-Mail-Adressen, die automatisch als Administratoren bereitgestellt werden sollen. Benutzer mit diesen E-Mail-Adressen werden beim ersten OAuth-Login als aktive Admins erstellt und umgehen den normalen Genehmigungsprozess. Der E-Mail-Abgleich erfolgt unabhängig von Groß- und Kleinschreibung.

#### Einstellungen für passwortlosen Login {#passwordless-login-settings}
- `OAuth__DisablePasswordLogin`: Benutzername/Passwort-Login deaktivieren (true/false). Standard ist `false`. Wenn aktiviert, wird das Passwortformular ausgeblendet **und** der Server lehnt jeden Passwort-POST ab, sodass nur der OAuth-Login verfügbar ist. Erfordert `OAuth__Enabled=true`. Wenn OAuth deaktiviert ist, hat diese Einstellung keine Auswirkung.
- `OAuth__AutoRedirect`: Benutzer automatisch zum OAuth-Provider weiterleiten (true/false). Standard ist `false`. Erfordert, dass `OAuth__DisablePasswordLogin` auf `true` gesetzt ist. Benutzer sehen einen kurzen Ladebildschirm, bevor sie weitergeleitet werden.

#### Beispiel: Vollständige OIDC-First-Konfiguration {#example-full-oidc-first-configuration}
```yaml
environment:
  - OAuth__Enabled=true
  - OAuth__Authority=https://login.microsoftonline.com/YOUR_TENANT_ID/v2.0
  - OAuth__ClientId=your-client-id
  - OAuth__ClientSecret=your-client-secret
  - OAuth__DisplayName=PocketID SSO
  - OAuth__ClientScopes__0=openid
  - OAuth__ClientScopes__1=profile
  - OAuth__ClientScopes__2=email
  - OAuth__DisablePasswordLogin=true
  - OAuth__AutoRedirect=true
  - OAuth__AutoApproveUsers=true
  - OAuth__AdminEmails__0=admin@example.com
  - OAuth__AdminEmails__1=manager@example.com
```

## 🔐 Kestrel HTTPS Konfiguration (Optional) {#kestrel-https-configuration-optional}

Obwohl die Anwendung über einen Reverse-Proxy mit HTTPS aufgerufen werden soll, können Sie auch den Kestrel-Webserver so konfigurieren, dass er SSL/TLS-Zertifikate verwendet. Dies bietet eine End-zu-Ende-Verschlüsselung zwischen dem Reverse-Proxy und dem Anwendungskontainer.

### Konfigurationsschritte {#configuration-steps}

1. **Generieren oder erhalten Sie ein SSL-Zertifikat** im PFX-Format (z. B. `localhost.pfx`)

2. **Fügen Sie die folgenden Umgebungsvariablen** zu Ihrem `docker-compose.yml` für den `mailarchive-app`-Dienst hinzu:

```yaml
environment:
  # Kestrel HTTPS Settings
  - Kestrel__Endpoints__Http__Url=http://0.0.0.0:5000
  - Kestrel__Endpoints__Https__Url=https://0.0.0.0:5001
  - Kestrel__Endpoints__Https__Certificate__Path=/https/localhost.pfx
  - Kestrel__Endpoints__Https__Certificate__Password=MyPassword
```

3. **Aktualisieren Sie das Port-Mapping** im `mailarchive-app`-Dienst:

```yaml
ports:
  - "5000:5000"
  - "5001:5001"  # HTTPS port
```

4. **Fügen Sie ein Volume-Mapping** für das Zertifikat hinzu:

```yaml
volumes:
  - ./data-protection-keys:/app/DataProtection-Keys
  - ./certs:/https  # Certificate directory
```

5. **Platzieren Sie Ihre Zertifikatsdatei** (z. B. `localhost.pfx`) im `./certs`-Verzeichnis auf Ihrem Host-System.

### Erklärungen zu den Umgebungsvariablen {#environment-variable-explanations}

- `Kestrel__Endpoints__Http__Url`: HTTP-Endpunkt-URL (Standard: http://0.0.0.0:5000)
- `Kestrel__Endpoints__Https__Url`: HTTPS-Endpunkt-URL (Standard: https://0.0.0.0:5001)
- `Kestrel__Endpoints__Https__Certificate__Path`: Pfad zur PFX-Zertifikatsdatei innerhalb des Containers
- `Kestrel__Endpoints__Https__Certificate__Password`: Passwort für die PFX-Zertifikatsdatei

> 💡 **Hinweis**: Diese Konfiguration ist optional. Wenn Sie einen Reverse-Proxy mit HTTPS verwenden (empfohlen), kann die Kommunikation zwischen dem Reverse-Proxy und der Anwendung per HTTP erfolgen. Für maximale Sicherheit in sensiblen Umgebungen möchten Sie jedoch möglicherweise auch HTTPS auf Kestrel aktivieren, um den gesamten Kommunikationspfad zu verschlüsseln.

## 🔑 Secrets Management für die Produktion {#secrets-management-for-production}

Das Hardcodieren sensibler Daten wie Datenbankpasswörter, Admin-Anmeldedaten und OAuth-Client-Secrets direkt in `docker-compose.yml` stellt ein Sicherheitsrisiko dar, insbesondere wenn die Datei in die Versionsverwaltung übernommen wird. Der empfohlene Ansatz besteht darin, diese Werte in eine `.env`-Datei auszulagern, die Docker Compose automatisch lädt.

### 📄 Die `.env`-Datei {#the-env-file}

Erstellen Sie eine `.env`-Datei im selben Verzeichnis wie Ihre `docker-compose.yml` mit folgendem Inhalt:

```env
# Database
POSTGRES_PASSWORD=YourSecureDBPassword123!

# Admin Account
AUTH_USERNAME=admin
AUTH_PASSWORD=YourSecureAdminPassword456!

# OIDC / OAuth Secrets
OAUTH_CLIENT_SECRET=YourOAuthClientSecret

# Credential Encryption at Rest (generate with: openssl rand -base64 32)
CREDENTIAL_ENCRYPTION_KEY=YourBase64Encoded32ByteKey

# Kestrel HTTPS (optional)
KESTREL_CERT_PASSWORD=YourCertPassword
```

**Wichtig**: Docker Compose liest die `.env`-Datei automatisch aus demselben Verzeichnis — Sie müssen sie **nicht** manuell referenzieren. Alle in `.env` definierten Variablen sind in `docker-compose.yml` über die `${VARIABLE_NAME}`-Syntax verfügbar.

### 🐳 Angepasste `docker-compose.yml` {#adapted-docker-composeyml}

Die `docker-compose.yml` aus den Installationsschritten sollte so angepasst werden, dass Platzhalter anstelle von hardcodierten Secrets verwendet werden:

```yaml
services:
  mailarchive-app:
    image: s1t5/mailarchiver:latest
    restart: always
    environment:
      # Database Connection
      - ConnectionStrings__DefaultConnection=Host=postgres;Database=MailArchiver;Username=mailuser;Password=${POSTGRES_PASSWORD}

      # Authentication Settings
      - Authentication__Username=${AUTH_USERNAME}
      - Authentication__Password=${AUTH_PASSWORD}
      # ... other settings remain unchanged ...

      # OIDC Configuration
      - OAuth__ClientSecret=${OAUTH_CLIENT_SECRET}

      # Credential Encryption at Rest
      - Security__CredentialEncryptionKey=${CREDENTIAL_ENCRYPTION_KEY}
    # ... ports, volumes, networks ...

  postgres:
    image: postgres:17-alpine
    restart: always
    environment:
      POSTGRES_DB: MailArchiver
      POSTGRES_USER: mailuser
      POSTGRES_PASSWORD: ${POSTGRES_PASSWORD}
    # ... volumes, networks ...
```

### 📋 `.env.example`-Vorlage für Administratoren {#envexample-template-for-administrators}

Erstellen Sie eine `.env.example`-Datei in Ihrem Repository, die als Vorlage für andere Administratoren dient. Sie enthält Platzhalterwerte und Dokumentation, aber **keine echten Secrets**:

```env
# ============================================
# Mail Archiver - Environment Configuration
# ============================================
# Copy this file to .env and fill in your values.
# Never commit the actual .env file to version control!

# --- PostgreSQL ---
POSTGRES_PASSWORD=change_me_db_password

# --- Admin Account ---
AUTH_USERNAME=admin
AUTH_PASSWORD=change_me_admin_password

# --- OIDC / OAuth ---
OAUTH_CLIENT_SECRET=change_me_client_secret

# --- Credential Encryption at Rest ---
# Generate with: openssl rand -base64 32
CREDENTIAL_ENCRYPTION_KEY=change_me_base64_32_byte_key

#...and so on
```

### ✅ Best Practices {#best-practices}

- **Verwenden Sie `.env.example` als Vorlage**
- **Setzen Sie strenge Dateiberechtigungen** — Beschränken Sie den Zugriff auf die `.env`-Datei:
  ```bash
  chmod 600 .env
  ```
- **Verwenden Sie starke Passwörter** — Generieren Sie lange, zufällige Passwörter (mindestens 16 Zeichen) mit einer Mischung aus Buchstaben, Zahlen und Sonderzeichen.
- **Beschränken Sie den Zugriff auf die `.env`-Datei** — Nur der Benutzer, der Docker Compose ausführt, sollte Leseberechtigungen für die `.env`-Datei haben.

## 🔒 Sicherheitsnotizen {#security-notes}

- Verwenden Sie starke Passwörter und ändern Sie Standard-Anmeldedaten. Passwörter sollten mindestens 12 Zeichen lang sein und eine Mischung aus Großbuchstaben, Kleinbuchstaben, Zahlen und Sonderzeichen enthalten. Vermeiden Sie die Verwendung von gängigen Wörtern oder leicht zu erratenden Informationen.
- Erwägen Sie die Implementierung von HTTPS mit einem Reverse Proxy in der Produktionsumgebung
- Regelmäßige Sicherungen der PostgreSQL-Datenbank werden empfohlen. Detaillierte Verfahren zur Sicherung und Wiederherstellung finden Sie im [Backup and Restore Guide](BackupRestore.md).
