# 🛠️ Vodnik za nastavitev Mail Archiverja {#mail-archiver-setup-guide}

[← Nazaj na indeks dokumentacije](index.md)

## 📋 Pregled {#overview}

Ta vodnik nudi podrobne navodila za nastavitev aplikacije Mail Archiver z uporabo Docker Compose.

## 🛠️ Predpogoj {#prerequisites}

- [Docker](https://www.docker.com/products/docker-desktop)
- [Docker Compose](https://docs.docker.com/compose/install/)

## 🚀 Koraki za namestitev {#installation-steps}

1. Na sistem namestite predpogojne programske opreme.

2. Ustvarite `docker-compose.yml` datoteko z naslednjo vsebino:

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

3. Uredite konfiguracijo baze podatkov v `docker-compose.yml` in nastavite varno geslo v spremenljivki `POSTGRES_PASSWORD` in `ConnectionString`.

4. Če želite uporabljati avtentikacijo (kar se močno priporoča), določite `Authentication__Username` in `Authentication__Password`, ki se uporablja za uporabnika administratorja.

5. Prilagodite spremenljivo okolja `TimeZone__DisplayTimeZoneId`, da ustreza vaši izbrani časovni coni (privzeto je "Etc/UCT"). Uporabite lahko katerikoli identifikator časovne cone IANA (npr. "Europe/Berlin", "Asia/Tokyo").

6. Po želji konfigurirajte spremenljive okolja `Logging__LogLevel` za nadzor podrobnosti dnevniških zapisov aplikacije. Za razpoložljive možnosti si oglejte spodnji razdelek Logging Settings.

7. Konfigurirajte obratni proxy po vaši izbiri s https in avtentikacijo za zagotovitev varnega dostopa do aplikacije. 

> ⚠️ **Pozor**: Sama aplikacija ne zagotavlja zaščitenega dostopa prek https! Mora biti nastavljena prek obratnega proxyja!

8. Začetni zagon kontejnerjev:
```bash
docker compose up -d
```

9. Ponovni zagon kontejnerjev:
```bash
docker compose restart
```

10. Dostop do aplikacije

11. Prijavite se s svojimi določenimi podatki in dodajte svoje prvo e-poštno račun:
   - Pojdite v razdelek "Email Accounts"
   - Kliknite "New Account"
   - Vnesite podrobnosti o strežniku in svoje podatke za prijavo
   - Shranite in začnite z arhiviranjem!
   - Če želite, ustvarite druge uporabnike in dodelite račune.

## 📚 Pojasnila okoljskih spremenljivk {#environment-variable-explanations}

### 🗄️ Povezava z bazo podatkov {#database-connection}
- `ConnectionStrings__DefaultConnection`: Nizek za povezavo s PostgreSQL bazo podatkov. Po potrebi spremenite vrednosti `Host`, `Database`, `Username` in `Password`.

### 🔐 Nastavitve avtentikacije {#authentication-settings}
- `Authentication__Username`: Uporabniško ime za administrativni račun.
- `Authentication__Password`: Geslo za administrativni račun.
- `Authentication__SessionTimeoutMinutes`: Čas izteka seje v minutah. To velja za nepermantni kledeč za prijavo; uporabniki, ki ob prijavi označijo **Remember Me**, prejmejo permantni kledeč, ki velja 7 dni. Več o tem v [User Management → Remember Me](UserManagement.md#staying-signed-in-the-remember-me-checkbox).
- `Authentication__CookieName`: Ime kledeča za avtentikacijo.
- `Authentication__CookieSameSite`: Konfigurira atribut SameSite za kledeče za avtentikacijo, seje in zaščito pred CSRF. Veljavne vrednosti so:
  - `Strict` (privzeto): Maksimalna varnost. Kledeči se pošljejo le pri zahtevah iste strani (same-site). To lahko povzroči težave pri navigaciji v aplikacijo iz zunanjih povezav (npr. klik na povezavo z drugega spletnega mesta), saj obstoječa seja ne bo prepoznana.
  - `Lax`: Priporočeno pri uporabi obversega proxyja. Kledeči se pošljejo pri navigacijah na najvišji ravni in zahtevah iste strani, kar uporabnikom omogoča sledenje zunanjim povezavam do aplikacije, hkrati pa ohranja zaščito pred CSRF pri zahtevah POST.
  - `None`: Kledeči se pošljejo pri vseh zahtevah. Zahteva HTTPS in atribut `Secure`. Uporabite to le, če imate specifične zahteve glede čezstranskega delovanja in razumete varnostne posledice.

### 🔌 Nastavitve REST API {#rest-api-settings}
Neobvezni REST API v načinu samo branje je **privzeto onemogočen**. Za celovit pregled poglejte [vodnik za REST API](API.md).
- `Api__Enabled`: Glavno stikalo za REST API v načinu samo branje (privzeto `false`). Ko je `false`, vsi `/api/*` poti vrnejo `404`.
- `Api__AllowAttachmentDownloads`: Omogoči prenos bajt prilog prek API-ja (privzeto `true`). Ko je `false`, endpoint za priloge vrne `403`.
- `Api__AllowMessageDownloads`: Omogoči prenos celovitih sporočil prek API-ja, tako z obnovljenim `/eml` kot z izvirnim `/raw` (privzeto `true`). Ko je `false`, oba endpointa vrneta `403`. Celovito sporočilo vsebuje svoje priloge, zato morata biti **tako** to stikalo kot `Api__AllowAttachmentDownloads` nastavljena na `true`; izklop katerega koli od tega onemogoči oba endpointa.
- `Api__EnableSwaggerUi`: Razpoložljivost Swagger UI na `/apidocs` in OpenAPI dokumenta na `/apidocs/spec/v1.json` (privzeto `true`). Oba zahtevata prijavljeno v brskalniku uporabniško noto.
- `Api__DefaultPageSize`: Privzeta velikost strani za listovne endpointe, če ni navedena (privzeto `20`).
- `Api__MaxPageSize`: Največja dovoljena velikost strani; večji zahtevki bodo omejeni (privzeto `100`).
- `Api__RateLimitPerMinute`: Proračun zahtevkov v fiksnem oknu na ključ API na minuto (privzeto `120`).

### 🤖 Nastavitve MCP strežnika {#mcp-server-settings}
Neobvezni MCP (Model Context Protocol) strežnik omogoča enak dostop do e-pošte v načinu samo branje kot REST API za AI agente prek Streamable HTTP prenosa. **Privzeto je onemogočen**. Za celoten pregled si oglejte [vodnik MCP](MCP.md). MCP ponovno uporablja popolnoma iste API ključe kot REST API (`ma_...` bearer tokens) in isto omejevanje dostopa na uporabniško raven.
- `Mcp__Enabled`: Glavno stikalo za MCP strežnik (privzeto `false`). Ko je `false`, endpoint `/mcp` vrne `404`.
- `Mcp__AllowAttachmentDownloads`: Dovoli orodju `get_attachment`, da vrne bajte prilog (privzeto `true`). Ko je `false`, orodje vrne napako.
- `Mcp__DefaultPageSize`: Privzeta velikost strani, ki jo uporablja `search_emails`, ko klicatelj izpusti `pageSize` (privzeto `20`).
- `Mcp__MaxResults`: Zgornja meja velikosti strani za `search_emails`; večje vrednosti se omejijo (privzeto `100`).
- `Mcp__MaxAttachmentBytes`: Maksimalna velikost priloge (v bajtih), ki jo bo orodje `get_attachment` vrnilo neposredno kot base64; večje priloge bodo zavrnjene (privzeto `10000000` ≈ 10 MB).
- `Mcp__AllowMessageDownloads`: Dovoli orodju `get_email_eml` in `get_email_raw`, da vrneta celotna sporočila (privzeto `true`). Ko je `false`, orodja vrneta napako. Celotno sporočilo vsebuje svoje priloge, zato morata biti **tako** to stikalo kot `Mcp__AllowAttachmentDownloads` nastavljena na `true`; izklop bilo katerega od obeh onemogoči oba orodja.
- `Mcp__MaxMessageBytes`: Maksimalna velikost sporočila (v bajtih), ki jo bosta orodja `get_email_eml` in `get_email_raw` vrnila neposredno; večja sporočila bodo zavržena (privzeto `10000000` ≈ 10 MB).
- `Mcp__RateLimitPerMinute`: Proračun zahtev v fiksnem oknu na API ključ na minuto (privzeto `120`).

### 📨 Nastavitve MailSync {#mailsync-settings}
- `MailSync__IntervalMinutes`: Interval v minutah med sinhronizacijo e-pošte. To je globalni privzeti vrednost; vsak račun lahko to nastavi drugače posamezno na strani Create/Edit (pustite prazno, da uporabite to privzeto vrednost).
- `MailSync__FullSyncIntervalHours`: Nepričakovana globalna privzeta vrednost za samodejne popolne ponovne sinhronizacije, v urah. Ko ni nastavljena (privzeto), se ne izvaja nobena samodejna popolna sinhronizacija, razen če je za posamezen račun nastavena vrednost `FullSyncIntervalHours` na strani Create/Edit. Vrednosti za posamezen račun preglasijo to globalno privzeto vrednost.
- `MailSync__TimeoutMinutes`: Časovni omejitev (timeout) sinhronizacije za posamezen račun v minutah. Sinhronizacija, ki teče dlje, se ustavi pri naslednji meji sporočila, ohrani svoje kontrolne točke in nadaljuje pri naslednjem zagonu; delo se prijavi kot `Timed Out` in `LastSync` se ne napreduje. Velja le za načrtovane sinhronizacije; sinhronizacija, zagnana iz uporabniškega vmesnika (ročna sinhronizacija ali popolna ponovna sinhronizacija), teče brez časovne omejitve. `0` (privzeto) ali katera koli nepozitivna vrednost pomeni brez časovne omejitve. Pred nadgradnjo preglejte vrednost, če sinhronizirate velike predvalvnike. Poglejte [Synchronization.md](Synchronization.md#-stopping-a-sync-early).
- `MailSync__ConnectionTimeoutSeconds`: Časovna omejitev povezave za IMAP povezave v sekundah.
- `MailSync__CommandTimeoutSeconds`: Časovna omejitev ukazov za IMAP ukaze v sekundah.
- `MailSync__AlwaysForceFullSync`: Ali naj vedno prisili v popolno sinhronizacijo (true/false).
- `MailSync__IgnoreSelfSignedCert`: Ali naj ignorira samopodpisana certifikata (true/false).
- `MailSync__MaxConcurrentSyncs`: Koliko sinhronizacij računov lahko teče hkrati. Privzeto `1` (sekvencialno, navsposobljivo navzoč). Razporejevalnik (scheduler) zapolni razpoložljive mesta, ko postanejo prosti, namesto da bi čakal celotno skupino, zato ena počasna predvalvnica ne zavira več ostalih. Povečajte za hkrati sinhronizirati več računov — upoštevajte omejitve hitrosti ponudnika in lokalno porabo virov. Poglejte [Synchronization.md](Synchronization.md#-how-accounts-are-scheduled).
- `MailSync__InterAccountDelaySeconds`: Nepričakovana zakasnitev (stagger delay) v sekundah, ki se uporabi ob koncu vsake naloge sinhronizacije računa. Privzeto `0` (brez zakasnitve). Uporabno za izogibanje kratkim udarcem ob zagonu, ko je `MaxConcurrentSyncs > 1`.
- `MailSync__MaxIssuesPerKind`: Koliko težav vsake vrste si naloga sinhronizacije zapomni za stran računa. Neuspešni klas器, manjkajoči klas器 in neuspešna sporočila imajo ločen proračun, zato množica ene vrste ne more izbrisati drugih iz pregleda; vse, kar presega proračun, se le šteje namesto shranjevanja. Privzeto `20`. `0` izklopi podrobnosti in pusti le števalnike. Poglejte [Synchronization.md](Synchronization.md#-observing-the-sync).
- `MailSync__GlobalExcludedFolders__<n>`: Klas器, izključeni iz sinhronizacije za **vsak** račun, poleg lastnega seznama izločenih klas器 za vsak račun. Privzeto prazno, zato obstoječe nastavitve niso vplivane. Oba seznama sta **dodajanja** — klas器 se preskoči, če ustreza kateremu koli od njima — in oba uporabljata iste pravila ujemanja: natančno ujemanje celotne poti, natančno ujemanje imena klas器, ujemanje z konecem poti (tako `Drafts` ustreza tudi `INBOX/Drafts` in `INBOX.Drafts`) in vse pod klas器, ki ga vnos navede, ko je `MailSync__ExcludeSubfolders` vklopljen. Ujemanje je neobazljivo glede na velikost črk. Uporabno pri uvozu številnih predvalvnikov iz istega strežnika, kjer je alternativa vzdrževanje identičnega seznama izključev na vsakem računu. Noben klas器 ni izločen privzeto; to, katera imena je smiselno navesti, je odvisno od strežnika in njegovega jezika. Primer za drevo predvalvnika, ki vsebuje tudi klas器 za koledar in kontakte:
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
- `MailSync__ExcludeSubfolders`: Ali vnos za izključitev pokriva tudi klas器 pod tistim, ki ga navaja. Velja tako za seznam za posamezen račun kot za tistega za celotno namestitev, in za oba ponudnika. Privzeto `false`, kar ustreza vedenju, preden je ta možnost obstajala: vnos `Deleted Items` ustreza samo tem klas器, drevo pa se ohrani zunaj arhivacije z navajanjem njegovega koreninske vrednosti in vsakega klas器 pod njo. Nastavite na `true`, da vnos zajame tudi drevo pod njim — vnos `Deleted Items` nato tudi ohrani `Deleted Items/2024` in preostanek te veje zunaj arhivacije. Pravilo se usmerja na ločevalec poti, zato zajema celotne klas器 in nikoli dela imena: `Archive` pokriva `Archive` in `Archive/Team`, in pusti klas器 z imenom `Team Archive Review` neobdelanega. Tudi `.` šteje kot ločilnik, na enak način, kot ga obravnava pravilo konca poti.

### 📧 Nastavitve shranjevanja originalnih sporočil {#original-message-storage-settings}

Privzeto arhiv shrani le razčlenjene dele e-pošte, zato je izvoženo `.eml`
rekonstrukcija: kodiranja prenosa, MIME meje in prepogibanje zaglavij se razlikujejo od
prejetega sporočila, DKIM podpisi pa niso več veljavni. Z `RawMessages:Enabled` se
shranijo tudi celotni originali.

| Parameter | Default | Namen |
|-----------|---------|---------|
| `RawMessages__Enabled` | `false` | Shranjujte original vsakega novega arhiviranega e-poštnega sporočila. |
| `RawMessages__Storage` | `postgres` | Kje se nahajajo bajti: `postgres` ali `filesystem`. |
| `RawMessages__MaxMessageSizeMb` | `50` | Večja sporočila se arhivirajo brez njihovega originala. `0` = brez omejitve. |
| `RawMessages__IncludeGraph` | `true` | Shranjujte originale tudi za Microsoft 365 (Graph) račune. |
| `RawMessages__FileSystem__BasePath` | `RawMessages` | Direktorij za datoteke sporočil. Mora kazati na montiran volumen v Docker. |
| `RawMessages__FileSystem__ShardDepth` | `2` | Stopnje direktorijev, na katere je razporedil identifikator e-pošte. |
| `RawMessages__FileSystem__VerifyChecksumOnRead` | `true` | Preverite SHA-256 ob vsakem prenosu. |
| `RawMessages__FileSystem__OrphanCleanupEnabled` | `true` | Odstranite datoteke sporočil, na katere se nobena e-pošta ne nanaša. |
| `RawMessages__FileSystem__OrphanCleanupIntervalHours` | `24` | Kako pogosto se izvaja to čiščenje. |
| `RawMessages__FileSystem__OrphanCleanupGraceHours` | `24` | Datoteke, ki so mlajše od tega, se nikoli ne odstranijo. |
| `RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds` | `300` | Zamuditev pred prvim čiščenjem po zagonu, da uvoz, ki še vedno piše, ne bi bil zbrisan. |

!!! warning "Filesystem backend zahteva montiran volumen"
    Z `RawMessages__Storage=filesystem` datoteke sporočil shranjujete zunaj baze podatkov.
    Brez bind mounta bodo le v pisanem sloju kontejnerja in bodo izgubljeni ob
    naslednji ponovni izdelavi kontejnerja, medtem ko vrstki v bazi podatkov preživijo.
    Izvarna kopija direktorija naj bo opravljena skupaj s kopijo baze podatkov.

Za celoten opis poglejte **[Original Message Storage](RawMessages.md)**: kje se poslužuje
original, katera so skladiščna ozadja, kako premakniti obstoječa sporočila med njimi z
`--migrate-raw-storage` in kaj je treba varnostno kopirati.

### 📈 Nastavitve spremljanja {#monitoring-settings}

| Parameter | Default | Namen |
|-----------|---------|---------|
| `Health__SyncStaleMinutes` | `0` | Omogućeni računi, ki so starejši od tega, povzročijo `Degraded` poročilo `/api/v1/health`. `0` onemogoči preverjanje. |
| `Metrics__Enabled` | `false` | Omogoči endpoint za Prometheus metrike in njegov zagnan proces osveževanja. |
| `Metrics__RefreshMinutes` | `5` | Kako pogosto se znova zgradi posnetek metrik. Vrednosti pod 1 se povečajo na 1. |

Endpointa za stanje (health) in metrike zahtevata admin API ključ in `Api__Enabled=true`.
Preverjanje življenjenske sposobnosti (liveness check) samega kontejnerja je neavtentizirano in ne zahteva konfiguracije. Za informacije o endpointih, imenih metrik, konfiguraciji Prometheus in Docker preverjanju zdravja (health check) si oglejte **[Health and Metrics](Monitoring.md)**.

### 📤 Nastavitve BatchRestore {#batchrestore-settings}
- `BatchRestore__AsyncThreshold`: Število e-poštnih sporočil, ki sproži asinkrono obdelavo.
- `BatchRestore__MaxSyncEmails`: Največ number e-poštnih sporočil za sinhrono obdelavo.
- `BatchRestore__MaxAsyncEmails`: Največ number e-poštnih sporočil za asinkrono obdelavo.
- `BatchRestore__SessionTimeoutMinutes`: Čas izteka seance za obravnavo ob lote (batch restore) v minutah.
- `BatchRestore__DefaultBatchSize`: Privzeta velikost lote za operacije z e-pošto.

### 🏢 Nastavitve upravljanja s strani najemnikov {#tenant-management-settings}
- `TenantManagement__MaxSelectedMailboxes`: Največje število poštovnih predalov, ki jih je mogoče dodati v eni operaciji upravljanja s strani najemnikov. Privzeto je `1000`. To vrednost povečajte za zelo velike najemnike ali jo znižajte, da preprečite nenamerne masovne uvoze. Ko je omejitev presežena, operacija zavrni z napako pri preverjanju in računi niso ustvarjeni. Za podrobnosti po gledu [M365 Tenant Import Guide](M365TenantImport.md).

### 🐄 Nastavitve Mailcow {#mailcow-settings}
- `Mailcow__MaxSelectedMailboxes`: Najvišji število poštovnih predalov, ki jih je mogoče pripraviti v enem samem postopku aktivacije Mailcow. Privzeto je `1000`. Zmanjšajte to vrednost, da preprečite nenamerno masovno pripravljanje, ali jo povečajte za velike instance. Ko je omejitev presežena, se računi ne ustvarijo. Za podrobnosti poglejte [Mailcow Instances](Mailcow.md).
- Integracija Mailcow dodatno zahteva `Security__CredentialEncryptionKey` (poglejte [Security Settings](#-security-settings)). Povezovanje instance in aktivacija poštovnih predalov sta zavržena, dokler šifriranje poveril ni onemogočeno, zato API ključ in generirana gesla aplikacij ne morejo biti nikoli shranjena kot navadni besedila.
- Za odhodni dostop je potreben dostop do Mailcow HTTPS API in do IMAP gostitelja prek TLS (običajno port `993`).

### 📦 Nastavitve BatchOperation {#batchoperation-settings}
- `BatchOperation__BatchSize`: Velikost paketa (batch size) za operacije z e-pošto.
- `BatchOperation__PauseBetweenEmailsMs`: Premor med posameznimi e-poštnimi sporočili v milisekundah.
- `BatchOperation__PauseBetweenBatchesMs`: Premor med paketi v milisekundah.

### 📤 Nastavitve za prenos (Offload Settings) {#offload-settings}
Nastavitve za [date-windowed offload](Offload.md). Vse privzete vrednosti ponovijo vedenje, ki ga je aplikacija imela, preden je ta funkcija obstajala, zato namestitev, ki ne konfigurira tega razdelka, ni vplivana.
- `Offload__MaxConcurrentJobs`: Koliko oprav (jobs) za obnovo ali prenos lahko teče hkrati. Privzena vrednost je `1`, kar ohranja strogo serijsko obdelavo, ki jo je vrstica oprav vedno uporabljala. Ne glede na to vrednost teče največ ena oprav na ciljno poštno sandak.
- `Offload__PrefetchMaxMessages`: Zgornja meja števila sporočil, ki so indeksirana iz ciljnega poštnega sandaka za zaznavanje ponovitev. Privzena vrednost je `500000`. Nad to vrednostjo se preverjanje zoži na eno mapo in zabeleži, da je obseg bil zmanjšan.
- `Offload__ExcludedSourceFolders__0`, `__1`, ...: Mapice izvora, ki se nikoli ne prenesejo, ki se ujemajo pred preimenovanjem in pokrivajo podmapice. Privzeto so prazne.
- `Offload__FolderRenameMap__<SourceFolder>`: Prepiše začetne dele poti mapice izvora, na primer `Offload__FolderRenameMap__Sent Items=Sent`. Privzeto je prazno.
- `Offload__MarkAsSeen`: Ali je dodana pošta označena kot prebrana. Privzena vrednost je `true`, kar ustreza obstoječemu vedenju ob obnovi.

Oba nastavitveta map sta namerno prazna: prepisovanje ali izbrisovanje map brez odobritve bi presenetilo vsakogar, ki že uporablja pot za obnovo. Zato zagntev brez konfiguracije migrira vse, vključno s spam mapami, in ustvari niz posebnih map poleg tistih pri cilju.

### 📊 Nastavitve sledenja širini hrbata {#bandwidth-tracking-settings}
- `BandwidthTracking__Enabled`: Omogoči ali onem возможности sledenje širini hrbata za obdelavo omejitev hitrosti IMAP (true/false). Privzeto je `false`. Ko je funkcija omogočena, sistem sledi porabi širine hrbata na posamezen račun in lahko zaustavi sinhronizacijo, ko se dosežejo omejitve ponudnika. Za podrobne informacije si oglejte [Rate Limit Handling](RateLimitHandling.md).
- `BandwidthTracking__DailyLimitMb`: Dnevna omejitev prenosov v megabajtih na račun. Privzeto je `25000` (25 GB). Za ponudnike z omejitvami širine hrbata to nastavite tako, da ustreza njihovi omejitvi hitrosti (npr. `2500` za ponudnike z dnevno omejitvijo okoli ~2500 MB). Sistem bo ustavil sinhronizacijo, ko se doseže ta omejitev.
- `BandwidthTracking__WarningThresholdPercent`: Delež dnevne omejitve, pri katerem se zabeležejo opozorilna sporočila. Privzeto je `80`. Ko poraba širine hrbata doseže ta odstotek, se zabeležejo opozorila, da pomagajo spremljati približevanje omejitve.
- `BandwidthTracking__PauseHoursOnLimit`: Število ur, za toliko časa se sinhronizacija ustavi, ko je dosežena dnevna omejitev. Privzeto je `24`. Po tem obdobju se zastavka za omejitev samodejno izbriše in sinhronizacija nadaljuje.
- `BandwidthTracking__TrackUploadBytes`: Ali želite slediti tudi širini hrbata pri nalogah (upload) (true/false). Privzeto je `false`. Večina IMAP ponudnikov omejuje le prenose (download), zato to običajno ni potrebno.

### 🎯 Nastavitve izbire {#selection-settings}
- `Selection__MaxSelectableEmails`: Najvišja število e-poštnih sporočil, ki jih je mogoče izbrati hkrati.

### 👁️ Nastavitve ogleda (Zasebnost in prikaz) {#view-settings-privacy-display}
- `View__DefaultToPlainText`: Nadzoruje privzeto vrsto pogleda e-pošte za zasebnost in preprečevanje sledenja (true/false). Privzeto je `false`.
  - Ko je nastavljeno na `true`: E-pošta se privzeto odpre v obliki besedila (plain-text), kar preprečuje samodejno nalaganje pikselov za sledenje, zunanjih slik in spletnih žarometov. To priporočamo uporabnikom, ki so zaskrbljeni glede sledenja e-pošte in zasebnosti.
  - Ko je nastavljeno na `false`: E-pošta se privzeto odpre v HTML obliki in prikazuje oblikovano e-pošto s slikami in slogovanjem.
  - Uporabniki lahko med HTML in besedilno (plain-text) vrsto preklučijo s pomobjo gumba na strani s podrobnostmi e-pošte (vidno le, ko sta na voljo oba formata).
  - Povezava "Full View" upošteva trenutno izbrano vrsto pogleda.

- `View__BlockExternalResources`: Blokira zunanje vire (oddaljene slike, zunanje CSS, zunanje skripte, spletne police itd.) v HTML pregledih e-pošte, da bi preprečili sledenje in izboljšali zasebnost (true/false). Privzeto je `false`.
  - Ko je nastavljeno na `true`: Zunanji viri so pri prikazovanju HTML e-pošte filtrirani. Prikazujejo se le vsebina v obliki inline in data URIs (vključno z inline prilogami prek `cid:` referenc).
  - Ko je nastavljeno na `false`: HTML e-pošta se prikazuje z vsemi svojimi prvotnimi zunanjimi viri.
  - **Pomembno**: Ta nastavitev vpliva le na **prikaz** e-pošte. Arhivirana e-pošta je v bazi podatkov shranjena popolnoma neopredeljena, z vsemi prvotnimi vsebino.
  - Blokirani viri vključujejo:
    - Oddaljene slike (pikseli za sledenje, zunanje slike, ki so shranjene na strežnikih)
    - Zunanje CSS slogovnike
    - Zunanje police prek @font-face
    - Zunanje CSS uvoze prek @import
    - Zunanje slike ozadja
  - dovoljeni viri:
    - Inline slike, vključene kot data: URIs
    - Inline priloge, na katere se nanašajo prek cid: URIs
    - Inline CSS slogi in oznake style
  - Ta nastavitev deluje neodvisno od `DefaultToPlainText` in zagotavlja dodatno plast zaščite zasebnosti pri ogledu HTML e-pošte.

### 📊 Nastavitve nadzorne plošče {#dashboard-settings}
- `Dashboard__ShowDirectionSplits`: Ali kartice številnic prikazujejo svoje dele za prejemno in pošiljateljsko korespondenco, kartica računa pa število različnih domen. Privzeto je `true`. Če nastavite na `false`, se te številke ne izračunajo, temveč se ne izračunajo in prikrijejo: številnice prikazujejo le preprost znesek, število prilog pa ne izvaja združevanja z e-pošto, na katero je navezano, kar predstavlja eno zapyt, ki ga ti deli dodajo.
- `Dashboard__SelectablePeriods`: Ali grafi na nadzorni plošči ponujajo ločljivost, obdobje in puščice za njihovo premikanje. Privzeto je `true`. Če nastavite na `false`, grafi prikazujejo zadnjih dvanajst mesecev po mesecih in pošiljatelje celotnega arhivov; končnica grafa odgovarja, kot da ne bi obstajala, najstarejši datum pošiljanja pa ni iskan.
- `Dashboard__CacheSeconds`: Kako dolgo so izračlana statistična podatki nadzorne plošče (skupni zneski s razdelitvijo na prejemno in pošiljateljsko korespondenco, številke na račun, serije grafov, najpogostejši pošiljatelji, nedavne e-pošte, velikost baze podatkov) shranjeni v strežnikovi pomnilniški predvsem (in-memory cache). Privzeto je `60` sekund. Nastavite na `0`, da onemogočite predvčakalno shranjevanje (caching) in vedno ponovno izračunate statistiko. Vsaka izbira ločljivosti in obdobja za graf je predvčakalno shranjena posebej, zato nadzorna plošča, ki se preključa med izbiralniki, ohrani en zapis za vsako izbiro. Višje vrednosti zmanjšajo obremenitev baze podatkov v velikih okoljih na strošek zastarelih številk. Pripadki statusa sinhronizacije, vrednosti shranjevanja in seznam nedavnih e-pošt se vedno pridobijo v živo in niso vplivni na ta predvčakalni cache.
- `Dashboard__RefreshIntervalMinutes`: Kako pogosto poslužba v ozadju `DashboardStatsRefreshService` ponovno izračuna zahtevne agregacije nadzorne plošče (skupni zneski s razdelitvijo na prejemno in pošiljateljsko korespondenco, številke na račun, število domen računov, privzeto serijo grafov z najpogostejšimi pošiljatelji, velikost baze podatkov) v tabelo baze podatkov `DashboardStatsCache`. Pri namestitvah z več milijoni e-poštnih sporočil nadzorna plošča namesto agregiranja celotnega arhivov v poti zahteve bere te pripravljene vrednosti, kar skrajša prvi čas nalaganja iz približno 10 sekund na milisekunde. Končnica grafa odgovarja na privzeto izbiro (meseci v obdobju enega leta, prejemni pošiljatelji, trenutno obdobje) iz iste vrstice, zato se ob vrnitvi k njej prikažejo številke s prvotnega çizanja; vsaka druga izbira se izračuna ob zahtevi in se ohrani v omenjenem pomnilniškem predvčakalnem cache. Privzeto je `15` minut. Nastavite na `0`, da onemogočite osveževanje v ozadju; nadzorna plošča nato ponovno izračuna statistiko v živo (ob še vedno veljavnem pomnilniškem predvčakalnem cache, omenjenem zgoraj). Prikazane vrednosti so lahko za največ konfiguiran interval zaostale za dejansko stanje arhivov. Vrstica, izračunana z drugimi vrednostmi `ShowDirectionSplits` ali `SelectablePeriods` kot so trenutne, se ne uporabi; nadzorna plošča izračunava podatke v živo do naslednjega osveževanja.

### 🔄 Nastavitve opravil {#jobs-settings}
- `Jobs__RefreshSeconds`: Kako pogosto se stran s slišicami v ozadju samodejno osveži, ko je z njo odprta zavihka v brskalniku. Privzeto je `30` sekund. Nastavite na `0`, da izklopite samodejno osveževanje in osvežujete ročno. Vsako osveževanje ponovno zgradi stran iz vseh osmih virov opravil, zato pri namestitvah z veliko računov daljši interval zmanjša obremenitev, ki se мноži z vsakim odprtim zavihkom na strani.

### 🗃️ Nastavitve Npgsql {#npgsql-settings}
- `Npgsql__CommandTimeout`: Čas izteka za ukaze baze podatkov v sekundah.

### 📥 Nastavitve nalaganja {#upload-settings}
- `Upload__MaxFileSizeGB`: Maksimalna velikost datoteke za nalaganje v GB.
- `Upload__KeepAliveTimeoutHours`: Čas izteka (keep alive timeout) za nalaganje v urah.
- `Upload__RequestHeadersTimeoutHours`: Čas izteka za zaglavje zahtevka (request headers) v urah.

### 📂 Nastavitve lokalnega uvoza {#local-import-settings}
- `LocalImport__AllowedPaths__0`, `LocalImport__AllowedPaths__1` itd.: Bela lista lokalnih direktorijev, iz katerih lahko ukazom za uvoz prek CLI (`--import-mbox`, `--import-eml`) dovolite branje datotek. Vsak vnos je pot znotraj posode. Datoteke za uvoz morate z uporabo Docker volumenov zmontirati v eno od teh direktorij. Z умолчанию: `/data/import` (samodejno nastavljeno na `/app/uploads` kot nadomestno).
  - Pri uporabi `docker exec` za zagon ukaza za uvoz mora biti pot do datoteke, podana prek `--file`, v okviru ene od teh dovoljenih poti.
  - Ta varnostni ukrep preprečuje nedovoljen dostop do naključnih delov datotečnega sistema prek CLI ukazov.
  - Za različne vire uvoza je mogoče konfigurirati več poti.
  - Za podrobne navodila o uporabi poglejte [CLI commands](CLI.md).

### 📬 Nastavitve SMTP uvoza {#smtp-ingest-settings}
Izbirni SMTP posluševalec sprejema pošto, ki jo pošlje amodalni MTA, in jo arhivira v preslikana računa. Privzeto je onemogočen in nikoli ne pošilja pošte. Za pravila preslikovanja, postopek Mailcow journaling in TLS si oglejte [vodnik za SMTP uvoz](SmtpIngest.md).
- `SmtpIngest__Enabled`: Vklopi posluševalca (privzeto `false`).
- `SmtpIngest__Endpoints__0__Address`, `SmtpIngest__Endpoints__0__Port`, itd.: Poslušalni vtič (sockets). Blok ponovite za več kot eno končnico. Privzeli naslov `127.0.0.1`, privzeto vrata `2525`.
- `SmtpIngest__Endpoints__0__ImplicitTls`: `true` pričakuje TLS že od prvega bajta (SMTPS); `false` s certifikatom ponuja STARTTLS (privzeto `false`).
- `SmtpIngest__Endpoints__0__CertificatePath`, `SmtpIngest__Endpoints__0__CertificatePassword`: PFX/PKCS#12 certifikat in njegova geslo. Brez certifikata so vrata v besedilu (plain text).
- `SmtpIngest__MaxMessageSizeMb`: Največja sprejeta sporočilo v MB (privzeto `100`).
- `SmtpIngest__DefaultFolder`: Ime mapi, kjer je arhivirana e-pošta shranjena (privzeto `INBOX`).
- `SmtpIngest__AcceptUnknownRecipients`: `true` sprejme nepreslikanega prejemnika in po pošiljanju DATA zavrne sporočilo z odzivom `250`; `false` ga zavrne pri RCPT z odzivom `550` (privzeto `true`).
- `SmtpIngest__RequireAuthentication`, `SmtpIngest__Username`, `SmtpIngest__Password`: Zahtevajo AUTH z eno konfigurirano identiteto (privzeto `false`). Vsaka končnica potrebuje certifikat (`CertificatePath`): `AUTH` je na voljo samo preko TLS, brez certifikata pa je vsako sporočilo zavrnjeno z odzivom `530`. Več na [Authentication needs TLS](SmtpIngest.md#authentication-needs-tls).
- `SmtpIngest__DeliveryLogRetentionDays`: Starost v dneh, po katerih vzdrževalne naloga baze podatkov odstrani vrstice iz dnevnika dostave (privzeto `30`, `0` jih ohrani).

### 📄 Nastavitve uvoza CSV {#csv-import-settings}
- `CsvImport__MaxRows`: Največje število vrstic CSV (poštovnih predalov), obdelanih pri enem samem masovnem uvozu. Privzeta vrednost je `5000`. Za velike implementacije povečajte to vrednost; za omejitev vpliva posameznega teka uvoza na obremenitev baze podatkov jo zmanjšajte.
- `CsvImport__MaxFileSizeBytes`: Največja dovoljena velikost (v bajtih) naložene datoteke CSV. Privzeta vrednost je `10000000` (10 MB). Če je potrebno, prilagodite to vrednost svojim omejitvam nalaganja.
- Za podrobne navodila o uporabi masovnega uvoza IMAP računov prek CSV si oglejte [Account Import Guide](Account-Import.md).

### 📤 Nastavitve izvoza revizijskega poročila {#audit-export-settings}
Nastavitve za stran za izvoz revizijskih podatkov (samo za administratorje, dostopna s strani Logs). Izvoz ustvari ZIP paket s tabularnimi masovnimi podatki (INDEX.XML + CSV tabele + DTD) iz obstoječega arhiviv za zunanje revizijske orodje. Za podrobnosti o uporabi si oglejte [Audit Data Export Guide](AuditExport.md).
- `AuditExport__DataSupplierName`: Z умолчанию vrednost za polje obrazca "Data supplier name", ki identificira vašo organizacijo v izvoženem indeksnem 파일u. Z умолчанию: prazno.
- `AuditExport__DataSupplierLocation`: Z умолчанию vrednost za polje obrazca "Data supplier location" (npr. sedež podjetja). Z умолчанию: prazno.
- `AuditExport__Comment`: Z умолчанию vrednost za polje obrazca "Comment", ki je vključeno kot prost tekst v izvoženem indeksnem datoteki. Z умолчанию: prazno.
- `AuditExport__OutputDirectory`: Direktorij, kjer so shranjene ustvarjene ZIP datoteke. Relativne poti se razrešujejo glede na korenino vsebine aplikacije. Z умолчанию: `exports/audit`.
- `AuditExport__RetentionDays`: Število dni, po katerih dnevno čiščenje izbriše dokončane datoteke izvoza. Z умолчанию: `30`.
- `AuditExport__MaxRangeYears`: Največši dovoljeni časovni razpon med začetnim in končnim datumom obdobja izvoza. Z умолчанию: `10`.
- Polja obrazca so predpolnjena s temi privzetimi vrednostmi, vendar jih je mogoče urediti za vsak izvoz posebej.
- Vsak izvoz v dostopni dnevnik zapisuje vnos o začetku in vnos o rezultatu (tip "Audit Data Export"), tako da je zgodovina varna pred spremembami brez kakršnih koli sprememb sheme DB.

### 🔒 Nastavitve politike brisanja {#deletion-policy-settings}
- `DeletionPolicy__DeletionAllowed`: Nadzoruje, ali je dovoljena ročna izbris arhiviranih e-poštnih sporočil (true/false). Privzeto je `true`. Ko je nastavljeno na `false`:
  - Ob zagonu so vse arhivirane e-poštne sporočila zaklenjena (`IsLocked = true`) prek sprožitev skladnosti v bazi podatkov, kar preprečuje kakršno koli spremembo ali izbris na ravni baze podatkov.
  - Ročna izbris (posamezna in množična) je blokirana na ravni aplikacije z napako.
  - Privzena vrednost stolpca je prilagojena tako, da so tudi nedavno uvožena e-poštna sporočila zaklenjena.
  - Trenutno stanje politike se ob vsakem zagonu zabeleži v tabeli AccessLogs (vidno na strani Logs kot vpiši "Deletion Policy") za revizijo.
  - Lokalna izbris zaradi zadržanja podatkov je izjema: e-poštna sporočila, ki spadajo v nastavljeno obdobje zadržanja, se še vedno izbrišejo (pred izbriso jih proces zadržanja takoj odklene).
- `DeletionPolicy__MaxBulkDeleteEmails`: Zgornja meja za množično izbris na podlagi filtra (*Delete all matches*). Privzeto je `100000`. Filter, ki ustreza več e-poštnim sporočilom, bo zavrnjen z sporočilom, da ga treba zoбžiti; delo nikoli ne odreže podatkov tiho. E-poštna sporočila, zaklenjena zaradi politike zadržanja, so preskočena in poročana v statusu dela, ne pa odkljenena. Delo ob zagonu ponovno preveri to mejo in `DeletionPolicy__DeletionAllowed`, zato delo, ki je bilo v vrstici pred spremembo politike, neha delovati namesto da bi se izvajalo s staro nastavitvijo.
- `DeletionPolicy__RequireReason`: Ko je `true`, zahteva vsaka ročna izbris e-poštnega sporočila (posamezna izbris, izbriši izbrano, izbriši vse ustreznike) neprazen razlog서 največ 500 znakov. Obrezan razlog je shranjen v vstopu v dnevnik dostopa za izbris (`AccessLogs.DeletionReason`), prikazan na strani Logs in vrne ga admin REST API. Privzeto je `false`, kar ohranja obstoječi proces izbrisa nespremenjen.
- **Zaščita neustreznosti:** Ko je `IsLocked = true`, sprožitev skladnosti baze podatkov (`prevent_locked_email_changes`) blokira KAKOŠKO spremembo vrstice e-poštnega sporočila — zaščiteni so vsi stolpci, ne le seznam določenih polj. Edini izjemi sta sama `IsLocked` (tako da ostane mogoča odključenost za izbris zaradi zadržanja in uporabo politike ob zagonu) in `FolderName` (tako da lahko IMAP sinhronizacija posodobi mapo, ko je e-poštno sporočilo premeščeno na strani strežnika). Zaščita je neodvisna od stolpcev (primerjava na podlagi JSONB) in samodejno zajema prihodnje dodajanja shemi.

### 🕐 Nastavitve časovnega pasu {#timezone-settings}
- `TimeZone__DisplayTimeZoneId`: Časovni pas, ki se uporablja za prikazovano časovne žigov e-pošte v uporabniškem vmesniku. Uporablja identifikatorje časovnih pasov IANA (npr. "Europe/Berlin", "Asia/Tokyo"). Privzeto je "Etc/UCT" zaradi združljivosti s starejšimi različicami. Ob uvozu e-pošte bodo časovni žigi pretvoreni v ta časovni pas za namene prikaza.

### 🎉 ReleaseNotes Settings (Splash screen za posodobitev različice) {#releasenotes-settings-version-update-splash-screen}
- `ReleaseNotes__AppVersion`: Nizek različice, ki ga prijavi ta instanca. Primerja se z oznakami izdaj na GitHub in določa, ali obstaja novejša različica. Če je prazno, se spremembe v dnevniku (changelog) vrnejo na različico kompajlirane assemblies in opozorilo o posodobitvi ostane izklopljeno.
- `ReleaseNotes__Enabled`: Omogoči ali onemogoči splash screen za posodobitev različice (true/false). Privzeto je `true`. Ko je funkcija omogočena, bodo administratorji po posodobitvi aplikacije videli enkratni modalni okenjček s spremembami, ki prikazuje zapiske o izdaji, pridobljene iz GitHub Releases za trenutno različico. Vsak administrator lahko modal zapre in ponovno se bo pojavil le pri novi različici. Nastavite na `false`, da popolnoma onemogočite to funkcijo, vključno z opozorilom o posodobitvi.
- `ReleaseNotes__UpdateHintEnabled`: Administratorjem prikaži majhno obvestilo (toast) v spodnjem desnem kotu, ko GitHub objavi novejšo stabilno različico od nameščene različice (true/false). Privzeto je `true`. Obvestilo vodi do te izdaje in se v brskalniku zapre za vsako različico posebej. Osnutki (drafts) in predizdaje (prereleases) so prezrti. Zahteva `ReleaseNotes__AppVersion`; brez tega se nobeno opozorilo ne prikaže.
- `ReleaseNotes__UpdateCheckIntervalHours`: Kako pogosto se osveži seznam izdaj na GitHub, v urah. Privzeto je `6`. Krajši interval omogoča, da je nova različica v dolgotrajni instanci vidna hitreje, daljši interval pa zmanjša število pozivov GitHub API. Minimalna vrednost je `1`.
- `ReleaseNotes__RequestTimeoutSeconds`: Čas izteka za en poziv GitHub API, v sekundah. Privzeto je `10`. Ko čas poteče, dnevnik sprememb in opozorilo o posodobitvi ostaneta izklopljena za ta poskus namesto tega, da bi poziv obdržali odpret; naslednji prevernik bo ponovil poskus.

### 🔧 Nastavitve vzdrževanja baze podatkov {#database-maintenance-settings}
- `DatabaseMaintenance__Enabled`: Omogoči ali onemogoči samodejno dnevno vzdrževanje baze podatkov (true/false). Privzeto je `false`. Ko je funkcija omogočena, bo sistem samodejno izvajal operacije VACUUM ANALYZE za optimizacijo zmogljivosti baze podatkov in preprečevanje zadeblanja (bloat). Za več informacij si oglejte [Database Maintenance Guide](DatabaseMaintenance.md).
- `DatabaseMaintenance__DailyExecutionTime`: Čas dne, ko se mora izvesti vzdrževanje baze podatkov, v 24-urnem formatu (HH:mm). Privzeto je `02:00`. Izberite čas med nizko aktivnostjo sistema.
- `DatabaseMaintenance__TimeoutMinutes`: Najvišji dovoljeni čas za operacije vzdrževanja v minutah. Privzeto je `30`. Za večje baze podatkov povečajte to vrednost.

### 🧬 Nastavitve za deduplikacijo prilog {#attachment-deduplication-settings}
Deduplikacija prilog shrani vsako unikatno vsebino priloge le enkrat (identificirano s SHA-256) in je **ključna funkcija, ki je vedno vklopljena** – namerno ni na voljo stikala za vklapljanje/isklapljanje. Nastavljati je mogoče le spodnje parametre za obdelavo na obramo (batch) in načrtovanje. Za celovite podrobnosti po preberite [Priročnik za deduplikacijo prilog](AttachmentDeduplication.md).

- `AttachmentDeduplication__BatchSize`: Število obstoječih prilog, prenesenih v transakciji med enkratno procesnimi migracijami obstoječih podatkov. Privzeto je `200`. Večje vrednosti omogočajo hitrejše migracije, vendar uporabljajo več memorije/obremenja DB na obramo.
- `AttachmentDeduplication__DelayBetweenBatchesMs`: Ob optionalni pavzi (v milisekundah) med migracijskimi obramami za omejitev obremenitve baze podatkov na obremenjenih sistemih. Privzeto je `0` (brez pavze).
- `AttachmentDeduplication__StartupDelaySeconds`: Zavitek (v sekundah) po zagonu aplikacije, preden se začne procesna migracija v ozadju, da se omogoči zaključek migracije sheme. Privzeto je `20`.
- `AttachmentDeduplication__OrphanCleanupIntervalHours`: Interval (v urah) za stalno delujoče čiščenje (garbage collection), ki odstranjuje vsebine prilog, ki jih več ne povezuje noben e-poštni sporočilo. Privzeto je `12`. To teče neodvisno od `DatabaseMaintenance__Enabled`.
- `AttachmentDeduplication__CommandTimeoutSeconds`: Čas izteka ukaza baze podatkov (v sekundah) za operacije migracijske obrame (INSERT s SHA-256 hash funkcijo in UPDATE). Privzeto je `300` (5 minut). Povečajte to vrednost za zelo velike baze podatkov ali priloge ali pa jo zmanjšajte, če želite hitrejše zaznavanje napak. Če se obramra še vedno izteče, servis samodejno poskuša znovi z polnojšo velikostjo obrame.

### 💾 Nastavitve shirvanja računov {#account-storage-settings}
Prikaz shirvanja na račun prikazuje porabo baze podatkov (vsa polja e-pošte + priloge) za vsak račun v tabeli "Account Overview" v nadzorni plošči in tabeli "Show All" v MailAccounts. Samostojna poslužba v ozadju (`AccountStorageRefreshService`) izračuna vrednosti tako, da sečte PostgreSQL `pg_column_size` po vrstici (vključuje vsa polja e-pošte brez branja telesa e-pošte) in jih predrami v tabeli `AccountStorageCache`. Ta storitev deluje neodvisno od `DatabaseMaintenance__Enabled`.

- `AccountStorage__Enabled`: Omogoči ali onemogoči storitev osveževanja shirvanja (true/false). Privzeto je `true`. Ko je storitev omogočena, ob zagonu opravi obnavo (backfill) čakajočih računov, ki je mogoča nadaljevanje (preko `AccountStorageBackfillState`), nato pa vsakodnevno popolno osvežitev. Ko je onemogočena, se vrednosti shirvanja posodobijo le, ko so e-poštna sporočila sinhronizirana, uvožena ali izbrisana, vendar se prikazane vrednosti lahko čez čas zastarejo.
- `AccountStorage__DailyExecutionTime`: Čas dneva (24-urnski format `HH:mm`) za vsakodnevno popolno osvežitev vseh računov. Privzeto je `02:30`. Izberite čas med nizko aktivnostjo sistema.
- `AccountStorage__BackfillDelayMs`: Zamika (v milisekundah) med računi med začetno obnovo (backfill) ob zagonu. Privzeto je `5000`. Nižje vrednosti pospešijo obnovo, vendar povečajo obremenitev baze podatkov; za zelo velike arhive povečajte to vrednost, da preprečite preobremenitev baze podatkov.
- `AccountStorage__RefreshBatchDelayMs`: Zamika (v milisekundah) med računi med vsakodnevno popolno osvežitvijo. Privzeto je `1000`. Nižje vrednosti pospešijo osvežitev, vendar povečajo obremenitev baze podatkov; za zelo velike arhive povečajte to vrednost.
- `AccountStorage__CommandTimeoutSeconds`: Čas izteka ukaza baze podatkov (v sekundah) za izračun shirvanja na račun (`pg_column_size` nad vsemi vrsticami računa). Privzeto je `300` (5 minut). Izračun bere vsako vrstico e-pošte, vključno s TOAST podatki, kar lahko pri zelo velikih arhivah (250k+ sporočil) traja več kot minuto; prejšnja privzena vrednost Npgsql od 30 sekund je povzročala, da osvežitev tiho ne uspe, nadzorna plošča pa je prikazovala zastarele vrednosti. Povečajte to vrednost, če se izračun pri vašem arhivu še vedno izteče.

> 💡 **Opomba**: Vrednosti shirvanja se osvežijo takoj po vsaki sinhronizaciji, uvozu ali izbrisu zaradi politike zadržanja (retention), zato prikazane vrednosti ostanejo aktualne tudi brez dnevne osvežitve. Dnevna osvežitev služi kot varnostna mreža, ki zajame izjemne primere (npr. neposredne spremembe v bazi podatkov).

### 📝 Nastavitve beleženja {#logging-settings}
- `Logging__LogLevel__Default`: Privzeta raven beleženja za aplikacijo. Razpoložljive ravni so: `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical`, `None`. Privzeta vrednost je `Information`.
- `Logging__LogLevel__Microsoft_AspNetCore`: Raven beleženja za sporočila okvira ASP.NET Core. Privzeta vrednost je `Warning`.
- `Logging__LogLevel__Microsoft_EntityFrameworkCore_Database_Command`: Raven beleženja za ukaze baze podatkov Entity Framework. Privzeta vrednost je `Warning`.

### 🛡️ Varnostne nastavitve {#security-settings}
- `AllowedHosts`: Seznam gostujočih imen, ločenih s poglavji, ki jih je aplikaciji dovoljeno postreči. To pomaga preprečiti napade na HTTP Host header. Primer: `AllowedHosts=mailarchiver.example.com;www.mailarchiver.example.com`. **Pomembno**: V produkcijskih okoljih ne uporabljajte `*`, saj to onemogoči preverjanje host headerja.

#### 🔐 Šifriranje poveril v stanju počitv {#credential-encryption-at-rest}
Poverila za e-poštne račune (IMAP geslo, M365 client secret in MSA OAuth žetone) lahko zašifrirate v bazi podatkov. Ključ za šifriranje se shranjuje **zunaj** baze podatkov (okoljska spremenljivka / Docker secret), zato sama kopija baze podatkov ni dovolj za branje poveril.

- `Security__CredentialEncryptionKey`: Base64 kodiran 256-bitni (32 bajtov) ključ za šifriranje. Generirajte ga z:
  ```bash
  openssl rand -base64 32
  ```
  Vrednost nastavite kot okoljsko spremenljivko (priporočeno: `Security__CredentialEncryptionKey` v vašem compose文件中 ali okolju kontejnerja). Aplikacija ne podpira Docker secret v slogu `_FILE` — če uporabljate Docker secret, ga prepovejte (mount) in njegovo vsebino naložite v okoljsko spremenljivko v vašem entrypointu. Ključa nikoli ne oddajajte v `appsettings.json`. Ko je ključ konfiguriran, se poverila zašifrirajo ob zapisu, poslužba v ozadju pa enkrat zašifrirate obstoječa poverila v obliki čistega besedila.
- `Security__EncryptAccountCredentials`: Omogoči ali onemogoči šifriranje novih/posodobljenih vrednosti poveril (true/false). Privzeto je `true`. Ko ključ ni konfiguriran, se poverila shranjujejo kot čisto besedilo in ob zagonu se zabeleži opozorilo — obstoječe namestitve niso ovirane, dokler ni podan ključ.
- `Security__CredentialEncryptionBackfill`: Ali naj poslužba v ozadju ob zagonu zašifrirala obstoječa poverila v obliki čistega besedila (true/false). Privzeto je `true`. Brez konfiguriranega ključa ne bo opravilo nobene 동작.
- `Security__CredentialEncryptionKeyPrevious`: Neobvezni prejšnji ključ, uporablja se le za dešifriranje vrednosti, ki so bile zašifrirane s njim (za rotacijo ključev). Nove vrednosti so vedno zašifrirane s `Security__CredentialEncryptionKey`.

  > ⚠️ **Rotacija ključev**: po rotaciji ohranite konfiguriran `Security__CredentialEncryptionKeyPrevious` **tako dolgo, dokler niso vsa poverila ponovno zapisana** (npr. z urejanjem računa ali z avtomatskim osvežitvanjem OAuth žetonov) — obstoječih vrednosti, zašifriranih s starim ključem, sistem *ne* zašifrirá samodejno s novim ključem. Ko odstranite prejšnji ključ, bo katero koli poverilo, ki je še vedno zašifrirano s tem, nečitljivo in ga bo treba ponovno vnesti. Dokler je konfiguriran, ga morate skrbi iti tako varno kot trenutni ključ.

> ⚠️ **Ključ shranjujte varno**: Brez ključa zašifriranih poveril ni mogoče povrniti in trzeba jih vnesti ponovno. Zabeležite si ga skupaj z varnostnimi kopijami baze podatkov (toda ločeno od njih).
>
> 💡 **Obstoječe namestitve**: Nadgradite varno — dokler ni nastavljen `Security__CredentialEncryptionKey`, se nič ne spremeni. Ključ nastavite, ko ste pripravljeni; obstoječa poverila v obliki čistega besedila ostanejo čitljiva in se v ozadju zašifrirajo.

### 🔐 OIDC Configuration {#oidc-configuration}

Za podrobna navodila za nastavitev avtentikacije OpenID Connect si oglejte [OIDC Implementation Guide](OIDC_Implementation.md).

#### Basic OIDC Settings {#basic-oidc-settings}
- `OAuth__Enabled`: Omogoči ali onemogoči OIDC avtentikacijo (true/false)
- `OAuth__Authority`: URL avtoritete OpenID Connect (npr. https://sts.windows.net/{TENANT-ID}/ za Azure AD)
- `OAuth__ClientId`: ID klijenta (client ID), ki ga je dodelil vaš ponudnik identitete
- `OAuth__ClientSecret`: Tajna klijenta (client secret), ki jo je dodelil vaš ponudnik identitete
- `OAuth__DisplayName`: Neprijetno ime, ki se prikazuje na gumbu za OIDC prijavo in strani za samodejno preusmerjanje (npr. `PocketID SSO`). Če je izpuščeno, se uporabi splošni napis "Login with OAuth".
- `OAuth__ClientScopes__0`: Prva zahtevana scope (scope) od ponudnika identitete (openid)
- `OAuth__ClientScopes__1`: Druga zahtevana scope (scope) od ponudnika identitete (profile)
- `OAuth__ClientScopes__2`: Tretja zahtevana scope (scope) od ponudnika identitete (email)
- `OAuth__ResponseMode`: Neprijeten način odziva (response mode) zazahtev za avtorizacijo (`query`, `fragment` ali `form_post`). Privzeto je `form_post`, privzeto nastavitev za ASP.NET Core. Nastavite na `query` za ponudnike, ki ne podpirajo `form_post`, kot je Synology SSO Server. Poglejte [Provider Compatibility](OIDC_Implementation.md#provider-compatibility).
- `OAuth__AutoApproveUsers`: Samodejno odobrite nove OIDC uporabnike brez zahtevanja ročnega odobritve administratorja (true/false). Privzeto je `false`.

#### User Provisioning Settings {#user-provisioning-settings}
- `OAuth__AutoApproveUsers`: Samodejno odobrite nove OIDC uporabnike brez zahtevanja ročnega odobritve administratorja (true/false). Privzeto je `false`. Ko je omogočeno, so uporabniki, ki se avtenticirajo prek ponudnika OIDC, takoj aktivirani in lahko dostopajo do aplikacije. Ko je onemogočeno (privzeto), so novi OIDC uporabniki ustvarjeni kot neaktivni in zahtevajo ročno aktivacijo s strani administratorja. Za podrobne informacije poglejte [Auto-Approve OIDC Users](OIDC_Implementation.md#auto-approve-oidc-users).
- `OAuth__AdminEmails__0`, `OAuth__AdminEmails__1`, itd.: E-poštni naslovi, ki bi morali biti samodejno dodeljeni kot administratorji. Uporabniki s temi e-poštnimi naslovi bodo ob prvi OAuth prijavi ustvarjeni kot aktivni administratorji, s čimer bodo preskočili običajni postopek odobritve. Primerjava e-poštnih naslovov ni občutljiva na velike in male črke.

#### Passwordless Login Settings {#passwordless-login-settings}
- `OAuth__DisablePasswordLogin`: Onemogoči prijavo z uporabniškim imenom/geslom (true/false). Privzeto je `false`. Ko je omogočeno, je obrazec za geslo skrit **in** strežnik zavrne vsak POST za geslo, zato je na voljo le OAuth prijava. Zahteva `OAuth__Enabled=true`. Če je OAuth onemogočen, ta nastavitev nima učinka.
- `OAuth__AutoRedirect`: Samodejno preusmeri uporabnike na ponudnika OAuth (true/false). Privzeto je `false`. Zahteva, da je `OAuth__DisablePasswordLogin` nastavljen na `true`. Uporabniki bodo pred preusmeritvijo videli kratek zaslon za nalaganje.

#### Example: Full OIDC-First Configuration {#example-full-oidc-first-configuration}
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

Čeprav je namen aplikacije, da se do nje dostopa prek obversega proxyja s protokolom HTTPS, lahko nastavite tudi spletni strežnik Kestrel za uporabo SSL/TLS certifikatov. To zagotavlja končno šifriranje med obversnim proxyjem in posledo kontejnerjem aplikacije.

### Koraki konfiguracije {#configuration-steps}

1. **Generirajte ali pridobite SSL certifikat** v formatu PFX (npr. `localhost.pfx`)

2. **Dodajte naslednje okoljske spremenljivke** v svoj `docker-compose.yml` za storitev `mailarchive-app`:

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

4. **Dodajte preslikavo volumna** za certifikat:

```yaml
volumes:
  - ./data-protection-keys:/app/DataProtection-Keys
  - ./certs:/https  # Certificate directory
```

5. **Postavite datoteko certifikata** (npr. `localhost.pfx`) v direktorij `./certs` na vašem gostiteljskem sistemu.

### Razlagava okoljskih spremenljivk {#environment-variable-explanations}

- `Kestrel__Endpoints__Http__Url`: URL končnice HTTP (privzeto: http://0.0.0.0:5000)
- `Kestrel__Endpoints__Https__Url`: URL končnice HTTPS (privzeto: https://0.0.0.0:5001)
- `Kestrel__Endpoints__Https__Certificate__Path`: Pot do datoteke PFX certifikata znotraj kontejnerja
- `Kestrel__Endpoints__Https__Certificate__Password`: Geslo za datoteko PFX certifikata

> 💡 **Opomba**: Ta konfiguracija je neobvezna. Če uporabljate obversek proxy s protokolom HTTPS (priporočeno), lahko komunikacija med obverskim proxyjem in aplikacijo ostane na protokolu HTTP. Vendar pa za maksimalno varnost v občutljivih okoljih morda želite omogočiti tudi HTTPS na Kestrelu, da zašifrirate celotno pot komunikacije.

## 🔑 Upravljanje skrivnosti za produkcijo {#secrets-management-for-production}

Neposredno vstavljanje občutljivih podatkov, kot so gesla za bazo podatkov, administratorjeva poverilnica in OAuth client secrets, v `docker-compose.yml` predstavlja varnostno tveganje, še posebej, ko je datoteka shranjena v sistemu za nadzor različic. Priporočan pristop je, da te vrednosti izženete v `.env` datoteko, ki jo Docker Compose samodejno naloži.

### 📄 Datoteka `.env` {#the-env-file}

V isti direktorij kot vaša `docker-compose.yml` ustvarite `.env` datoteko z naslednjo vsebino:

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

**Pomembno**: Docker Compose samodejno prebere `.env` datoteko iz istega direktorija — tega **ne morate** navajati ročno. Vse spremenljivke, določene v `.env`, so na voljo v `docker-compose.yml` prek `${VARIABLE_NAME}` sintakse.

### 🐳 Prilagojeni `docker-compose.yml` {#adapted-docker-composeyml}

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

### 📋 `.env.example` Predloga za administratorje {#envexample-template-for-administrators}

V svojem repozitoriju ustvarite `.env.example` datoteko, ki služi kot predloga za druge administratorje. Vsežna vsebuje predvsemške vrednosti in dokumentacijo, vendar **brez dejanskih skrivnosti**:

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
- **Nastavite stroge dovoljenja za datoteke** — Omejite dostop do `.env` datoteke:
  ```bash
  chmod 600 .env
  ```
- **Uporabljajte močna gesla** — Generirajte dolga, naključna gesla (vsaj 16 znakov) z mešanico črk, številk in posebnih znakov.
- **Omejite dostop do `.env` datoteke** — Le uporabnik, ki izvaja Docker Compose, ima morati imeti dovoljenja za branje `.env` datoteke.

## 🔒 Varnostne opombe {#security-notes}

- Uporabite močna gesla in spremenite privzete poverilnice. Gesla naj bodo dolga vsaj 12 znakov in naj vključujejo mešanico velikih in malih črk, številk ter posebnih znakov. Izogibajte se uporabi pogostih besed ali podatkov, ki jih je lahko enostavno ugotoviti.
- Za produkcijo upoštevajte implementacijo HTTPS z obratovalnim proxyjem (reverse proxy).
- Priporočamo redno opravljanje varnostnih kopij PostgreSQL baze podatkov. Za podrobne postopke kopiranja in obnavljanja poglejte [Navodila za varnostno kopiranje in obnavljanje](BackupRestore.md).
