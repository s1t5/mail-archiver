# 🛠️ Navodila za nastavitev Mail Archiverja {#mail-archiver-setup-guide}

[← Nazaj na indeks dokumentacije](index.md)

## 📋 Pregled {#overview}

Ta vodič nudi podrobna navodila za nastavitev aplikacije Mail Archiver z uporabo Docker Compose.

## 🛠️ Predposemni pogoji {#prerequisites}

- [Docker](https://www.docker.com/products/docker-desktop)
- [Docker Compose](https://docs.docker.com/compose/install/)

## 🚀 Koraki namestitve {#installation-steps}

1. Namestite predposevno programsko opremo na svoj sistem.

2. Ustvarite datoteko `docker-compose.yml` z naslednjo vsebino:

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

      # MCP Server Settings (Model Context Protocol for AI agents, read-only, disabled by default)
      - Mcp__Enabled=false
      - Mcp__AllowAttachmentDownloads=true
      - Mcp__DefaultPageSize=20
      - Mcp__MaxResults=100
      - Mcp__MaxAttachmentBytes=10000000
      - Mcp__AllowMessageDownloads=true
      - Mcp__MaxMessageBytes=10000000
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

3. Uredite konfiguracijo baze podatkov v `docker-compose.yml` in nastavite varno geslo v spremenljivi `POSTGRES_PASSWORD` in `ConnectionString`.

4. Če želite uporabljati avtentikacijo (kar se močno priporoča), definirajte `Authentication__Username` in `Authentication__Password`, ki se uporabljata za uporabnika administratorja.

5. Prilagodite okoljsko spremenljivo `TimeZone__DisplayTimeZoneId`, da ujemate vašo izbrano časovno // l(:, v privzeto je "Etc/UCT"). Uporabite lahko katerikoli identifikator IANA časovnega pasovnika (npr. "Europe/Berlin", "Asia/Tokyo").

6. Po želji konfigurirajte okoljske spremenljive vrednosti `Logging__LogLevel` za nadzor podrobnosti dnevniških zapisov aplikacije. Za razpoložljive možnosti preberite razdelek Nastavitve beleženja (Logging Settings) spodaj.

7. Konfigurirajte obratni proxy po svoji izbiri s https in avtentikacijo za zagotavljanje varnega dostopa do aplikacije.

> ⚠️ **Pozor**: Sama aplikacija ne zagotavlja zaščitenega dostopa prek https! Nastaviti jo je zagotovo preko obratnega proxyja!

8. Začetni zagon kontejnerjev:
```bash
docker compose up -d
```

9. Ponovni zagon kontejnerjev:
```bash
docker compose restart
```

10. Dostop do aplikacije

11. Prijavite se s svojimi definiranimi podatki za prijavo in dodajte svoje prvo e-poštno račun:
   - Pojdite v razdelek "Email Accounts"
   - Kliknite "New Account"
   - Vnesite podrobnosti o svojem strežniku in podatke za prijavo
   - Shrani in začnite z arhiviranjem!
   - Če želite, ustvarite druge uporabnike in dodelite račune.

## 📚 Objašnila okoljskih spremenljivk {#environment-variable-explanations}

### 🗄️ Povezava z bazo podatkov {#database-connection}
- `ConnectionStrings__DefaultConnection`: Povezovalni niz za PostgreSQL bazo podatkov. Po potrebi spremenite vrednosti `Host`, `Database`, `Username` in `Password`.

### 🔐 Nastavitve avtentikacije {#authentication-settings}
- `Authentication__Username`: Uporabniško ime za administrativni račun.
- `Authentication__Password`: Geslo za administrativni račun.
- `Authentication__SessionTimeoutMinutes`: Čas izteka seance v minutah. To velja za nepermanentno piškotno datoteko za prijavo; uporabniki, ki ob prijavi označijo **Remember Me**, prejmejo namesto tega permanentni piškot, ki velja 7 dni. Več na strani [User Management → Remember Me](UserManagement.md#staying-signed-in-the-remember-me-checkbox).
- `Authentication__CookieName`: Ime piškotka za avtentikacijo.
- `Authentication__CookieSameSite`: Konfigurira atribut SameSite za piškotke za avtentikacijo, seanse in zaščito pred CSRF. Veljavne vrednosti so:
  - `Strict` (privzeto): Maksimalna varnost. Piškotki se pošljejo le ob zahtevah istega mesta (same-site). To lahko povzroči težave pri navigaciji v aplikacijo iz zunanjih povezav (npr. klik na povezavo z druge spletne strani), saj obstoječa seansa ne bo prepoznana.
  - `Lax`: Priporočljivo pri uporabi obversenega proxyja. Piškotki se pošljejo ob navigacijah na najvišji ravni (top-level) in zahtevah istega mesta, kar uporabnikom omogoča sledenje zunanjim povezavam do aplikacije, hkrati pa ohranja zaščito pred CSRF za POST zahteve.
  - `None`: Piškotki se pošljejo pri vseh zahtevah. Zahteva HTTPS in atribut `Secure`. Uporabite to le, če imate specifične zahteve glede čezstranskega (cross-site) komuniciranja in razumete varnostne posledice.

### 🔌 Nastavitve REST API {#rest-api-settings}
Izbirna REST API v okolju samo za branje je **privzeto onemogočen**. Za celoten priročnik poglejte [REST API guide](API.md).
- `Api__Enabled`: Glavno stikalo za REST API v okolju samo za branje (privzeto `false`). Ko je `false`, vsi `/api/*` poti vrnejo `404`.
- `Api__AllowAttachmentDownloads`: Omogoči prenos bajt prilog preko API-ja (privzeto `true`). Ko je `false`, endpoint za priloge vrne `403`.
- `Api__AllowMessageDownloads`: Omogoči prenos celotnih sporočil preko API-ja, tako ponovno sestavljenega `/eml` kot originalnega `/raw` (privzeto `true`). Ko je `false`, oba endpointa vrneta `403`. Celotno sporočilo vsebuje svoje priloge, zato morata biti **obe** to stikalo in `Api__AllowAttachmentDownloads` nastavljena na `true`; izklop kakršnega koli od obseh onemogoči oba endpointa.
- `Api__EnableSwaggerUi`: Razpoložljivost Swagger UI na `/apidocs` in OpenAPI dokumenta na `/apidocs/spec/v1.json` (privzeto `true`). Oba zahtevata prijavljeno sesijo v brskalniku.
- `Api__DefaultPageSize`: Privzeta velikost strani za listovne endpointe, ko ni navedena (privzeto `20`).
- `Api__MaxPageSize`: Največja dovoljena velikost strani; večji zahtevki bodo omejeni (privzeto `100`).
- `Api__RateLimitPerMinute`: Budžet zahtevkov v fiksnem oknu na ključ API na minuto (privzeto `120`).

### 🤖 Nastavitve MCP strežnika {#mcp-server-settings}
Neobvezen MCP (Model Context Protocol) strežnik omogoča isti dostop do e-pošte samo za branje kot REST API AI agentom preko Streamable HTTP prenosa. **Privedeno je onemahnjen**. Za celovit hram za več informacij poglejte [vodnik MCP](MCP.md). MCP ponovno uporablja prav enake API ključe kot REST API (`ma_...` nosilne tokove) in isto omejevanje dostopa na uporabniško raven.
- `Mcp__Enabled`: Glavno stikalo za MCP strežnik (privzeto `false`). Ko je `false`, končnica `/mcp` vrne `404`.
- `Mcp__AllowAttachmentDownloads`: Naj dovoli orodju `get_attachment`, da vrne bajte prilog (privzeto `true`). Ko je `false`, orodje vrne napako.
- `Mcp__DefaultPageSize`: Privzeta velikost strani, ki jo uporablja `search_emails`, ko klicatelj izpusti `pageSize` (privzeto `20`).
- `Mcp__MaxResults`: Zgornja meja velikosti strani za `search_emails`; večje vrednosti bodo omejene (privzeto `100`).
- `Mcp__MaxAttachmentBytes`: Maksimalna velikost priloge (v bajtih), ki jo bo orodje `get_attachment` vrnilo neposredno kot base64; večje priloge bodo zavrnjene (privzeto `10000000` ≈ 10 MB).
- `Mcp__AllowMessageDownloads`: Naj dovoli orodjem `get_email_eml` in `get_email_raw`, da vrneta celotna sporočila (privzeto `true`). Ko je `false`, orodja vrnejo napako. Celotno sporočilo vsebuje svoje priloge, zato morata biti **obe** to stikalo in `Mcp__AllowAttachmentDownloads` nastavljena na `true`; izklop bilo katerega od obeh onemogoči oba orodja.
- `Mcp__MaxMessageBytes`: Maksimalna velikost sporočila (v bajtih), ki jo bosta orodja `get_email_eml` in `get_email_raw` vrnila neposredno; večja sporočila bodo zavržena (privzeto `10000000` ≈ 10 MB).
- `Mcp__RateLimitPerMinute`: Budžet zahtev s fiksno oknom na minuto na API ključ (privzeto `120`).

### 📨 Nastavitve MailSync {#mailsync-settings}
- `MailSync__IntervalMinutes`: Interval v minutah med sinhronizacijo e-pošte. To je globalni privzeto vrednost; vsak račun lahko to prepiše posamezno na strani Za ustvarjanje/urejanje (pustite prazno, da uporabite to privzeto vrednost).
- `MailSync__FullSyncIntervalHours`: Po unwanted globalna privzeta vrednost za samodejne popolne ponovne sinhronizacije v urah. Če ni nastavljena (privzeto), se ne izvaja nobena samodejna popolna sinhronizacija, razen če je na strani Za ustvarjanje/urejanje nastavljena vrednost `FullSyncIntervalHours` za posamezen račun. Vrednosti za posamezne račune prepišejo to globalno privzeto vrednost.
- `MailSync__TimeoutMinutes`: Čas izteka sinhronizacije za posamezen račun v minutah. Sinhronizacija, ki traja dlje, se ustavi pri naslednji meji sporočila, ohrani svoje kontrolne točke in nadaljuje pri naslednjem zagonu; opravilo se prijavi kot `Timed Out` in `LastSync` se ne napreduje. Velja le za načrtovane sinhronizacije; sinhronizacija, začeta iz uporabniškega vmesnika (ročna sinhronizacija ali popolna ponovna sinhronizacija), teče brez časovnega omejitve. `0` (privzeto) ali kakršna koli nepozitivna vrednost pomeni brez časovnega omejitve. Pred nadgradnjo pregledajte vrednost, če sinhronizirate velike nabiralnike. Več v [Synchronization.md](Synchronization.md#-stopping-a-sync-early).
- `MailSync__ConnectionTimeoutSeconds`: Čas izteka povezave za IMAP povezave v sekundah.
- `MailSync__CommandTimeoutSeconds`: Čas izteka ukaz za IMAP ukaze v sekundah.
- `MailSync__AlwaysForceFullSync`: Ali naj vedno izsilite popolno sinhronizacijo (true/false).
- `MailSync__IgnoreSelfSignedCert`: Ali naj ignorira samodejno podpisana certifikata (true/false).
- `MailSync__MaxConcurrentSyncs`: Koliko sinhronizacij računov lahko teče hkrati. Privzeto `1` (sekvencialno, navzdolno združljivo). Razporejevalnik polnila prazne prostore, ko ti postanejo prosti, namesto da bi čakal na celotno paketo, zato en počasen nabiralnik ne zadržuje več ostalih. Povečajte za hkrati sinhronizirati več računov — upoštevajte omejitve števila zahtev ponudnikov in uporabo lokalnih virov. Več v [Synchronization.md](Synchronization.md#-how-accounts-are-scheduled).
- `MailSync__InterAccountDelaySeconds`: Po unwanted zakasnitev v sekundah, ki se uporabi ob koncu vsake naloge sinhronizacije računa. Privzeto `0` (brez zakasnitve). Uporabno za izogibanje kratkim udarcem ob začetku, ko je `MaxConcurrentSyncs > 1`.
- `MailSync__MaxIssuesPerKind`: Koliko težav vsakega pomena si opravilo za sinhronizacijo zapomni za stran računa. Neuspešni mapi, manjkajoče mapi in neuspešna sporočila imajo ločeno omejitev (budget), zato množica ene vrste ne lahko iztisne ostalih iz pregleda; vse zraven omejitve se šteje namesto shranjivanja. Privzeto `20`. `0` izklopi podrobnosti in pusti le številke. Več v [Synchronization.md](Synchronization.md#-observing-the-sync).
- `MailSync__GlobalExcludedFolders__<n>`: Mapi, izključene iz sinhronizacije za **vsak** račun, poleg seznama izključenih map vsakega računa. Privzeto prazno, zato obstoječe nastavitve niso ovirane. Oba seznama sta **dodajanje na drugega** — mapa se preskoči, če ustreza kateremukoli izmed njima — in oba uporabljata iste pravila ujemanja: natančno ujemanje celotne poti, natančno ujemanje imena mape, ujemanje z koncem poti (tako `Drafts` tudi ujema `INBOX/Drafts` in `INBOX.Drafts`) in vse pod mapo, ki jo vnos navede, ko je `MailSync__ExcludeSubfolders` vklopljen. Ujemanje je nepomembno glede na velikost črk. Uporabno pri uvozu številnih nabiralnikov z ist same strežnika, kjer je alternativa vzdrževanje identičnega seznama izključitev na vsakem računu. Po privzetku nobena mapa ni izključena; katera imena je smiselno navesti, je odvisno od strežnika in njegovega jezika. Primer za drevo nabiralnika, ki vsebuje tudi mape za koledar in kontakte:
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
- `MailSync__ExcludeSubfolders`: Ali izključitveni vnos pokriva tudi mape pod tisto, ki jo navaja. Velja tako za seznam za posamezen račun kot za tistega po celotni namestitvi, in za oba ponudnika. Privzeto `false`, kar ustreza vedenju pred tem, ko ta možnost ni obstajala: vnos `Deleted Items` ujema le to mapo, drevo pa se izmakne arhivu z navedenjem njegove korenine in vsake mape pod njo. Nastavite na `true`, da vnos zajame tudi drevo pod njim — vnos `Deleted Items` nato tudi zadrži `Deleted Items/2024` in preostanek tiste veje zunaj arhiva. Pravilo se navezuje na ločevalec poti, zato prevzame celotne mape in nikoli del imena: `Archive` pokriva `Archive` in `Archive/Team`, in pusti mapo e-pošte z imenom `Team Archive Review` nedotikljivo. Tudi `.` šteje kot ločilnik, na enak način kot ga obravnava pravilo konca poti.

### 📧 Nastavitve shranjevanja originalnih sporočil {#original-message-storage-settings}

Privzeto arhiv ohranja le razčlenjene dele e-pošte, zato je izvoženo `.eml`
rekonstrukcija: kodiranja prenosa, MIME meje in prepogibanje zaglavij se razlikujejo od
prejetega sporočila, DKIM podpisi pa niso več veljavni. S `RawMessages:Enabled` se
shranijo tudi popolni originali.

| Parameter | Default | Namen |
|-----------|---------|---------|
| `RawMessages__Enabled` | `false` | Shranite original vsake novo arhivirane e-pošte. |
| `RawMessages__Storage` | `postgres` | Kje se nahajajo bajti: `postgres` ali `filesystem`. |
| `RawMessages__MaxMessageSizeMb` | `50` | Večja sporočila se arhivirajo brez svojih originalov. `0` = brez omejitve. |
| `RawMessages__IncludeGraph` | `true` | Shranjujte originale tudi za Microsoft 365 (Graph) račune. |
| `RawMessages__FileSystem__BasePath` | `RawMessages` | Direktorij za datoteke sporočil. Mora kazati na zmontiran volumen v Dockerju. |
| `RawMessages__FileSystem__ShardDepth` | `2` | Stopnja direktorijev, na katerih je razpršen ID e-pošte. |
| `RawMessages__FileSystem__VerifyChecksumOnRead` | `true` | Preverite SHA-256 ob vsakem prenosu. |
| `RawMessages__FileSystem__OrphanCleanupEnabled` | `true` | Odstranite datoteke sporočil, na katere se nobena e-pošta ne nanaša. |
| `RawMessages__FileSystem__OrphanCleanupIntervalHours` | `24` | Kako pogosto se izvaja to čiščenje. |
| `RawMessages__FileSystem__OrphanCleanupGraceHours` | `24` | Datoteke, ki so mlajše od tega, se nikoli ne odstranijo. |
| `RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds` | `300` | Zamika pred prvim čiščenjem po zagonu, da se uvoz, ki še vedno piše, ne zbriše. |

!!! warning "Površina za datoteke potrebuje zmontiran volumen"
    S `RawMessages__Storage=filesystem` se datoteke sporočil nahajajo zunaj baze podatkov.
    Brez bind montaže bodo ostale v zapisljivem sloju kontejnerja in bodo izgubljene ob
    naslednji ponovni izdelavi kontejnerja, medtem ko vrstki v bazi podatkov preživijo.
    Zabeležite direktorij skupaj z izvozom baze podatkov.

Za celoten opis poglejte **[Original Message Storage](RawMessages.md)**: kje se poslužuje
original, podporjene sisteme za shranjevanje, kako premakniti obstoječa sporočila med njimi
s `--migrate-raw-storage` in kaj morate zalegati.

### 📈 Nastavitve spremljanja {#monitoring-settings}

| Parameter | Default | Namen |
|-----------|---------|---------|
| `Health__SyncStaleMinutes` | `0` | Omogućeni računi, ki so starejši od tega, povzročijo `/api/v1/health` poročilo `Degraded`. `0` onemogoči preverjanje. |
| `Metrics__Enabled` | `false` | Omogoči končališče (endpoint) za Prometheus metriko in njegov zmanjševalni zgolj (refresh loop). |
| `Metrics__RefreshMinutes` | `5` | Kako pogosto se znova zgradi posnetek (snapshot) metrik. Vrednosti pod 1 se dvignejo na 1. |

Končališča za stanje (health) in metriko zahtevajo admin API ključ in `Api__Enabled=true`.
Preverjanje življenja (liveness check) samega kontejnerja je brez avtentikacije in ne zahteva konfiguracije. Za končališča, imena metrik, konfiguracijo Prometheus in Docker preverjanje zdravja (health check) poglejte **[Health and Metrics](Monitoring.md)**.

### 📤 Nastavitve BatchRestore {#batchrestore-settings}
- `BatchRestore__AsyncThreshold`: Število e-poštnih sporočil, ki sproži asinkrono obdelavo.
- `BatchRestore__MaxSyncEmails`: Največje število e-poštnih sporočil za sinhrono obdelavo.
- `BatchRestore__MaxAsyncEmails`: Največje število e-poštnih sporočil za asinkrono obdelavo.
- `BatchRestore__SessionTimeoutMinutes`: Čas izteka seje za paketno obnavo (batch restore) v minutah.
- `BatchRestore__DefaultBatchSize`: Privzeta velikost paketa za operacije z e-pošto.

### 🏢 Nastavitve upravljanja s sklopami (Tenant Management) {#tenant-management-settings}
- `TenantManagement__MaxSelectedMailboxes`: Največja številka poštovnih predalov, ki jih je mogoče dodati v enotni operaciji upravljanja s sklopami. Privzeto je `1000`. To vrednost povečajte za zelo velike sklope ali jo zmanjšajte, da preprečite nenamerno masovno uvoz. Ko je limit presežen, je operacija zavrnjena z napako pri preverjanju in računi niso ustvarjeni. Za podrobnosti poglejte [M365 Tenant Import Guide](M365TenantImport.md).

### 🐄 Nastavitve Mailcow {#mailcow-settings}
- `Mailcow__MaxSelectedMailboxes`: Najvišje število poštovnih predalov, ki jih je lahko pripravilo v enem samem izvajanju aktivacije Mailcow. Privzeta vrednost je `1000`. Znižajte jo, da preprečite nenamerno masovno zagotavljanje, ali jo povečajte za velike primereke. Ko je omejitev presežena, računi niso ustvarjeni. Za podrobnosti poglejte [Mailcow Instances](Mailcow.md).
- Integracija Mailcow dodatno zahteva `Security__CredentialEncryptionKey` (glejte [Security Settings](#-security-settings)). Povezovanje primereka in aktivacija poštovnih predalov sta zavrnjena, če je šifriranje poverilnic onemogočeno, zato API ključ in ustvarjena gesla aplikacij ne smejo biti nikoli shranjena kot navadno besedilo.
- Za odhodni dostop je potreben dostop do Mailcow HTTPS API in do IMAP gostitelja prek TLS (običajno port `993`).

### 📦 Nastavitve BatchOperation {#batchoperation-settings}
- `BatchOperation__BatchSize`: Velikost paketa (batch size) za operacije z e-pošto.
- `BatchOperation__PauseBetweenEmailsMs`: Premor med posameznimi e-poštnimi sporočili v milisekundah.
- `BatchOperation__PauseBetweenBatchesMs`: Premor med paketi v milisekundah.

### 📤 Nastavitve za Offload {#offload-settings}
Nastavitve za [date-windowed offload](Offload.md). Vse privzeto nastavitve ponovijo vedenje, ki ga je aplikacija imela, preden je ta funkcija obstajala, zato namestitev, ki ne konfigurira tega dela, ni odvetovana.
- `Offload__MaxConcurrentJobs`: Koliko oprav (restore ali offload) lahko teče hkrati. Privzeto je `1`, kar ohranja strogo serijsko obdelavo, ki jo je vrstica oprav vedno uporabljala. Največ ena oprav za ciljno poštovno predal lahko teče ne glede na to vrednost.
- `Offload__PrefetchMaxMessages`: Zgornja meja za število sporočil, ki se indeksirajo iz ciljnega poštnega predala za zaznavanje dvolikov. Privzeto je `500000`. Nad to vrednostjo se preverjanje oz narrows na eno mapo in zabeleži, da je obseg zmanjšan.
- `Offload__ExcludedSourceFolders__0`, `__1`, ...: Map v viru, ki se nikoli ne offloadujejo, ki se ujamejo pred preimenovanjem in pokrivajo podmape. Privzeto so prazni.
- `Offload__FolderRenameMap__<SourceFolder>`: Prepiše začetne dele poti mape v viru, na primer `Offload__FolderRenameMap__Sent Items=Sent`. Privzeto je prazno.
- `Offload__MarkAsSeen`: Ali je dodano pošto označeno kot prebrano. Privzeto je `true`, kar ustreza obstoječemu vedenju pri obnovi (restore).

Obes nastavitve map sta namerno prazni: prepisovanje ali izbris map brez vprašanja bi presenetilo vsakogar, ki že uporablja pot za obnovo. Zato tečaj brez konfiguracije migrirá vse, vključno s spam mapami, in ustvari ikinci niz posebnih map poleg map samega cilja.

### 📊 Nastavitve sledenja širini pasovne hrbati {#bandwidth-tracking-settings}
- `BandwidthTracking__Enabled`: Omogoči ali onemogoči sledenje širini pasovne hrbati za obdelavo omejitev hitrosti IMAP (true/false). Privzeto je `false`. Ko je funkcija omogočena, sistem sledi porabi pasovne hrbati na račun in lahko zaustavi sinhronizacijo, ko so dosežene omejitve ponudnika. Za podrobne informacije si oglejte [Rate Limit Handling](RateLimitHandling.md).
- `BandwidthTracking__DailyLimitMb`: Dnevna omejitev prenosov v megabitih na račun. Privzeto je `25000` (25 GB). Za ponudnike z omejitvami pasovne hrbati to nastavite tako, da ustreza njihovi omejitvi hitrosti (npr. `2500` za ponudnike z dnevno omejitvijo okoli ~2500 MB). Sistem bo ustavil sinhronizacijo, ko bo dosežena ta omejitev.
- `BandwidthTracking__WarningThresholdPercent`: Delež dnevne omejitve, pri katerem se zabeležijo opozorilna sporočila. Privzeto je `80`. Ko poraba pasovne hrbati doseže ta odstotek, se zabeležejo opozorila, da bi pomagali spremljati približevanje omejitvam.
- `BandwidthTracking__PauseHoursOnLimit`: Število ur za zaustavitev sinhronizacije, ko je dosežena dnevna omejitev. Privzeto je `24`. Po tem obdobju se zastavka za omejitev samodejno odstrani in sinhronizacija nadaljuje.
- `BandwidthTracking__TrackUploadBytes`: Ali slediti tudi širini pasovne hrbati pri vzponu podatkov (true/false). Privzeto je `false`. Večina IMAP ponudnikov omejuje le prenose, zato to običajno ni potrebno.

### 🎯 Nastavitve izbire {#selection-settings}
- `Selection__MaxSelectableEmails`: Največ number e-poštnih sporočil, ki jih je mogoče izbrati hkrati.

### 👁️ Nastavitve ogleda (Zasebnost in prikaz) {#view-settings-privacy-display}
- `View__DefaultToPlainText`: Nadzoruje privzeto brezgotovinski način ogleda e-pošte za preprečevanje sledenja in varovanje zasebnosti (true/false). Privzeto je `false`.
  - Ko je nastavljeno na `true`: E-pošta se privzeto odpre v besedilnem načinu (plain-text), kar preprečuje samodejno nalaganje sledilnih pikselov, zunanjih slik in spletnih žarilnikov. To je priporočljivo za uporabnike, ki skrbi za sledenje e-pošte in zasebnost.
  - Ko je nastavljeno na `false`: E-pošta se privzeto odpre v HTML načinu in prikazuje oblikovano e-pošto z slikami in slogi.
  - Uporabniki lahko med HTML in besedilnim prikazom preklapljajo z gumbom na strani s podrobnostiami e-pošte (vidno le, ko sta na voljo oba formata).
  - Povezava "Full View" upošteva trenutno izbran način ogleda.

- `View__BlockExternalResources`: Blokira zunanje vire (oddaljene slike, zunanje CSS z immensely, zunanje skripte, spletne police itd.) v HTML prikazih e-pošte za preprečevanje sledenja in izboljšanje zasebnosti (true/false). Privzeto je `false`.
  - Ko je nastavljeno na `true`: Zunanji viri so pri prikazovanju HTML e-pošte filtrirani. Prikazuje se le vsebina v liniji in data URIs (vključno z vključitvami prilog prek referenc `cid:`).
  - Ko je nastavljeno na `false`: HTML e-pošta se prikazuje z vsemi njenimi prvotnimi zunanjimi viri.
  - **Pomembno**: Ta nastavitev vpliva le na **prikaz** e-pošte. Arhivirana e-pošta je v bazi podatkov shranjena popolnoma neposredno, brez sprememb, z vsemi prvotnimi vsebino.
  - Blokirani viri vključujejo:
    - Oddaljene slike (sledilni pikseli, zunanje slike, shranjene na strežnikih)
    - Zunanje CSS z immensely
    - Zunanje police prek @font-face
    - Zanje uvožanje CSS prek @import
    - Zunanje slike za ozadje
  - dovoljeni viri:
    - V liniji vključene slike, vključene kot data: URIs
    - V liniji vključene priloge, navedene prek cid: URIs
    - V liniji vključeni CSS slogi in oznake sloga (style tags)
  - Ta nastavitev deluje neodvisno od `DefaultToPlainText` in zagotavlja dodatno plast zaščite zasebnosti pri ogledu HTML e-pošte.

### 📊 Nastavitve nadzorne plošče {#dashboard-settings}
- `Dashboard__ShowDirectionSplits`: Ali kartice številnic vključujejo svoje dele za prejemno in pošiljateljsko korespondenco, kartica računa pa število različnih domen. Privzeto je `true`. Če nastavite na `false`, se te številke ne izračunajo, temveč so namesto izračunavanja le skrite: številniki prikazujejo navadno število, število prilog pa ne izvaja združevanja z e-pošto, na katero je navezano, kar predstavlja eno zapyt, ki ga ti deli dodajo.
- `Dashboard__SelectablePeriods`: Ali grafi na nadzorni plošči ponujajo ločljivost, obdobje in puščice za njihovo premikanje. Privzeto je `true`. Če nastavite na `false`, grafi prikazujejo zadnjih dvanajst mesecev po mesecih in pošiljatelje celotnega arhivov, končnica grafa pa odgovarja, kot da ne bi obstajala, najstarejši datum pošiljanja pa ni iskan.
- `Dashboard__CacheSeconds`: Kako dolgo so izračunana statistična podatki nadzorne plošče (skupna števila s razdelitvijo na prejemno in pošiljateljsko korespondenco, števila na račun, serije grafov, najpogostejši pošiljatelji, nedavni e-poštni sporočili, velikost baze podatkov) shranjeni v predpomnilniku strežnika v spominu. Privzeto je `60` sekund. Nastavite na `0`, da onemogočite predpomnilnik in vedno ponovno izračunate statistiko. Vsaka izbira ločljivosti in obdobja za graf je predpomniljena posebej, zato nadzorna plošča, ki se preključa med izbiralniki, ohranja en zapis za vsako izbiro. Višje vrednosti zmanjšajo obremenitev baze podatkov v velikih okoljih na račun zastarelih številk. Pripadki statusa sinhronizacije, vrednosti shranjevanja in seznam nedavnih e-poštnih sporočil se vedno pridobijo v živo in niso vplivni na ta predpomnilnik.
- `Dashboard__RefreshIntervalMinutes`: Kako pogosto poslužba v ozadju `DashboardStatsRefreshService` ponovno izračuna zahtevne agregacije nadzorne plošče (skupna števila s razdelitvijo na prejemno in pošiljateljsko korespondenco, števila na račun, število domen računov, privzeto serijo grafov z najpogostejšimi pošiljatelji, velikost baze podatkov) v tabelo baze podatkov `DashboardStatsCache`. Pri namestitvah z več milijoni sporočil nadzorna plošča namesto agregiranja celotnega arhivov v poti zahtevka bere te pripravljene vrednosti, kar skrajša prvi nalaganje iz približno 10 sekund na milisekunde. Končnica grafa odgovarja na privzeto izbiro (meseci v obdobju enega leta, prejemni pošiljatelji, trenutno obdobje) iz istega vrstice, zato se ob vrnitvi prikazujejo številke s prvotnega çizanja; vsaka druga izbira se izračuna ob zahtevku in ohrani v zgornjem predpomnilniku v spominu. Privzeto je `15` minut. Nastavite na `0`, da onemogočite osveževanje v ozadju; nadzorna plošča nato ponovno izračuna statistiko v živo (ob še vedno veljavnem predpomnilniku v spominu, kot je navedeno zgoraj). Prikazane vrednosti so lahko za največ konfiguriran interval za zamujanje za dejansko stanje arhivov. Vrstica, izračunana z drugimi vrednostmi `ShowDirectionSplits` ali `SelectablePeriods` kot so trenutne, se ne uporabi; nadzorna plošča izračunava v živo do naslednjega osveževanja.

### 🔄 Nastavitve oprav (Jobs Settings) {#jobs-settings}
- `Jobs__RefreshSeconds`: Kako pogosto se stran s strede oprav (background jobs) samodejno osveži, ko je odprta v zavihku brskalnika. Privzeto je `30` sekund. Nastavite na `0`, da izklopite samodejno osveževanje in ga opravljate ročno. Vsako osveževanje ponovno zgradi stran iz vseh osmih virov oprav, zato pri namestitvah z veliko računov daljši interval zmanjša obremenitev, kar se množi z vsakim odprtim zavihkom na strani.

### 🗃️ Nastavitve Npgsql {#npgsql-settings}
- `Npgsql__CommandTimeout`: Čas izteka za baze podatke v sekundah.

### 📥 Nastavitve nalaganja {#upload-settings}
- `Upload__MaxFileSizeGB`: Maksimalna velikost datoteke za nalaganje v GB.
- `Upload__KeepAliveTimeoutHours`: Čas izteka (keep alive timeout) za nalaganje v urah.
- `Upload__RequestHeadersTimeoutHours`: Čas izteka za glave zahtevka (request headers) v urah.

### 📂 Nastavitve lokalnega uvoza {#local-import-settings}
- `LocalImport__AllowedPaths__0`, `LocalImport__AllowedPaths__1` itd.: Beli seznam lokalnih direktorijev, iz katerih lahko CLI ukaz za uvoz (`--import-mbox`, `--import-eml`) bral datoteke. Vsak vnos je pot znotraj posameznega kontejnerja. Datoteke za uvoz morate z uporabo Docker volumenov zmontirati v eno od teh direktorij. Z умолчанию: `/data/import` (samodejno nastavljeno na `/app/uploads` kot nadomestno).
  - Pri uporabi `docker exec` za zagon ukaza za uvoz mora biti pot do datoteke, podana prek `--file`, v okviru ene od teh dovoljenih poti.
  - Ta varnostni ukrep preprečuje nedovoljen dostop do naključnih datotečnih sistemov prek CLI ukazov.
  - Za različne vire uvoza je mogoče konfigurirati več poti.
  - Za podrobne navodila o uporabi si oglejte [CLI commands](CLI.md).

### 📄 Nastavitve uvoza CSV {#csv-import-settings}
- `CsvImport__MaxRows`: Najvišja število vrstic CSV (poštovnih predalov), obdelanih pri enem samem masovnem uvozu. Privzena vrednost je `5000`. Za velike implementacije povečajte to vrednost; za omejitev vpliva posameznega uvoza na obremenitev baze podatkov jo zmanjšajte.
- `CsvImport__MaxFileSizeBytes`: Najvišja dovoljena velikost (v bajtih) naložene CSV datoteke. Privzena vrednost je `10000000` (10 MB). Po potrebi prilagodite to vrednost svojim omejitvam nalaganja.
- Za podrobne navodila o uporabi masovnega uvoza IMAP računov prek CSV si oglejte [Account Import Guide](Account-Import.md).

### 📤 Nastavitve izvoza revizijskih podatkov {#audit-export-settings}
Nastavitve za stran za izvoz revizijskih podatkov (izključno za administratorje, dostopna preko strani Logs). Izvoz ustvari ZIP paket z tabelarnimi masovnimi podatki (INDEX.XML + CSV tabele + DTD) iz obstoječega arhive za zunanje revizijske orodje. Za podrobnosti o uporabi si oglejte [Audit Data Export Guide](AuditExport.md).
- `AuditExport__DataSupplierName`: Privzeto vrednost za polje obrazca "Data supplier name", ki identificira vašo organizacijo v izvoženem indeksnem 파일u. Privzeto: prazno.
- `AuditExport__DataSupplierLocation`: Privzeto vrednost za polje obrazca "Data supplier location" (npr. sedež podjetja). Privzeto: prazno.
- `AuditExport__Comment`: Privzeto vrednost za polje obrazca "Comment", ki je vključeno kot prost tekst v izvoženem indeksnem datoteki. Privzeto: prazno.
- `AuditExport__OutputDirectory`: Mesto (directory), kjer so shranjene ustvarjene ZIP datoteke. Relativne poti se razrešujejo glede na korenino vsebine aplikacije. Privzeto: `exports/audit`.
- `AuditExport__RetentionDays`: Število dni, po katerih dnevno čiščenje izbriše dokončane izvozne datoteke. Privzeto: `30`.
- `AuditExport__MaxRangeYears`: Največji dovoljeni časovni razpon med datumom začetka in konca obdobja izvoza. Privzeto: `10`.
- Polja obrazca so predhodno izpolnjena s temi privzetimi vrednostmi, vendar jih je mogoče urediti za vsak izvoz posebej.
- Vsak izvoz v dostopni dnevnik (access log) zapiše vnos o začetku in vnos o rezultatu (tip "Audit Data Export"), tako da je zgodovina varna pred revizijami brez kakršnihkoli sprememb sheme DB.

### 🔒 Nastavitve politike brisanja {#deletion-policy-settings}
- `DeletionPolicy__DeletionAllowed`: Nadzoruje, ali je dovoljeno ročno brisanje arhiviranih e-poštnih sporočil (true/false). Privzeto je `true`. Ko je nastavljeno na `false`:
  - Ob zagonu so vse arhivirane e-poštne zgodbe zaključane (`IsLocked = true`) prek sprožil skladnosti v bazi podatkov, kar preprečuje kakršne koli spremembe ali brisanje na ravni baze podatkov.
  - Ročno brisanje (posamejno in množično) je blokirano na ravni aplikacije z besedilom o napaki.
  - Privzete vrednosti v stolpcih so prilagojene tako, da so tudi nedavno uvožena e-poštna sporočila zaključena.
  - Trenutno stanje politike se ob vsakem zagonu zabeleži v tabeli AccessLogs (vidno na strani Logs kot zapisi "Deletion Policy") za potrebe revizije.
  - Brisanje glede lokalnega obdobja zadržanja je iz exceptions: e-poštna sporočila, ki spadajo pod konfigurirano obdobje zadržanja, se še vedno izbrišejo (pred brisanjem v okviru postopka zadržanja so takoj odključena).
- `DeletionPolicy__MaxBulkDeleteEmails`: Zgornja meja za eno množično brisanje na podlagi filtra (*Delete all matches*). Privzeto je `100000`. Filter, ki ustreza več e-poštnih sporočil, bo zavrnjen z sporočilom, ki zahteva zobojšo uporabo filtra; naloga nikoli ne skrajša števila sporočil tiho. E-poštna sporočila, ki so zaključena zaradi politike zadržanja, so preskočena in poročena v statusu naloge, ne odključijo pa jih. Naloga ob zagonu ponovno preveri to omejitev in `DeletionPolicy__DeletionAllowed`, zato naloga, ki je bila v vrstki pred spremembo politike, ustavi namesto tega, da bi se izvedla s starimi nastavitvami.
- `DeletionPolicy__RequireReason`: Ko je `true`, vsako ročno brisanje e-poštnega sporočila (posamezno brisanje, izbrisanje izbranih, izbriši vse ujemajoče) zahteva neprazen razlog, dolg ne več kot 500 znakov. Obrezan razlog je shranjen v zapisu o dostopu pri brisanju (`AccessLogs.DeletionReason`), prikazan na strani Logs in vrne ga admin REST API. Privzeto je `false`, kar ohranja obstoječi proces brisanja nespremenjen.
- **Zaščita neustreznosti (Immutability protection):** Ko je `IsLocked = true`, sprožilec skladnosti baze podatkov (`prevent_locked_email_changes`) blokira KAKŠNO KOLI spremembo vrstice e-poštnega sporočila — zaščitene so vse stolpci, ne le seznam določenih polj. Edini iz exceptions stolpci sta `IsLocked` sama (tako da ostane mogoče odključenje za brisanje zaradi obdobja zadržanja in uporabo politike ob zagonu) in `FolderName` (tako da lahko IMAP sinhronizacija posveti mapo, ko je e-poštno sporočilo premeščeno na strani strežnika). Zaščita je neodvisna od stolpcev (primerjava na podlagi JSONB) in samodejno zajema prihodnje dodajanja v shemo.

### 🕐 Nastavitve časovnega pasu {#timezone-settings}
- `TimeZone__DisplayTimeZoneId`: Časovni pas, ki se uporablja za prikazovano časovnih žigov e-pošte v uporabniškem vmesniku. Uporablja identifikatorje časovnih pasov IANA (npr. "Europe/Berlin", "Asia/Tokyo"). Privzeto je "Etc/UCT" zaradi združljivosti s starejšimi različicami. Ob uvozu e-pošte bodo časovni žigi pretvoreni v ta časovni pas za namene prikaza.

### 🎉 Nastavitve ReleaseNotes (Splash zaslon za posodobitev različice) {#releasenotes-settings-version-update-splash-screen}
- `ReleaseNotes__AppVersion`: String različice, ki ga poroča ta instanca. Ta se primerja z oznakami (tags) izdaj na GitHub in določa, ali obstaja novejša različica. Če je prazno, se spremenilnica sprememb (changelog) zamenja z različico kompajlirane assemblies in ukaz za posodobitev ostane izklopljen.
- `ReleaseNotes__Enabled`: Omogoči ali onemogoči splash zaslon za posodobitev različice (true/false). Privzeto je `true`. Ko je omogočeno, bodo administratorji po posodobitvi aplikacije videli enkratno pogovorno okno s spremenilnico sprememb, ki prikazuje opombe o izdaji, pridobljene iz GitHub Releases za trenutno različico. Vsak administrator lahko okno zapre in ponovno se bo pojavilo le za novo različico. Nastavite na `false`, da popolnoma onemogočite to funkcijo, vključno z ukazom za posodobitev.
- `ReleaseNotes__UpdateHintEnabled`: Administratorjem prikaži majhno obvestilo (toast) v spodnjem desnem kotu, ko GitHub objavi novejšo stabilno različico kot nameščeno različico (true/false). Privzeto je `true`. Obvestilo je povezano z to izdajo in se v brskalniku zapre za vsako različico posebej. Predračuni (drafts) in predizdanje (prereleases) se prezrejo. Zahteva `ReleaseNotes__AppVersion`; brez tega nobena opozorila ni prikazano.
- `ReleaseNotes__UpdateCheckIntervalHours`: Kako pogosto se osveži seznam izdaj na GitHub, v urah. Privzeto je `6`. Krajši interval povzamčno prikazano novejšo izdajo v dolgotrajno delujoči instanci, daljši interval pa zmanjša število pozivov GitHub API. Minimum je `1`.
- `ReleaseNotes__RequestTimeoutSeconds`: Čas izteka (timeout) za en poziv GitHub API, v sekundah. Privzeto je `10`. Ko čas poteče, spremenilnica sprememb in ukaz za posodobitev ostanejo izklopljeni za ta poskus namesto otežitev odpiranja zahtevka; naslednji prever je ponovni poskus.

### 🔧 Nastavitve vzdrževanja baze podatkov {#database-maintenance-settings}
- `DatabaseMaintenance__Enabled`: Omogoči ali onemogoči samodejno dnevno vzdrževanje baze podatkov (true/false). Privzeto je `false`. Ko je funkcija omogočena, bo sistem samodejno izvajal operacije VACUUM ANALYZE, da bi optimiziral delovanje baze podatkov in preprečil zameglitev. Za več podrobnosti si oglejte [Database Maintenance Guide](DatabaseMaintenance.md).
- `DatabaseMaintenance__DailyExecutionTime`: Čas dne, ko se mora izvesti vzdrževanje baze podatkov, v 24-urnem formatu (HH:mm). Privzeto je `02:00`. Izberite čas med nizko aktivnostjo sistema.
- `DatabaseMaintenance__TimeoutMinutes`: Največ dovoljen čas za operacije vzdrževanja v minutah. Privzeto je `30`. Za večje baze podatkov povečajte to vrednost.

### 🧬 Nastavitve deduplikacije prilog {#attachment-deduplication-settings}

Deduplikacija prilog shrano vsako edinstveno vsebino priloge le enkrat (identifikacija po vsebini s SHA-256) in je **osnovna funkcija, ki je vedno vključena** – namerno ni vklopljeno/izklopno stikalo. Lahko se prilagajajo le spodnji parametri za obdelavo na𝔬meno/urnikovanje. Za celotne podrobnosti po gledu [Attachment Deduplication Guide](AttachmentDeduplication.md).

- `AttachmentDeduplication__BatchSize`: Število obstoječih prilog, ki se migrirajo po vsaki transakciji med enkratno samožgodno migracijo obstoječih podatkov v ozadju. Privzeto je `200`. Večje vrednosti omogočajo hitrejšo migracijo, vendar povečajo porabo pomnilnika/obremenitev baze podatkov po vsaki paketu.
- `AttachmentDeduplication__DelayBetweenBatchesMs`: Obviločas (v milisekundah) med paketi migracije za omejitev obremenitve baze podatkov na obremenjenih sistemih. Privzeto je `0` (brez ovajanja).
- `AttachmentDeduplication__StartupDelaySeconds`: Zakasnitev (v sekundah) po zagonu aplikacije, preden se začne migracija v ozadju, da se migraciji sheme zamenja čas za dokončanje. Privzeto je `20`.
- `AttachmentDeduplication__OrphanCleanupIntervalHours`: Interval (v urah) stalno delujočega čiščenja (garbage collection), ki odstranjuje vsebine prilog, ki jih nobena e-pošta več ne uporablja. Privzeto je `12`. To teče neodvisno od `DatabaseMaintenance__Enabled`.
- `AttachmentDeduplication__CommandTimeoutSeconds`: Čas izteka ukaza baze podatkov (v sekundah) za operacije paketov migracije (INSERT s SHA-256 hashiranje in UPDATE). Privzeto je `300` (5 minut). Povečajte to vrednost za zelo velike baze podatkov ali priloge ali pa jo znižajte, če želite hitrejše zaznavanje napak. Če paket še vedno izteče, poslužba samodejno poskusi ponovno z pol polovico velikosti paketa.

### 💾 Nastavitve shranjevanja računov {#account-storage-settings}

Prikaz shrambe na račun prikazuje porabo baze podatkov (vsa polja e-pošte + priloge) za vsak račun v tabeli "Account Overview" v nadzorni plošči in v tabeli "Show All" v MailAccounts. Samostojna procesna storitev v ozadju (`AccountStorageRefreshService`) izračuna vrednosti tako, da sešteje PostgreSQL `pg_column_size` po vsaki stolovci (pokriva vsa polja e-pošte brez branja vsebine e-pošte) in jih predrami v tabeli `AccountStorageCache`. Ta storitev deluje neodvisno od `DatabaseMaintenance__Enabled`.

- `AccountStorage__Enabled`: Omogoči ali onemogoči storitev osveževanja shrambe (true/false). Z умолчанию je `true`. Ko je storitev omogočena, ob zagonu opravi obnavljivo (resumable) dopolnitev (backfill) za čakajoče račune (varno pred izklopom prek `AccountStorageBackfillState`), nato pa vsakodnevno popolno osveževanje. Ko je onemogočena, se vrednosti shrambe posodobijo le, ko so e-poštna sporočila sinhronizirana, uvožena ali izbrisana, vendar se prikazane vrednosti lahko čezčas zastarejo.
- `AccountStorage__DailyExecutionTime`: Čas dneva (24-urnski format `HH:mm`) za vsakodnevno popolno osveževanje vseh računov. Z умолчанию je `02:30`. Izberite čas med nizko aktivnostjo sistema.
- `AccountStorage__BackfillDelayMs`: Zamika (v milisekundah) med računi med začetno dopolnitvijo (backfill) ob zagonu. Z умолчанию je `5000`. Nižje vrednosti pospešijo dopolnitev, vendar povečajo obremenitev baze podatkov; za zelo velike arhive povečajte to vrednost, da preprečite preobremenitev baze podatkov.
- `AccountStorage__RefreshBatchDelayMs`: Zamika (v milisekundah) med računi med vsakodnevnim popolnim osveževanjem. Z умолчанию je `1000`. Nižje vrednosti pospešijo osveževanje, vendar povečajo obremenitev baze podatkov; za zelo velike arhive povečajte to vrednost.
- `AccountStorage__CommandTimeoutSeconds`: Čas izteka ukaza baze podatkov (v sekundah) za izračun shrambe na račun (`pg_column_size` nad vsemi vrsticami računa). Z умолчанию je `300` (5 minut). Izračun bere vsako vrstico e-pošte, vključno s podatki TOAST, kar lahko pri zelo velikih arhivah (250k+ sporočil) traja več kot minuto; prejšnja 30-sekundna privzeta vrednost Npgsql je povzročala tiho neuspešno osveževanje in povzročala, da je nadzorna plošča prikazovala zastarele vrednosti. Povečajte to vrednost, če se izračun še vedno izteče pri vašem arhivu.

> 💡 **Opomba**: Vrednosti shrambe se osvežijo takoj po vsaki sinhronizaciji, uvozu ali izbrisu zaradi politike zadržanja (retention), zato ostanejo prikazane vrednosti aktualne tudi brez dnevnega osveževanja. Dnevno osveževanje služi kot varnostna mreža, ki zajame izjemne primere (npr. neposredne spremembe v bazi podatkov).

### 📝 Nastavitve beleženja {#logging-settings}
- `Logging__LogLevel__Default`: Privzeto raven beleženja za aplikacijo. Razpoložljive ravni so: `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical`, `None`. Privzeto je `Information`.
- `Logging__LogLevel__Microsoft_AspNetCore`: Raven beleženja za sporočila okvira ASP.NET Core. Privzeto je `Warning`.
- `Logging__LogLevel__Microsoft_EntityFrameworkCore_Database_Command`: Raven beleženja za ukaze baze podataka Entity Framework. Privzeto je `Warning`.

### 🛡️ Varnostne nastavitve {#security-settings}
- `AllowedHosts`: Seznam gostiteljskih imen, ločenih s poglavki, ki jih je aplikaciji dovoljeno obdelovati. To pomaga preprečiti napade na HTTP Host glavo. Primer: `AllowedHosts=mailarchiver.example.com;www.mailarchiver.example.com`. **Pomembno**: V produkcijskih okoljih ne uporabljajte `*`, saj to onemogoči preverjanje glave gostitelja.

#### 🔐 Zaščita poveril pri shranjevanju {#credential-encryption-at-rest}
Poverja računov za e-pošto (IMAP geslo, M365 client secret in MSA OAuth tokeni) je mogoče zašifrirati v bazi podatkov. Ključ za šifriranje se shranjuje **zunaj** baze podatkov (poslovna okoljska spremenljivka / Docker secret), zato sam izvoz baze podatkov (database dump) ni dovolj za branje poveril.

- `Security__CredentialEncryptionKey`: Base64 kodiran 256-bitni (32 bajta) ključ za šifriranje. Generirajte ga z:
  ```bash
  openssl rand -base64 32
  ```
  Vrednost nastavite kot okoljsko spremenljivko (priporočeno: `Security__CredentialEncryptionKey` v vašem compose datoteka ali okolju kontejnerja). Aplikacija ne podpira Docker secret v slogu `_FILE` — če uporabljate Docker secret, ga privezite (mount) in naložite njegovo vsebino v okoljsko spremenljivko v vašem entrypointu. Ključa nikoli ne objavljajte v `appsettings.json`. Ko je ključ konfiguriran, se poverila zašifrirajo ob zapisu, v ozadja proces pa enkrat zašifriraja obstoječa poverila v besedilni obliki.
- `Security__EncryptAccountCredentials`: Omogoči ali onemogoči šifriranje novih/posodobljenih vrednosti poveril (true/false). Privzeto je `true`. Ko ni konfiguriran nošen ključ, se poverila shranjujejo kot besedilo in ob zagonu se zabeleži opozorilo — obstoječe namestitve niso odkazane, dokler ni zagotovljen ključ.
- `Security__CredentialEncryptionBackfill`: Ali naj proces v ozadju ob zagonu zašifrir besedila obstoječih poveril (true/false). Privzeto je `true`. Če ključ ni konfiguriran, se ne izvede nothing.
- `Security__CredentialEncryptionKeyPrevious`: Fakultativni prejšnji ključ, uporabljen le za dešifriranje vrednosti, ki so bile zašifrirane s tem ključem (za rotacijo ključev). Nove vrednosti so vedno zašifrirane s `Security__CredentialEncryptionKey`.

  > ⚠️ **Rotacija ključev**: po rotaciji ohranite konfiguriran `Security__CredentialEncryptionKeyPrevious` **takrat, ko je vsako poverilo ponovno zapisano** (npr. z urejanjem računa ali samodejno osvežitev OAuth tokena) — vrednosti, ki so zašifrirane s starim ključem, *niso* samodejno ponovno zašifrirane z novim ključem. Ko odstranite prejšnji ključ, postane vsako poverilo, ki je še zašifrirano s tem, nečitljivo in ga je treba znova vnesti. Dokler je konfiguriran, ga je treba skrbeti tako skrbno kot trenutni ključ.

> ⚠️ **Ključ varujte**: Brez ključa zašifriranih poveril ni mogoče povrneti in jih je treba znova vnesti. Skladite ga kot varnostno kopijo skupaj z varnostnimi kopijami baze podatkov (tudi ločeno od njih).
>
> 💡 **Obstoječe namestitve**: Nadgradite varno — dokler ni nastavljen `Security__CredentialEncryptionKey`, se nič ne spremeni. Ključ nastavite takrat, ko ste pripravljeni; obstoječa poverila v besedilni obliki ostanejo čitljiva in se bodo zašifrirala v ozadju.

### 🔐 Konfiguracija OIDC {#oidc-configuration}

Za podrobne navodila za nastavitev avtentikacije OpenID Connect poglejte [OIDC Implementation Guide](OIDC_Implementation.md).

#### Osnovne OIDC nastavitve {#basic-oidc-settings}
- `OAuth__Enabled`: Omogoči ali onemogoči OIDC avtentikacijo (true/false)
- `OAuth__Authority`: URL avtoritete OpenID Connect (npr. https://sts.windows.net/{TENANT-ID}/ za Azure AD)
- `OAuth__ClientId`: ID klijenta (client ID), ki ga je dodelil vaš ponudnik identitete
- `OAuth__ClientSecret`: Tajna klijenta (client secret), ki jo je dodelil vaš ponudnik identitete
- `OAuth__DisplayName`: Neprijetno ime, ki se prikazuje na gumbu za OIDC prijavo in strani za samodejni preusmeritev (npr. `PocketID SSO`). Če je izpuščeno, se uporablja splošni oznaka "Login with OAuth".
- `OAuth__ClientScopes__0`: Prva zahtevana scope (scope) od ponudnika identitete (openid)
- `OAuth__ClientScopes__1`: Druga zahtevana scope (scope) od ponudnika identitete (profile)
- `OAuth__ClientScopes__2`: Tretja zahtevana scope (scope) od ponudnika identitete (email)
- `OAuth__ResponseMode`: Neprijeten način odziva (response mode) za zahtevo za avtorizacijo (`query`, `fragment` ali `form_post`). Privzeto je `form_post`, privzeto v ASP.NET Core. Nastavite na `query` za ponudnike, ki ne podpirajo `form_post`, kot je Synology SSO Server. Poglejte [Provider Compatibility](OIDC_Implementation.md#provider-compatibility).
- `OAuth__AutoApproveUsers`: Samodejno odobrite nove OIDC uporabnike brez potrebe po ročnem odobritvi administratorja (true/false). Privzeto je `false`.

#### Nastavitve za zagotavljanje uporabnikov (User Provisioning) {#user-provisioning-settings}
- `OAuth__AutoApproveUsers`: Samodejno odobrite nove OIDC uporabnike brez potrebe po ročnem odobritvi administratorja (true/false). Privzeto je `false`. Ko je funkcija omogočena, so uporabniki, ki se avtenticirajo prek OIDC ponudnika, takoj aktivirani in lahko dostopajo do aplikacije. Ko je onemogočena (privzeto), so novi OIDC uporabniki ustvarjeni kot neaktivni in zahtevajo ročno aktivacijo administratorja. Za podrobne informacije poglejte [Auto-Approve OIDC Users](OIDC_Implementation.md#auto-approve-oidc-users).
- `OAuth__AdminEmails__0`, `OAuth__AdminEmails__1`, itd.: E-poštni naslovi, ki bi morali biti samodejno zagotovljeni kot administratorji. Uporabniki s temi e-poštnimi naslovi bodo ob prvi OAuth prijavi ustvarjeni kot aktivni administratorji, s čimer obidijo običajni postopek odobravanja. Primerjava e-poštnih naslovov je nepomembna glede na velike/male črke.

#### Nastavitve za prijavo brez gesla za dostop {#passwordless-login-settings}
- `OAuth__DisablePasswordLogin`: Onemogoči prijavo z uporabniškim imenom/geslom (true/false). Privzeto je `false`. Ko je funkcija omogočena, je obrazec za geslo skrit **in** strežnik zavrne vsak POST zahteva za geslo, zato je na voljo le OAuth prijava. Zahteva `OAuth__Enabled=true`. Če je OAuth onemogočen, ta nastavitev nima učinka.
- `OAuth__AutoRedirect`: Samodejno preusmeri uporabnike na OAuth ponudnika (true/false). Privzeto je `false`. Zahteva, da je `OAuth__DisablePasswordLogin` nastavljen na `true`. Uporabniki bodo pred preusmeritvijo videli kratek zaslon nalaganja.

#### Primer: Celotna konfiguracija s prednostno OIDC {#example-full-oidc-first-configuration}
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

## 🔐 Kestrel HTTPS konfiguracija (neobvezno) {#kestrel-https-configuration-optional}

Čeprav je namenjen dostop do aplikacije preko obverse proxyja z HTTPS, lahko spletni strežnik Kestrel konfigurirate tudi za uporabo SSL/TLS certifikatov. To zagotavlja končnu šifriranje med obversnim proxyjem in posltranim kontejnerjem aplikacije.

### Koraki konfiguracije {#configuration-steps}

1. **Generirajte ali pridobite SSL certifikat** v formatu PFX (npr. `localhost.pfx`)

2. **Dodajte naslednje okoljske spremenke** v svojo `docker-compose.yml` za storitev `mailarchive-app`:

```yaml
environment:
  # Kestrel HTTPS Settings
  - Kestrel__Endpoints__Http__Url=http://0.0.0.0:5000
  - Kestrel__Endpoints__Https__Url=https://0.0.0.0:5001
  - Kestrel__Endpoints__Https__Certificate__Path=/https/localhost.pfx
  - Kestrel__Endpoints__Https__Certificate__Password=MyPassword
```

3. **Posodobite preslikavo portov** v storitvi `mailarchive-app`:

```yaml
ports:
  - "5000:5000"
  - "5001:5001"  # HTTPS port
```

4. **Dodajte preslikavo volumov** za certifikat:

```yaml
volumes:
  - ./data-protection-keys:/app/DataProtection-Keys
  - ./certs:/https  # Certificate directory
```

5. **Postavite svojo datoteko certifikata** (npr. `localhost.pfx`) v direktorij `./certs` na vašem gostiteljskem sistemu.

### Pojasnila okoljskih spremenk {#environment-variable-explanations}

- `Kestrel__Endpoints__Http__Url`: URL končnice HTTP (privzeto: http://0.0.0.0:5000)
- `Kestrel__Endpoints__Https__Url`: URL končnice HTTPS (privzeto: https://0.0.0.0:5001)
- `Kestrel__Endpoints__Https__Certificate__Path`: Pot do datoteke PFX certifikata znotraj kontejnerja
- `Kestrel__Endpoints__Https__Certificate__Password`: Geslo za datoteko PFX certifikata

> 💡 **Opomba**: Ta konfiguracija je neobvezna. Če uporabljate obversni proxy z HTTPS (priporočeno), lahko komunikacija med obversnim proxyjem in aplikacijo ostane HTTP. Vendar pa lahko za maksimalno varnost v občutljivih okoljih aktivirate tudi HTTPS na Kestrelu, da zašifrirate celotno pot komunikacije.

## 🔑 Upravljanje skrivnosti za produkcijo {#secrets-management-for-production}

Neposredno vstavljanje občutljivih podatkov, kot so gesla za bazo podatkov, administratorjeva poverilnica in OAuth client secrets, v `docker-compose.yml` predstavlja varnostno tveganje, še posebej, ko je datoteka shranjena v sistemu za nadzor različic. Priporočan pristop je, da te vrednosti izženete v datoteko `.env`, ki jo Docker Compose samodejno naloži.

### 📄 Datoteka `.env` {#the-env-file}

V isti direktorij kot vaša `docker-compose.yml` ustvarite datoteko `.env` z naslednjo vsebino:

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

**Pomembno**: Docker Compose samodejno prebere datoteko `.env` iz istega direktorija — datoteke **ne** morate navajati ročno. Vse spremenljivke, določene v `.env`, so na voljo v `docker-compose.yml` prek sintakse `${VARIABLE_NAME}`.

### 🐳 Prilagojena `docker-compose.yml` {#adapted-docker-composeyml}

`docker-compose.yml` iz korakov za namestitev je treba prilagoditi tako, da namesto trdno vstavljenih skrivnosti uporabite predvsemške oznake:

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

### 📋 `.env.example` predloga za administratorje {#envexample-template-for-administrators}

V svojem repozitoriju ustvarite datoteko `.env.example`, ki služi kot predloga za druge administratorje. Vsebuje predvsemške vrednosti in dokumentacijo, vendar **brez dejanskih skrivnosti**:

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

### ✅ Najboljše prakse {#best-practices}

- **Uporabite `.env.example` kot predlogo**
- **Nastavite stroge dovoljenja za datoteke** — Omejite dostop do datoteke `.env`:
  ```bash
  chmod 600 .env
  ```
- **Uporabljajte močna gesla** — Generirajte dolga, naključna gesla (vsaj 16 znakov) z mešanico črk, številk in posebnih znakov.
- **Omejite dostop do datoteke `.env`** — Le uporabnik, ki izvaja Docker Compose, ima morati dovoljenja za branje datoteke `.env`.

## 🔒 Varnostne opombe {#security-notes}

- Uporabite močna gesla in spremenite z default kredencialnimi podatki. Gesla naj bodo dolga vsaj 12 znakov in naj vključujejo kombinacijo velikih in malih črk, številk ter posebnih znakov. Izogibajte se uporabi pogoste besede ali podatkov, ki jih je lahko enostavno ugani.
- Za produkcijo upoštevajte implementacijo HTTPS z reverse proxy.
- Priporočljivo je redno opravljanje varnih kopij PostgreSQL baze podatkov. Za podrobne postopke varnega kopiranja in obnavljanja poglejte [Backup and Restore Guide](BackupRestore.md).
