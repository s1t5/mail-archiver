# 🛠️ Navodila za nastavitev Mail Archiverja {#mail-archiver-setup-guide}

[← Nazaj na indeks dokumentacije](index.md)

## 📋 Pregled {#overview}

Ta vodič podaja podrobna navodila za nastavitev aplikacije Mail Archiver z uporabo Docker Compose.

## 🛠️ Predposemnjave {#prerequisites}

- [Docker](https://www.docker.com/products/docker-desktop)
- [Docker Compose](https://docs.docker.com/compose/install/)

## 🚀 Koraki namestitve {#installation-steps}

1. Namestite predposegnięte zahteve na svojem sistemu.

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

3. Uredite konfiguracijo baze podatkov v `docker-compose.yml` in nastavite varno geslo v spremenljivki `POSTGRES_PASSWORD` in v `ConnectionString`.

4. Če želite uporabljati avtentikacijo (kar se močno priporoča), določite `Authentication__Username` in `Authentication__Password`, ki se uporablja za uporabnika administratorja.

5. Prilagodite spremenljivo okolja `TimeZone__DisplayTimeZoneId`, da ujemate vaš izbran časovni pas (osnovna vrednost je "Etc/UCT"). Lahko uporabite katerikoli identifikator časovnega pasu IANA (npr. "Europe/Berlin", "Asia/Tokyo").

6. Po potrebnem konfigurirajte spremenljive okolja `Logging__LogLevel` za nadzor podrobnosti dnevniškega zapisa aplikacije. Za razpoložljive možnosti poglejte spodnji razdelek Nastavitve beleženja (Logging Settings).

7. Konfigurirajte obratni proxy po svoji izbiri z https in avtentikacijo za zagotavljanje varnega dostopa do aplikacije.

> ⚠️ **Pozor**: Sama aplikacija ne zagotavlja zaščitenega dostopa prek https! Mora biti nastavljena preko obratnega proxyja!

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
   - Navigacija do razdelka "Email Accounts"
   - Klik na "New Account"
   - Vnesite podrobnosti o svojem strežniku in poverilnikih
   - Shrani in začnite z arhiviranjem!
   - Če želite, ustvarite druge uporabnike in dodelite račune.

## 📚 Pojasnila okoljskih spremenljivk {#environment-variable-explanations}

### 🗄️ Povezava doฐานข้อมูล {#database-connection}
- `ConnectionStrings__DefaultConnection`: Povezovalni niz za PostgreSQLฐานข้อมูล. Po potrebi spremenite vrednosti `Host`, `Database`, `Username` in `Password`.

### 🔐 Nastavitve avtentikacije {#authentication-settings}
- `Authentication__Username`: Uporabniško ime za administrativni račun.
- `Authentication__Password`: Geslo za administrativni račun.
- `Authentication__SessionTimeoutMinutes`: Čas izteka seznama v minutah. To velja za nezačasno piškotno vrednost sešnje; uporabniki, ki ob prijavi označijo **Remember Me**, prejmejo za časovno omejeno piškotno vrednost, ki velja 7 dni. Več na strani [User Management → Remember Me](UserManagement.md#staying-signed-in-the-remember-me-checkbox).
- `Authentication__CookieName`: Ime piškotne vrednosti za avtentikacijo.
- `Authentication__CookieSameSite`: Konfigurira atribut SameSite za piškotne vrednosti za avtentikacijo, seznjo in zaščito pred CSRF. Veljavne vrednosti so:
  - `Strict` (default): Maksimalna varnost. Piškotne vrednosti se pošiljajo le pri zahtevah istega mesta (same-site). To lahko povzroči težave pri navigaciji v aplikacijo iz zunanjih povezav (npr. klik na povezavo z drugega spletnega mesta), saj obstoječa sesija ne bo prepoznana.
  - `Lax`: Priporočljivo pri uporabi obverse (reverse proxy). Piškotne vrednosti se pošiljajo pri navigacijah na najvišji ravni (top-level) in zahtevah istega mesta, kar uporabnikom omogoča sledenje zunanjim povezavam do aplikacije, hkrati pa ohranja zaščito pred CSRF za zahtevke POST.
  - `None`: Piškotne vrednosti se pošiljajo pri vseh zahtevah. Zahteva HTTPS in atribut `Secure`. Uporabite to le, če imate specifične zahteve glede medstranskega komuniciranja in razumete varnostne posledice.

### 🔌 Nastavitve REST API {#rest-api-settings}
Neobvezni REST API v načinu samo branje je **privzeto onemogočen**. Za celovit pregled poglejte [vodnik REST API](API.md).
- `Api__Enabled`: Glavno stikalo za REST API v načinu samo branje (privzeto `false`). Ko je `false`, vsi `/api/*` poti vrnejo `404`.
- `Api__AllowAttachmentDownloads`: Omogoči prenos bajt prilog prek API-ja (privzeto `true`). Ko je `false`, endpoint za priloge vrne `403`.
- `Api__AllowMessageDownloads`: Omogoči prenos celovitih sporočil prek API-ja, tako z obnovljenim `/eml` kot z izvirnim `/raw` (privzeto `true`). Ko je `false`, oba endpointa vrneta `403`. Celovito sporočilo vsebuje svoje priloge, zato morata biti **tako** to stikalo kot `Api__AllowAttachmentDownloads` nastavljena na `true`; izklop katerega koli izklopita oba endpointa.
- `Api__EnableSwaggerUi`: Razpoložljivost Swagger UI na `/apidocs` in OpenAPI dokumenta na `/apidocs/spec/v1.json` (privzeto `true`). Oba zahtevata prijavljeno v brskalniku uporabniško noto.
- `Api__DefaultPageSize`: Privzeta velikost strani za liste endpointov, če ni navedena (privzeto `20`).
- `Api__MaxPageSize`: Največja dovoljena velikost strani; večji zahtevki bodo omejeni (privzeto `100`).
- `Api__RateLimitPerMinute`: Proračun zahtevkov v fiksnem oknu na ključ API na minuto (privzeto `120`).

### 🤖 Nastavitve MCP strežnika {#mcp-server-settings}
Neobvezen MCP (Model Context Protocol) strežnik omogoča isti dostop do pošte v samo branju kot REST API AI agentom prek Streamable HTTP prenosa. **Privzeto je onemogočen**. Za celoten priročnik si oglejte [vodnik MCP](MCP.md). MCP ponovno uporablja prav tiste API ključe kot REST API (`ma_...` bearer tokens) in isto omejevanje dostopa do uporabniških računov.
- `Mcp__Enabled`: Glavno stikalo za MCP strežnik (privzeto `false`). Ko je `false`, končnica `/mcp` vrne `404`.
- `Mcp__AllowAttachmentDownloads`: Dovoli orodju `get_attachment`, da vrne bajte prilog (privzeto `true`). Ko je `false`, orodje vrne napako.
- `Mcp__DefaultPageSize`: Privzeta velikost strani, ki jo uporablja `search_emails`, ko klicatelj izpusti `pageSize` (privzeto `20`).
- `Mcp__MaxResults`: Zgornja meja velikosti strani za `search_emails`; večje vrednosti bodo omejene (privzeto `100`).
- `Mcp__MaxAttachmentBytes`: Maksimalna velikost priloge (v bajtih), ki jo bo orodje `get_attachment` vrnilo neposredno kot base64; večje priloge bodo zavrnjene (privzeto `10000000` ≈ 10 MB).
- `Mcp__AllowMessageDownloads`: Dovoli orodju `get_email_eml` in `get_email_raw`, da vrneta celotna sporočila (privzeto `true`). Ko je `false`, orodja vrneta napako. Celovito sporočilo vsebuje svoje priloge, zato morata biti **tako** to stikalo kot `Mcp__AllowAttachmentDownloads` nastavljena na `true`; izklop katerega koli od obeh onemogoči oba orodja.
- `Mcp__MaxMessageBytes`: Maksimalna velikost sporočila (v bajtih), ki jo bosta orodja `get_email_eml` in `get_email_raw` vrnila neposredno; večja sporočila bodo zavrnila (privzeto `10000000` ≈ 10 MB).
- `Mcp__RateLimitPerMinute`: Proračun zahtev v fiksnem oknu na API ključ na minuto (privzeto `120`).

### 📨 Nastavitve MailSync {#mailsync-settings}
- `MailSync__IntervalMinutes`: Interval v minutah med sinhronizacijo e-pošte. To je globalni z умолчанию; vsak račun lahko prepiše ta interval posamezno na strani za ustvarjanje/urejanje (pustite prazno, da uporabite to privzeto vrednost).
- `MailSync__FullSyncIntervalHours`: Neobvezna globalna privzeta vrednost za samodejne popolne ponovne sinhronizacije, v urah. Ko ni nastavljena (privzeto), se ne izvaja nobena samodejna popolna sinhronizacija, razen če je na strani za ustvarjanje/urejanje nastavljena vrednost `FullSyncIntervalHours` za posamezen račun. Vrednosti za posamezen račun prepišejo to globalno privzeto vrednost.
- `MailSync__TimeoutMinutes`: Čas izteka sinhronizacije za posamezen račun v minutah. Sinhronizacija, ki traja dlje, se ustavi pri naslednji mejni mejniku sporočila, ohrani svoje kontrolne točke in nadaljuje pri naslednjem zagonu; naloga se prijavi kot `Timed Out` in `LastSync` se ne napreduje. Velja le za načrtovane sinhronizacije; sinhronizacija, začeta iz uporabniškega vmesnika (ročna sinhronizacija ali popolna ponovna sinhronizacija), poteka brez časovnega izteka. `0` (privzeto) ali katera koli nepozitivna vrednost pomeni brez časovnega izteka. Pred nadgradnjo preverite vrednost, če sinhronizirate velike nabiralnike. Poglejte [Synchronization.md](Synchronization.md#-stopping-a-sync-early).
- `MailSync__ConnectionTimeoutSeconds`: Čas izteka povezave za IMAP povezave v sekundah.
- `MailSync__CommandTimeoutSeconds`: Čas izteka ukaz za IMAP ukaze v sekundah.
- `MailSync__AlwaysForceFullSync`: Ali naj vedno izsilite popolno sinhronizacijo (true/false).
- `MailSync__IgnoreSelfSignedCert`: Ali želite ignorirati samodejan podpisana certifikata (true/false).
- `MailSync__MaxConcurrentSyncs`: Koliko računov se lahko sinhronizira hkrati. Privzeto `1` (zaporedno, združljivo nazaj). Čeževalnik ponovno napolni prosta mesta, ko ta postanejo prosti, namesto da bi čakal na celotno paketo, zato ena počasna nabiralnik ne zadržuje več drugih. Povečajte za hkrano sinhronizacijo več računov — upoštevajte omejitve števila zahtev ponudnika in lokalno porabo virov. Poglejte [Synchronization.md](Synchronization.md#-how-accounts-are-scheduled).
- `MailSync__InterAccountDelaySeconds`: Neobvezno zamikanje (stagger delay) v sekundah, ki se uporabi ob koncu vsake naloge sinhronizacije računa. Privzeto `0` (brez zamikanja). Uporabno za izogibanje kratkim udarom ob začetku, ko je `MaxConcurrentSyncs > 1`.
- `MailSync__MaxIssuesPerKind`: Koliko težav vsakega pomena naloga sinhronizacije zapomni za stran računa. Neuspeli mapni, manjkajoče mape in neuspela sporočila se proračunirajo posebej, zato množica ene vrste ne lahko izloči drugih iz pogleda; vse zunaj proračuna se šteje namesto shranjeno. Privzeto `20`. `0` izklopi podrobnosti in pusti le številke. Poglejte [Synchronization.md](Synchronization.md#-observing-the-sync).
- `MailSync__GlobalExcludedFolders__<n>`: Mape, izključene iz sinhronizacije za **vsak** račun, poleg seznama izločenih map za vsak račun posebej. Privzeto prazno, zato obstoječe nastavitve niso ov prispečene. Oba seznama sta **dodajena** — mapa je preskočena, če ustreza kateremu koli izmed njima — in oba uporabljata iste pravila ujemanja: natančno ujemanje na celotno pot, natančno ujemanje na ime mape, ujemanje z sufiksom poti (tako da `Drafts` tudi ustreza `INBOX/Drafts` in `INBOX.Drafts`) in vse pod mapo, ki jo vnos navede, ko je `MailSync__ExcludeSubfolders` vklopljen. Ujemanje je nepomembno glede na velikost črk (case-insensitive). Uporabno pri uvozu številnih nabiralnikov iz istega strežnika, ko je alternativa vzdrževanje identičnega seznama izločenih map na vsakem računu. Brez privzetega izločanja map; to, katera imena je vredno navesti, je odvisno od strežnika in njegovega jezika. Primer za drevo nabiralnika, ki vsebuje tudi mape za koledar in kontakte:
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
- `MailSync__ExcludeSubfolders`: Ali vnos za izključitev pokriva tudi mape pod tisto, ki jo navaja. Velja tako za seznam za posamezen račun kot za tistega za celotno namestitev, in za oba ponudnika. Privzeto `false`, kar ujemajo obnašanje, preden je bila možnost na voljo: vnos `Deleted Items` ustreza samo tisti mapi, drevo pa se ohrani zunaj arhive z navedbo njegove koreninske mape in vsake mape pod njo. Nastavite na `true`, da vnos zajema tudi drevo pod njim — vnos `Deleted Items` nato tudi ohrani `Deleted Items/2024` in preostanek te ve branch zunaj arhive. Pravilo se navezuje na ločilo poti, zato prevzame cele mape in nikoli del imena: `Archive` pokriva `Archive` in `Archive/Team`, ter pusti neopravčano mapo z imenom `Team Archive Review`. Tudi `.` šteje kot ločilo, na enak način kot ga obravnava pravilo sufiksa poti.

### 📧 Nastavitve shranjevanja originalnih sporočil {#original-message-storage-settings}

Privzeto arhiv ohranja le razčlenjene dele e-pošte, zato je izvoženi `.eml` rekonstrukcija: kodiranje prenosa, MIME meje in prepogib v zagotavljavo (header folding) se razlikujejo od prejetega sporočila, prav tako pa DKIM podpisi niso več preverljivi. S `RawMessages:Enabled` se shrani tudi celotno originalno sporočilo.

| Parameter | Default | Namen |
|-----------|---------|---------|
| `RawMessages__Enabled` | `false` | Shranjuj original vsake novo arhivirane e-pošte. |
| `RawMessages__Storage` | `postgres` | Kje se nahajajo bajti: `postgres` ali `filesystem`. |
| `RawMessages__MaxMessageSizeMb` | `50` | Večja sporočila se arhivirajo brez njihovega originala. `0` = ni omejitve. |
| `RawMessages__IncludeGraph` | `true` | Shranjuj tudi originale za Microsoft 365 (Graph) račune. |
| `RawMessages__FileSystem__BasePath` | `RawMessages` | Direktorij za datoteke sporočil. Mora kazati na montiran volumen v Docker. |
| `RawMessages__FileSystem__ShardDepth` | `2` | Stopnje direktorijev, na katrih je razdeljena id e-pošte. |
| `RawMessages__FileSystem__VerifyChecksumOnRead` | `true` | Preveri SHA-256 ob vsem prenosu. |
| `RawMessages__FileSystem__OrphanCleanupEnabled` | `true` | Odstrani datoteke sporočil, na katere se nobena e-pošta ne nanaša. |
| `RawMessages__FileSystem__OrphanCleanupIntervalHours` | `24` | Kako pogosto te čiščenje teče. |
| `RawMessages__FileSystem__OrphanCleanupGraceHours` | `24` | Datoteke, novejše od tega, se nikoli ne odstrijo. |
| `RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds` | `300` | Zamika pred prvim čiščenjem po zagonu, da se uvoz, ki še vedno piše, ne zbere. |
| `RawMessages__IntegrityCheck__Enabled` | `false` | Izvedi načrtovan prehod integritete nad vsakim shranjenim originalom. |
| `RawMessages__IntegrityCheck__IntervalHours` | `168` | Kako pogosto teče celotni prehod. |
| `RawMessages__IntegrityCheck__BatchSize` | `200` | Sporočila preverjena po paketu; kontrolna točka napreduje po paketu. |
| `RawMessages__IntegrityCheck__StartupDelaySeconds` | `300` | Zamika pred prvim prehodom po zagonu. |

S `RawMessages__IntegrityCheck__Enabled` pozadinski prehod izračuna hash vsakega shranjenega originala in ga primerja s sumarno vrednostjo, zabeleženo ob času arhiviranja, na obeh skladiščih. Prehod je razdeljen na pakete in varen pri ponovnem zagonu: kazalnik in številniki so v enem vrstnem zapisu stanja, zato se ponovni zagon nadaljuje tam, kjer se je prejšnji tek teče; zaključen prehod pa se ponovno začne po `IntervalHours`. Neskladja, manjkajoče datoteke in originali, ki jih ni mogoče brati ali dekomprimirati, so zabeleženi na stopnji napake z id e-pošte. Neuspel prehod se ponovi pet minut kasneje od njegove kontrolne točke.

!!! warning "Fizična struktura (filesystem backend) potrebuje montiran volumen"
    Z `RawMessages__Storage=filesystem` datoteke sporočil zunaj baze podatkov.
    Brez veznega monta (bind mount) se nahajajo v zapisljivem sloju kontejnerja in se ob naslednjem ponovnem ustvarjanju kontejnerja izgubijo, medtem ko zapisi v bazi podatkov preživijo. Varnostno kopirajte direktorij skupaj s kopijo baze podatkov.

Za celovit opis poglejte **[Original Message Storage](RawMessages.md)**: kje se posluža original, skladišča, kako premakniti obstoječa sporočila med njimi s `--migrate-raw-storage` in kaj varnostno kopirati.

### 📈 Nastavitve spremljanja {#monitoring-settings}

| Parameter | Default | Namen |
|-----------|---------|---------|
| `Health__SyncStaleMinutes` | `0` | Omogočeni računi, starejši od tega, povzročijo poročilo `/api/v1/health` `Degraded`. `0` onemogoči preverjanje. |
| `Metrics__Enabled` | `false` | Omogoči končnico (endpoint) za Prometheus metrike in njen zatežni zavihek (refresh loop). |
| `Metrics__RefreshMinutes` | `5` | Kako pogosto se znova zgradi posnetek metrik. Vrednosti pod 1 se zvišajo na 1. |

Končnici (endpoints) za stanje (health) in metrike zahtevajo ključ API administratorja in `Api__Enabled=true`.
Preverjanje življenja (liveness check) samega kontejnerja je neavtorizirano in ne zahteva konfiguracije. Za končnice, imena metrik, konfiguracijo Prometheus in preverjanje zdravja Dockerja poglejte **[Health and Metrics](Monitoring.md)**.

### 📤 Nastavitve BatchRestore {#batchrestore-settings}
- `BatchRestore__AsyncThreshold`: Število e-poštnih sporočil, ki sproži asinkrono obdelavo.
- `BatchRestore__MaxSyncEmails`: Največ number e-poštnih sporočil za sinhrono obdelavo.
- `BatchRestore__MaxAsyncEmails`: Največ number e-poštnih sporočil za asinkrono obdelavo.
- `BatchRestore__SessionTimeoutMinutes`: Čas izteka seance za batch restore v minutah.
- `BatchRestore__DefaultBatchSize`: Privzeta velikost paketa (batch size) za operacije z e-pošto.

### 🏢 Nastavitve upravljanja s tenantom {#tenant-management-settings}
- `TenantManagement__MaxSelectedMailboxes`: Najvišji število poštovnih predalov, ki jih je mogoče dodati v eni operaciji upravljanja s tenantom. Privzeto je `1000`. To vrednost povečajte za zelo velike tenantov ali jo znižajte, da preprečite nenamerno masovno uvoz. Ko je omejitev presežena, operacija zavrhnemo z napako pri preverjanju podatkov in računi niso ustvarjeni. Za podrobnosti po glejte [M365 Tenant Import Guide](M365TenantImport.md).

### 🐄 Nastavitve Mailcow {#mailcow-settings}
- `Mailcow__MaxSelectedMailboxes`: Najvišja številka poštovnih predalov, ki jih je mogoče pripraviti v enem samem postopku aktivacije Mailcow. Privzeto je `1000`. Zmanjšajte to vrednost, da preprečite nenamerno masovno pripravljanje, ali jo povečajte za velike primere. Če je omejitev presežena, se računi ne ustvarijo. Za podrobnosti poglejte [Mailcow Instances](Mailcow.md).
- Integracija Mailcow dodatno zahteva `Security__CredentialEncryptionKey` (poglejte [Security Settings](#-security-settings)). Povezovanje primera in aktivacija poštovnih predalov sta zavržena, dokler je šifriranje poveril onemogočeno, zato API key in ustvarjena gesla aplikacij ne moreta biti nikoli shranjena kot navadni besedilo.
- Za odhodni dostop je potreben dostop do Mailcow HTTPS API in do IMAP gostitelja prek TLS (običajno port `993`).

### 📦 Nastavitve BatchOperation {#batchoperation-settings}
- `BatchOperation__BatchSize`: Velikost paketa (batch size) za operacije z e-pošto.
- `BatchOperation__PauseBetweenEmailsMs`: Premor med posameznimi e-poštnimi sporočili v milisekundah.
- `BatchOperation__PauseBetweenBatchesMs`: Premor med paketi v milisekundah.

### 📤 Nastavitve za prenos (Offload Settings) {#offload-settings}
Nastavitve za [date-windowed offload](Offload.md). Vse privzete vrednosti ponovijo vedenje, ki ga je aplikacija imela, preden je ta funkcija obstajala, zato namestitev, ki ne konfigurira tega razdelka, ni ovirana.
- `Offload__MaxConcurrentJobs`: Koliko oprav (jobs) za ponastavitev (restore) ali prenos (offload) lahko teče hkrati. Privzeto je `1`, kar ohranja strogo zaporedno obdelavo, ki jo je vrstica oprav vedno uporabljala. Ne glede na to vrednost teče največ ena oprav na ciljno poštno sandak.
- `Offload__PrefetchMaxMessages`: Zgornja meja za število sporočil, ki so indeksirana iz ciljnega poštnega sandaka za zaznavanje dvojnikov. Privzeto je `500000`. Nad to vrednostjo se preverjanje zoži na eno mapo in zabeleži, da je obseg bil zmanjšan.
- `Offload__ExcludedSourceFolders__0`, `__1`, ...: Mapice izvora, ki se nikoli ne prenesejo, ki se ujemajo pred preimenovanjem in pokrivanjem podmap. Privzeto so prazne.
- `Offload__FolderRenameMap__<SourceFolder>`: Prepiše začetne dele poti mapice izvora, na primer `Offload__FolderRenameMap__Sent Items=Sent`. Privzeto je prazno.
- `Offload__MarkAsSeen`: Ali je dodana pošta označena kot prebrana. Privzeto je `true`, kar ustreza obstoječemu vedenju pri ponastavitvi.

Obeh nastavitvah map je namerno pustilo praznih: prepisovanje ali izbrisovanje map brez izrecne zahteve bi presenetilo vsakogar, ki že uporablja pot za ponastavitev. Zato zagon brez konfiguracije migrira vse, vključno s mapami s spamom, in ustvari drugo množico posebnih map poleg tistih pri cilju.

### 📊 Nastavitve sledenja širini pasovnega hrbata {#bandwidth-tracking-settings}
- `BandwidthTracking__Enabled`: Omogoči ali onemogoči sledenje širini pasovnega hrbata za obdelavo omejitev hitrosti IMAP (true/false). Privzeto je `false`. Ko je funkcija omogočena, sistem sledi uporabi pasovnega hrbata na račun in lahko ustavi sinhronizacijo, ko so dosežene omejitve ponudnika. Za podrobne informacije poglejte [Rate Limit Handling](RateLimitHandling.md).
- `BandwidthTracking__DailyLimitMb`: Dnevna omejitev prenosov v megabajtih na račun. Privzeto je `25000` (25 GB). Za ponudnike z omejitvami pasovnega hrbata nastavite to vrednost tako, da ustreza njihovi omejitvi hitrosti (npr. `2500` za ponudnike z dnevno omejitvijo okoli ~2500 MB). Sistem bo ustavil sinhronizacijo, ko bo dosežena ta omejitev.
- `BandwidthTracking__WarningThresholdPercent`: Delež dnevne omejitve, pri katerem se zabeležijo opozorilna sporočila. Privzeto je `80`. Ko uporaba pasovnega hrbata doseže ta odstotek, se zabeležijo opozorila, da bi pomagali spremljati približevanje omejitvam.
- `BandwidthTracking__PauseHoursOnLimit`: Število ur za ustavitev sinhronizacije, ko je dosežena dnevna omejitev. Privzeto je `24`. Po tem obdobju se zastavica omejitve samodejno izbriše in sinhronizacija nadaljuje.
- `BandwidthTracking__TrackUploadBytes`: Ali slediti tudi širini pasovnega hrbata za nalaganje (true/false). Privzeto je `false`. Večina IMAP ponudnikov omejuje le prenose, zato to običajno ni potrebno.

### 🎯 Nastavitve izbire {#selection-settings}
- `Selection__MaxSelectableEmails`: Najvišja števila e-poštnih sporočil, ki jih je mogoče izbrati hkrati.

### 👁️ Nastavitve ogleda (Zasebnost in prikaz) {#view-settings-privacy-display}
- `View__DefaultToPlainText`: Nadzoruje privzeto vrsto ogleda e-pošte za zasebnost in preprečevanje sledenja (true/false). Privzeto je `false`.
  - Ko je nastavljeno na `true`: E-pošta se privzeto odpre v obliki besedila (plain-text), kar preprečuje samodejno nalaganje sledilnih pikselov, zunanjih slik in spletnih žarometov. To je priporočljivo za uporabnike, ki skrbijo za sledenje e-pošte in zasebnost.
  - Ko je nastavljeno na `false`: E-pošta se privzeto odpre v HTML obliki, s prikazom oblikovane e-pošte z slikami in slogi.
  - Uporabniki lahko med HTML in obliki besedila preklapljajo z gumbom na strani s podrobnostiami e-pošte (vidno le, ko sta na voljo oba formata).
  - Povezava "Full View" upošteva trenutno izbrano vrsto ogleda.

- `View__BlockExternalResources`: Blokira zunanje vire (oddaljene slike, zunanj CSS, zunanje skripte, spletne police itd.) v HTML pregledih e-pošte, da prepreči sledenje in izboljša zasebnost (true/false). Privzeto je `false`.
  - Ko je nastavljeno na `true`: Zunanji viri so filtrirani pri prikazovanju HTML e-pošte. Prikazane so le vsebine v liniji (inline) in podatkovni URIs (vključno z vključnimi prilogami prek `cid:` referenc).
  - Ko je nastavljeno na `false`: HTML e-pošta se prikazuje z vsemi svojimi prvotnimi zunanjimi viri.
  - **Pomembno**: Ta nastavitev vpliva le na **prikaz** e-pošte. Arhivirana e-pošta je v bazi podatkov shranjena popolnoma nespremenjena, z ohranjenim vsemi prvotnimi vsebine.
  - Blokirani viri vključujejo:
    - Oddaljene slike (sledilni piksel, zunanje slike, ki so shranjene na strežnikih)
    - Zunanje CSS stilske okraje
    - Zunanje police prek @font-face
    - Zunanje CSS uvoze prek @import
    - Zunanje slike ozadja
  - dovoljeni viri:
    - Vključene slike, vključene kot data: URIs
    - Vključene priloge, na katere se nanašajo prek cid: URIs
    - Vključeni CSS slogi in oznake slogov (style tags)
  - Ta nastavitev deluje neodvisno od `DefaultToPlainText` in zagotavlja dodatno plast zaščite zasebnosti pri ogledu HTML e-pošte.

### 📊 Nastavitve nadzorne plošče {#dashboard-settings}
- `Dashboard__ShowDirectionSplits`: Ali kartice številnic vključujejo svoje dele za prejemano in pošiljanje, kartica računa pa število različnih domen. Privzeto je `true`. Če nastavite na `false`, se te številke ne izračunajo, temveč so namesto izračunavanja skrite: številniki prikazujejo navadno število, število prilog pa ne izvaja povezovanja z e-pošto, na katero je navezana, kar je edino poizvedbo, ki jo ti deli dodajo.
- `Dashboard__SelectablePeriods`: Ali grafi na nadzorni plošči ponujajo ločljivost, obdobje in puščice za njihovo premikanje. Privzeto je `true`. Če nastavite na `false`, grafi prikazujejo zadnjih dvanajst mesecev po mesecih in pošiljatelje celotnega arhivov, API končnica za grafi odgovarja, kot da ne bi obstajala, in najstarejši datum pošiljanja ni iskan.
- `Dashboard__CacheSeconds`: Kako dolgo so izračunana statistična podatki nadzorne plošče (skupni zneski s pripadajočimi deli za prejemano in pošiljanje, številke na račun, serije grafov, najpogostejši pošiljatelji, nedavni e-poštni sporočili, velikost baze podatkov) shranjeni v predpomnilniku strežnika v spominu. Privzeto je `60` sekund. Nastavite na `0`, da onemogočite predpomnjepenje in vedno ponovno izračunate statistiko. Vsaka izbira ločljivosti in obdobja za graf je shranjena posebej, zato nadzorna plošča, ki se preključa med izbira, shrani en zapis za vsako izbiro. Višje vrednosti zmanjšajo obremenitev baze podatkov v velikih okoljih na račun zastarelih številk. Značke statusa sinhronizacije, vrednosti shranjevanja in seznam nedavnih e-poštnih sporočil se vedno pridobijo v živo in niso vplivni na ta predpomnilnik.
- `Dashboard__RefreshIntervalMinutes`: Kako pogosto storitev v ozadju `DashboardStatsRefreshService` ponovno izračuna zahtevne agregacije nadzorne plošče (skupna števila s pripadajočimi deli za prejemano in pošiljanje, številke na račun, število domen računov, privzeto serijo grafov z najpogostejšimi pošiljatelji, velikost baze podatkov) v tabelo baze podatkov `DashboardStatsCache`. Pri namestitvah z več milijoni sporočil nadzorna plošča bere te pripravljene vrednosti namesto agregiranja celotnega arhivov v poti zahteve, kar prvi nalaganje iz ~10 sekund spremeni v milisekunde. API končnica za grafi odgovarja na privzeto izbiro (meseci v obdobju enega leta, prejemani pošiljatelji, trenutno obdobje) iz istega vrstice, zato se ob vrnitvi k njej prikažejo številke ob prvem çizlenju; vsaka druga izbira se izračuna ob zahtevi in ostane v zgornjem predpomnilniku v spominu. Privzeto je `15` minut. Nastavite na `0`, da onemogočite osveževanje v ozadju; nadzorna plošča nato ponovno izračuna statistiko v živo (ob še vedno veljavnem predpomnilniku v spominu, kot je navedeno zgoraj). Priporočeno je upoštevati, da lahko prikazane vrednosti zaostajajo za največ konfigurirano intervalno vrednost v primerjavi z dejanskim stanjem arhivov. Vrstica, izračunana z drugimi vrednostmi `ShowDirectionSplits` ali `SelectablePeriods` kot so trenutne, se ne uporabi; nadzorna plošča izračunava v živo do naslednjega osveževanja.

### 🔄 Nastavitve opravil {#jobs-settings}
- `Jobs__RefreshSeconds`: Kako pogosto se stran s prostozdelovnimi opravili samodejno osvežuje, ko je odpreta zavihka v brskalniku. Privzeta vrednost je `30` sekund. Nastavite na `0`, da izklopite samodejno osveževanje in ga izvedete ročno. Vsako osveževanje ponovno zgradi stran iz vseh osmih virov opravil, zato na namestitvah z veliko računov daljši interval zmanjša obremenitev, ki se množi z vsakim odprtim zavihkom na strani.

### 🗃️ Nastavitve Npgsql {#npgsql-settings}
- `Npgsql__CommandTimeout`: Čas izteka za ukaze baze podatkov v sekundah.

### 📥 Nastavitve nalaganja {#upload-settings}
- `Upload__MaxFileSizeGB`: Največja velikost datoteke za nalaganje v GB.
- `Upload__KeepAliveTimeoutHours`: Čas izteka (keep alive timeout) za nalaganje v urah.
- `Upload__RequestHeadersTimeoutHours`: Čas izteka za zaglavja zahtev (request headers) v urah.

### 📂 Nastavitve lokalnega uvoza {#local-import-settings}
- `LocalImport__AllowedPaths__0`, `LocalImport__AllowedPaths__1`, itd.: Seznam dovoljenih lokalnih direktorijev, iz katerih lahko CLI povelki za uvoz (`--import-mbox`, `--import-eml`) bere datoteke. Vsak vpis je pot znotraj kontejnerja. Datoteke za uvoz morate montirati v enega izmed teh direktorijev z uporabo Docker volumnov. Privzeto: `/data/import` (samodejno nastavljeno na `/app/uploads` kot nadomeščalca).
  - Ob uporabi `docker exec` za zagon povelka za uvoz mora biti pot do datoteke, podane preko `--file`, znotraj ene izmed dovoljenih poti.
  - Ta varnostni ukrep preprečuje proizvoljen dostop do datoteke sistema iz CLI povelkov.
  - Za različne vire uvoza je lahko konfiguriran več poti.
  - Za podrobne navodila uporabe poglejte [CLI povelke](CLI.md).

### 📬 Nastavitve za SMTP uvoz {#smtp-ingest-settings}
Izbirni SMTP posluševalec sprejme pošta, ki jo pošlje amodalni MTA, in jo arhivira v preslikana računa. Privzeto je onemogočen in nikoli ne pošilja pošte. Za pravila preslikovanja, postopek beleženja Mailcow in TLS poglejte [vodnik za SMTP uvoz](SmtpIngest.md).
- `SmtpIngest__Enabled`: Vklopi posluševalca (privzeto `false`).
- `SmtpIngest__Endpoints__0__Address`, `SmtpIngest__Endpoints__0__Port`, itd.: Poslušalni vtiki (sockets). Blok ponovite za več kot eno končnico. Privzelišni naslov `127.0.0.1`, privzelična vrata `2525`.
- `SmtpIngest__Endpoints__0__ImplicitTls`: `true` pričakuje TLS že od prvega bajta (SMTPS); `false` s certifikatom ponuja STARTTLS (privzeto `false`).
- `SmtpIngest__Endpoints__0__CertificatePath`, `SmtpIngest__Endpoints__0__CertificatePassword`: PFX/PKCS#12 certifikat in njegova geslo. Brez certifikata je vrata v besedilu (plain text).
- `SmtpIngest__MaxMessageSizeMb`: Največja sprejeta sporočilo v MB (privzeto `100`).
- `SmtpIngest__DefaultFolder`: Ime mapi, shranjene na arhiviranem e-poštnem sporočilu (privzeto `INBOX`).
- `SmtpIngest__AcceptUnknownRecipients`: `true` sprejme nepreslikanega prejemnika in zavrne sporočilo z odzivom `250` po DATA; `false` ga zavrne pri RCPT z `550` (privzeto `true`).
- `SmtpIngest__RequireAuthentication`, `SmtpIngest__Username`, `SmtpIngest__Password`: Zahtevajo AUTH s pripadajočimi enokratno konfiguriranimi podatki (privzeto `false`). Vsaka končnica potrebuje certifikat (`CertificatePath`): `AUTH` se ponuja le prek TLS, brez certifikata pa je vsako sporočilo zavrnjeno z `530`. Za več informacij si oglejte [Avtentikacija zahteva TLS](SmtpIngest.md#authentication-needs-tls).
- `SmtpIngest__DeliveryLogRetentionDays`: Starost v dneh, po katerih jih vzdrževalni proces baze podatkov odstrani iz dnevnika dostave (privzeto `30`, `0` jih ohranja).

### 📄 Nastavitve uvoza CSV {#csv-import-settings}
- `CsvImport__MaxRows`: Najvišja število vrstic CSV-ja (poštovnih predalov), obdelanih pri enem samem massovnem uvozu. Privzeta vrednost je `5000`. Za velike implementacije povečajte to vrednost; za omejitev vpliva posameznega teka uvoza na obremenitev baze podatkov jo znižajte.
- `CsvImport__MaxFileSizeBytes`: Najvišja dovoljena velikost (v bajtih) naložene CSV datoteke. Privzeta vrednost je `10000000` (10 MB). Če je potrebno, prilagodite to vrednost svojim omejitvam nalaganja.
- Za podrobne navodila za uporabo massovnega uvoza IMAP računov prek CSV poglejte [Account Import Guide](Account-Import.md).

### 📤 Nastavitve izvoza revizijskega poročila {#audit-export-settings}
Nastavitve za stran za izvoz revizijskih podatkov (samo za administratorje, dostopna s strani Logs). Izvoz ustvari ZIP paket s tabelnimi masovnimi podatki (INDEX.XML + CSV tabele + DTD) iz obstoječega arhiviv za zunanje revizijske orodje. Za podrobnosti o uporabi si oglejte [Audit Data Export Guide](AuditExport.md).
- `AuditExport__DataSupplierName`: Privzena vrednost za polje obrazca "Data supplier name", ki identificira vašo organizacijo v izvoženem indeksnem 파일u. Privzeto: prazno.
- `AuditExport__DataSupplierLocation`: Privzena vrednost za polje obrazca "Data supplier location" (npr. sedež podjetja). Privzeto: prazno.
- `AuditExport__Comment`: Privzena vrednost za polje obrazca "Comment", ki je vključeno kot prost tekst v izvoženem indeksnem datoteki. Privzeto: prazno.
- `AuditExport__OutputDirectory`: Direktorij, kjer so shranjene ustvarjene ZIP datoteke. Relativne poti se razrešujejo glede na korenino vsebine aplikacije. Privzeto: `exports/audit`.
- `AuditExport__RetentionDays`: Število dni, po katerih dnevno čiščenje izbriše dokončane datoteke izvoza. Privzeto: `30`.
- `AuditExport__MaxRangeYears`: Največji dovoljeni časovni razpon med začetnim in končnim datumom obdobja izvoza. Privzeto: `10`.
- Polja obrazca so predpolnjena s temi privzetimi vrednostmi, vendar jih je mogoče urediti za vsak izvoz posebej.
- Vsak izvoz v dostopni dnevnik zapisuje vnos o začetku in vnos o rezultatu (tip "Audit Data Export"), tako da je zgodovina varna pred spremembami brez kakršnih koli sprememb sheme DB.

### 🔒 Nastavitve politike brisanja {#deletion-policy-settings}
- `DeletionPolicy__DeletionAllowed`: Nadzoruje, ali je dovoljeno ročno brisanje arhiviranih e-poštnih sporočil (true/false). Z умолчанию je `true`. Ko je nastavljeno na `false`:
  - Vsa arhivirana e-poštna sporočila so ob zagonu zaklenjena (`IsLocked = true`) prek sprožial skladnosti v bazi danych, kar preprečuje kakršne koli spremembe ali brisanje na ravni baze podatkov.
  - Ročno brisanje (posamezne in množične) je blokirano na ravni aplikacije z besedilom o napaki.
  - Privzete vrednosti v stolpcih so prilagojene tako, da so tudi novo uvožena e-poštna sporočila zaklenjena.
  - Trenutno stanje politike se ob vsakem zagonu zabeleži v tabeli AccessLogs (vidno na strani Logs kot vnesi "Deletion Policy") za potrebe revizije.
  - Brisanje glede lokalnega zadrževanja je iz exceptions: e-poštna sporočila, ki spadajo pod nastavljeno obdobje zadrževanja, se še vedno izbrišejo (pred brisanjem v procesu zadrževanja so takoj odključena).
- `DeletionPolicy__MaxBulkDeleteEmails`: Zgornja meja za množično brisanje na podlagi filtra (*Delete all matches*). Z умолчанию je `100000`. Filter, ki ustreza več e-poštnih sporočil, bo zavrnjen z sporočilom, ki zahteva zočitev filtra; naloga nikoli ne skrajša števila sporočil tiho. E-poštna sporočila, ki jih je zaklenila politika zadrževanja, so preskočena in poročana v statusu naloge, ne odklenejo pa jih. Naloga ob začetku ponovno preveri to omejitev in `DeletionPolicy__DeletionAllowed`, zato se naloga, ki je bila v vrstici pred spremembo politike, ustavi namesto tega, da bi tečala s starimi nastavitvami.
- `DeletionPolicy__RequireReason`: Ko je `true`, zahteva vsako ročno brisanje e-poštnega sporočila (posamezno brisanje, izbriši izbrano, izbriši vse ustreznike) neprazen razlog서 največ 500 znakov. Obrezan razlog je shranjen v vstopu v dnevniku dostopa za brisanje (`AccessLogs.DeletionReason`), prikazan na strani Logs in vrne ga admin REST API. Z умолчанию je `false`, kar ohranja obstoječ potek brisanja nespremenjen.
- **Zaščita nepozabljivosti:** Ko je `IsLocked = true`, sprožial skladnosti baze podatkov (`prevent_locked_email_changes`) blokira KAKŠNO KOLI spremembo vrstice e-poštnega sporočila — vsi stolpci so zaščiteni, ne le seznam določenih polij. Edini izjemitni stolpci sta `IsLocked` samo po sebi (tako da ostane mogoča odkljunitev za brisanje zaradi zadrževanja in uporabo politike ob zagonu) in `FolderName` (tako da lahko IMAP sinhronizacija posodobi mapo, ko je e-poštno sporočilo premeščeno na strani strežnika). Zaščita je neodvisna od stolpcev (primerjava na podlagi JSONB) in samodejno pokriva prihodnje dodajanja v shemo.

### 🕐 Nastavitve časovnega pasu {#timezone-settings}
- `TimeZone__DisplayTimeZoneId`: Časovni pas, ki se uporablja za prikazovano časovne žigov e-pošte v uporabniškem vmesniku. Uporablja IANA identifikatorje časovnih pasov (npr. "Europe/Berlin", "Asia/Tokyo"). Privzeto je "Etc/UCT" zaradi združljivosti s starejšimi različicami. Ob uvozu e-pošte bodo časovni žigi pretvoreni v ta časovni pas za namene prikaza.

### 🎉 ReleaseNotes Settings (Version Update Splash Screen) {#releasenotes-settings-version-update-splash-screen}
- `ReleaseNotes__AppVersion`: String verzije, ki ga prijavlja ta instanca. Ta string se primerja z oznakami izdaj na GitHubu in določa, ali obstaja novejša izdaja. Če je prazno, se spremembe v ločniku (changelog) preklopijo na verzijo kompajlirane assemblies in ukaz za posodobitev ostane izklopljen.
- `ReleaseNotes__Enabled`: Omogoči ali onemogoči pojavno okno za posodobitev verzije (true/false). Privzeto je `true`. Ko je funkcija omogočena, bodo administratorji po posodobitvi aplikacije videli enkratno pojavno okno s spremembami, ki prikazuje zapis sprememb, pridobljen iz GitHub Releases za trenutno različico. Vsak administrator lahko okno zapre in ponovno se bo pojavilo le pri novi različici. Nastavite na `false`, da popolnoma onemogočite to funkcijo, vključno z ukazom za posodobitev.
- `ReleaseNotes__UpdateHintEnabled`: Administratorjem prikaži majhno obvestilo (toast) v spodnjem desnem kotu, ko GitHub objavi novejšo stabilno različico od nameščene različice (true/false). Privzeto je `true`. Obvestilo je povezano z to izdajo in se v brskalniku zapre za vsako različico posebej. Osnutki (drafts) in predizdaje (prereleases) so prezrti. Zahteva `ReleaseNotes__AppVersion`; brez tega se noben ukaz ne prikaže.
- `ReleaseNotes__UpdateCheckIntervalHours`: Kako pogosto se osveži seznam izdaj na GitHubu, v urah. Privzeto je `6`. Krajši interval bo novo izdajo v dolgotrajno delujoči instanci prikazal hitreje, daljši interval pa zmanjša število pozivov GitHub API. Minimum je `1`.
- `ReleaseNotes__RequestTimeoutSeconds`: Čas izteka (timeout) za en poziv GitHub API, v sekundah. Privzeto je `10`. Ko čas poteče, zapis sprememb in ukaz za posodobitev ostaneta izklopljena za ta poskus namesto tega, da bi poziv pustili odprt; naslednji prevernik bo poskusil ponovno.

### 🔧 Nastavitve vzdrževanja baze podatkov {#database-maintenance-settings}
- `DatabaseMaintenance__Enabled`: Omogoči ali onemogoči samodejno dnevno vzdrževanje baze podatkov (true/false). Privzeto je `false`. Ko je omogočeno, bo sistem samodejno izvajal operacije VACUUM ANALYZE za optimizacijo zmogljivosti baze podatkov in preprečevanje zameglitve (bloat). Za več podrobnosti si oglejte [Database Maintenance Guide](DatabaseMaintenance.md).
- `DatabaseMaintenance__DailyExecutionTime`: Čas dne, ko se mora izvesti vzdrževanje baze podatkov, v 24-urnem formatu (HH:mm). Privzeto je `02:00`. Izberite čas med nizko aktivnostjo sistema.
- `DatabaseMaintenance__TimeoutMinutes`: Najvišji dovoljeni čas za operacije vzdrževanja v minutah. Privzeto je `30`. Za večje baze podatkov povečajte to vrednost.

### 🧬 Nastavitve deduplikacije prilog {#attachment-deduplication-settings}

Deduplikacija prilog shranjuje vsako edinstveno vsebino priloge le enkrat (s poimenovanjem po vsebini prek SHA-256) in je **ključna funkcija, ki je vedno vklopljena** – namerno ni stikala za vklop/izklop. Lahko prilagodite le spodnje parametre za obdelavo serij in načrtovanje. Za celovite podrobnosti si oglejte [Attachment Deduplication Guide](AttachmentDeduplication.md).

- `AttachmentDeduplication__BatchSize`: Število obstoječih prilog, ki se migrirajo v vsakem transakcijskem koraku med enkratno migracijo obstoječih podatkov v ozadju. Privzeto je `200`. Večje vrednosti omogočajo hitrejšo migracijo, vendar povečajo porabo pomnilnika/obremenitev baze podatkov na serijo.
- `AttachmentDeduplication__DelayBetweenBatchesMs`: Neobvezni premor (v milisekundah) med serijami migracije za omejitev obremenitve baze podatkov na preobremenjenih sistemih. Privzeto je `0` (brez premora).
- `AttachmentDeduplication__StartupDelaySeconds`: Zavoka (v sekundah) po zagonu aplikacije, preden se začne migracija v ozadju, da se omogoči zaključek migracije sheme. Privzeto je `20`.
- `AttachmentDeduplication__OrphanCleanupIntervalHours`: Interval (v urah) nenehnega čiščenja (garbage collection), ki odstranjuje vsebine prilog, ki jih nobena e-pošta več ne uporablja. Privzeto je `12`. To teče neodvisno od `DatabaseMaintenance__Enabled`.
- `AttachmentDeduplication__CommandTimeoutSeconds`: Časovni omejitev (timeout) ukazov baze podatkov (v sekundah) za operacije serij migracije (INSERT s hashovanjem SHA-256 in UPDATE). Privzeto je `300` (5 minut). To vrednost povečajte za zelo velike baze podatkov ali priloge, ali jo znižajte, če želite hitrejše zaznavanje napak. Če serija še vedno preseže časovni omejitev, storitev samodejno poskusi ponovno s polovico velikosti serije.

### 💾 Nastavitve shrambe za račune {#account-storage-settings}

Prikaz shrambe na račun prikazuje porabo shrambe baze podatkov (vsa polja e-pošte + priloge) za vsak račun v tabeli "Account Overview" v nadzornem panelu in v tabeli "Show All" v MailAccounts. Avtonomna storitvena služba v ozadju (`AccountStorageRefreshService`) izračuna vrednosti tako, da sešteje PostgreSQL `pg_column_size` po vrstici (pokriva vsa polja e-pošte brez branja vsebine e-pošte) in jih predrami v tabeli `AccountStorageCache`. Ta storitev deluje neodvisno od `DatabaseMaintenance__Enabled`.

- `AccountStorage__Enabled`: Omogoči ali onemogoči storitev osveževanja shrambe (true/false). Privzeto je `true`. Ko je omogočena, storitev ob zagonu opravi obnavo (backfill) preostalih računov, ki se lahko nadaljuje (varno pri okvarah prek `AccountStorageBackfillState`), nato pa izvaja dnevno popolno osveževanje. Ko je onemogočena, se vrednosti shrambe posodarijo le, ko so e-poštna sporočila sinhronizirana, uvožena ali izbrana, vendar se prikazane vrednosti lahko čezčas osvežijo.
- `AccountStorage__DailyExecutionTime`: Čas dneva (24-urnski format `HH:mm`) za dnevno popolno osveževanje vseh računov. Privzeto je `02:30`. Izberite čas med nizko aktivnostjo sistema.
- `AccountStorage__BackfillDelayMs`: Zamuditev (v milisekundah) med računi med začetno obnovo ob zagonu. Privzeto je `5000`. Nižje vrednosti pospešijo obnovo, vendar povečajo obremenitev baze podatkov; za zelo velike arhive povečajte to vrednost, da preprečite preobremenitev baze podatkov.
- `AccountStorage__RefreshBatchDelayMs`: Zamuditev (v milisekundah) med računi med dnevnim popolnim osveževanjem. Privzeto je `1000`. Nižje vrednosti pospešijo osveževanje, vendar povečajo obremenitev baze podatkov; za zelo velike arhive povečajte to vrednost.
- `AccountStorage__CommandTimeoutSeconds`: Čas izteka ukaza baze podatkov (v sekundah) za izračun shrambe na račun (`pg_column_size` nad vsemi vrsticami računa). Privzeto je `300` (5 minut). Izračun bere vsako vrstico e-pošte, vključno s TOAST podatki, kar lahko pri zelo velikih arhivah (več kot 250k e-poštnih sporočil) traja več kot minuto; prejšnja privzeta 30-sekundna vrednost Npgsql je povzročala tiho neuspešno osveževanje in povzročala, da je nadzorni panel prikazoval zastarele vrednosti. Če se izračun še vedno izteče pri vašem arhivu, povečajte to vrednost.

> 💡 **Opomba**: Vrednosti shrambe se osvežijo takoj po vsaki sinhronizaciji, uvozu ali izbrisu zaradi politike zadržanja e-pošte, zato so prikazane vrednosti aktualne tudi brez dnevnega osveževanja. Dnevno osveževanje je varnostna mreža, ki zajame izjemne primere (npr. neposredne spremembe v bazi podatkov).

### 📝 Nastavitve beleženja {#logging-settings}
- `Logging__LogLevel__Default`: Privzeto raven beleženja za aplikacijo. Razpoložljive ravni so: `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical`, `None`. Privzeto je `Information`.
- `Logging__LogLevel__Microsoft_AspNetCore`: Raven beleženja za sporočila okvira ASP.NET Core. Privzeto je `Warning`.
- `Logging__LogLevel__Microsoft_EntityFrameworkCore_Database_Command`: Raven beleženja za ukaz za bazo podatkov Entity Framework. Privzeto je `Warning`.

### 🛡️ Varnostne nastavitve {#security-settings}

- `AllowedHosts`: Seznam gostiteljev (host names), ločen s točki, ki jih lahko aplikacija posluža. To pomaga preprečiti napade na HTTP Host glave. Primer: `AllowedHosts=mailarchiver.example.com;www.mailarchiver.example.com`. **Pomembno**: V produkcijskih okoljih ne uporabljajte `*`, saj to onemogoči preverjanje glave hosta.

#### 🔐 Šifriranje poveriljenja pri shranjevanju (at rest) {#credential-encryption-at-rest}

Poverila e-poštnega računa (IMAP geslo, M365 client secret in MSA OAuth tokene) lahko zašifrirate v bazi podatkov. Ključ za šifriranje se shranjuje **zunaj** baze podatkov (poslovna spremenljiva / Docker secret), zato sama izvoz baze podatkov (database dump) ni dovolj za branje poveril.

- `Security__CredentialEncryptionKey`: Base64 kodiran 256-bitni (32 byte) ključ za šifriranje. Generirajte ga z:
  ```bash
  openssl rand -base64 32
  ```
  Vrednost nastavite kot poslovno spremenljivo (priporočeno: `Security__CredentialEncryptionKey` v vašem compose datoteki ali okolju kontejnerja). Aplikacija ne podpira Docker secret v slogu `_FILE` — če uporabljate Docker secret, ga kasirajte (mount) in vsebino naložite v poslovno spremenljivo v vašem entrypointu. Ključa nikoli ne objavite v `appsettings.json`. Ko je ključ konfiguriran, se poverila zašifrirajo ob zapisu, v ozadja proces pa enkrat zašifriruje obstoječa poverila v obliki čistega besedila.
- `Security__EncryptAccountCredentials`: Omogoči ali onemogoči šifriranje novih/posodobljenih vrednosti poveril (true/false). Privzeto je `true`. Ko ključ ni konfiguriran, se poverila shranijo kot čist tekst in se ob zagonu zabeleži opozorilo — obstoječe namestitve niso affected, dokler ni zagotovljen ključ.
- `Security__CredentialEncryptionBackfill`: Ali naj proces v ozadju ob zagonu zašifriral obstoječa poverila v obliki čistega besedila (true/false). Privzeto je `true`. Če ključ ni konfiguriran, se nič ne zgodi.
- `Security__CredentialEncryptionKeyPrevious`: Ob optionalni prejšnji ključ, uporabljen le za dešifriranje vrednosti, ki so bile zašifrirane s tem ključem (za rotacijo ključev). Nove vrednosti so vedno zašifrirane s `Security__CredentialEncryptionKey`.

  > ⚠️ **Rotacija ključev**: po rotaciji ohranite `Security__CredentialEncryptionKeyPrevious` konfiguriran **dokler vsako poverilo ni ponovno zapisano** (npr. z urejanjem računa ali samodejno osvežitvijo OAuth tokena) — obstoječe vrednosti, zašifrirane s starim ključem, *niso* samodejno ponovno zašifrirane z novim ključem. Ko odstranite prejšnji ključ, postane vsako poverilo, ki je še vedno zašifrirano s tem, nečitljivo in ga je treba ponovno vneseti. Dokler je konfiguriran, ga morate skrbeti tako skrbno kot trenutni ključ.

> ⚠️ **Ključ imejte varno**: Brez ključa zašifriranih poveril ni mogoče povrniti in jih je treba ponovno vnešati. Zagotovite varnostno kopijo ključa skupaj z (vendar ločeno od) vašimi varnostnimi kopijami baze podatkov.
>
> 💡 **Obstoječe namestitve**: Nadgradite varno — dokler ni nastavljen `Security__CredentialEncryptionKey`, se nič ne spremeni. Ključ nastavite, ko ste pripravljeni; obstoječa poverila v obliki čistega besedila ostanejo čitljiva in se bodo v ozadju zašifrirala.

### 🔐 OIDC Configuration {#oidc-configuration}

Za podrobna navodila za nastavitev avtentikacije OpenID Connect si oglejte [OIDC Implementation Guide](OIDC_Implementation.md).

#### Basic OIDC Settings {#basic-oidc-settings}
- `OAuth__Enabled`: Omogoči ali onemogoči OIDC avtentikacijo (true/false)
- `OAuth__Authority`: URL avtoritete OpenID Connect (npr. https://sts.windows.net/{TENANT-ID}/ za Azure AD)
- `OAuth__ClientId`: Client ID, ki ga je dodelil vaš ponudnik identitete
- `OAuth__ClientSecret`: Client secret, ki ga je dodelil vaš ponudnik identitete
- `OAuth__DisplayName`: Neprijetno ime, ki se prikazuje na gumbu za OIDC prijavo in strani za samodejni preusmeritev (npr. `PocketID SSO`). Če je izpuščeno, se uporabi splošni napis "Login with OAuth".
- `OAuth__ClientScopes__0`: Prvi scope, zahtevan od ponudnika identitete (openid)
- `OAuth__ClientScopes__1`: Drugi scope, zahtevan od ponudnika identitete (profile)
- `OAuth__ClientScopes__2`: Tretji scope, zahtevan od ponudnika identitete (email)
- `OAuth__ResponseMode`: Neprijeten način odziva (response mode) zazahtev za avtorizacijo (`query`, `fragment` ali `form_post`). Privzeto je `form_post`, privzeto nastavitev za ASP.NET Core. Nastavite na `query` za ponudnike, ki ne podpirajo `form_post`, kot je Synology SSO Server. Poglejte [Provider Compatibility](OIDC_Implementation.md#provider-compatibility).
- `OAuth__AutoApproveUsers`: Samodejno odobrite nove OIDC uporabnike brez potrebe po ročnem odobritvi administratorja (true/false). Privzeto je `false`.

#### User Provisioning Settings {#user-provisioning-settings}
- `OAuth__AutoApproveUsers`: Samodejno odobrite nove OIDC uporabnike brez potrebe po ročnem odobritvi administratorja (true/false). Privzeto je `false`. Ko je omogočeno, so uporabniki, ki se avtenticirajo prek ponudnika OIDC, takoj aktivirani in lahko dostopajo do aplikacije. Ko je onemogočeno (privzeto), so novi OIDC uporabniki ustvarjeni kot neaktivni in zahtevajo ročno aktivacijo s strani administratorja. Za podrobne informacije poglejte [Auto-Approve OIDC Users](OIDC_Implementation.md#auto-approve-oidc-users).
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

## 🔐 Konfiguracija Kestrel HTTPS (neobvezno) {#kestrel-https-configuration-optional}

Čeprav je namen aplikacije dostop preko obverse polnega posrednika (reverse proxy) s protokolom HTTPS, lahko nastavite tudi spletni strešnik Kestrel za uporabo SSL/TLS certifikatov. To zagotavlja kon centrifugalno šifriranje med obversnim posrednikom in posltranim kontejnerjem aplikacije.

### Koraki konfiguracije {#configuration-steps}

1. **Generirajte ali pridobite SSL certifikat** v PFX formatu (npr. `localhost.pfx`)

2. **Dodajte naslednje okoljske spremenljivke** v vaš `docker-compose.yml` za storitev `mailarchive-app`:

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

5. **Namestite datoteko certifikata** (npr. `localhost.pfx`) v direktorij `./certs` na vašem gostiteljskem sistemu.

### Razlagnja okoljskih spremenljivk {#environment-variable-explanations}

- `Kestrel__Endpoints__Http__Url`: URL končnega čepljivega HTTP endpointa (privzeto: http://0.0.0.0:5000)
- `Kestrel__Endpoints__Https__Url`: URL končnega čepljivega HTTPS endpointa (privzeto: https://0.0.0.0:5001)
- `Kestrel__Endpoints__Https__Certificate__Path`: Pot do datoteke PFX certifikata znotraj kontejnerja
- `Kestrel__Endpoints__Https__Certificate__Password`: Geslo za datoteko PFX certifikata

> 💡 **Opomba**: Ta konfiguracija je neobvezna. Če uporabljate obversni posrednik z HTTPS (priporočeno), lahko komunikacija med obversnim posrednikom in aplikacijo ostane na protokolu HTTP. Vendar pa za maksimalno varnost v občutljivih okoljih morda boste želeli omogočiti tudi HTTPS na Kestrel, da zašifrirate celotno pot komunikacije.

## 🔑 Upravljanje tajnosti za produkcijo {#secrets-management-for-production}

Neposredno vstavljanje občutljivih podatkov, kot so gesla za bazo podatkov, administratorjeva poobhodila in OAuth client secrets, v `docker-compose.yml` predstavlja varnostno tveganje, še posebej, ko je datoteka shranjena v sistemu za nadzor različic. Priporočan pristop je izpeljanje teh vrednosti v datoteko `.env`, ki jo Docker Compose samodejno naloži.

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

**Pomembno**: Docker Compose samodejno bere datoteko `.env` iz istega direktorija — datoteke ne morate navajati ročno. Vse spremenljivke, definirane v `.env`, so na voljo v `docker-compose.yml` prek sintakse `${VARIABLE_NAME}`.

### 🐳 Prilagojeni `docker-compose.yml` {#adapted-docker-composeyml}

`docker-compose.yml` iz korakov za namestitev je treba prilagoditi tako, da namesto trdno vstavljenih tajnosti uporabite vstavke:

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

### 📋 Predloga `.env.example` za administratorje {#envexample-template-for-administrators}

V svojem repozitoriju ustvarite datoteko `.env.example`, ki služi kot predloga za druge administratorje. Vsebuje vrednosti vstavkov in dokumentacijo, vendar **brez dejanskih tajnosti**:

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
- **Omejite dostop do datoteke `.env`** — Le uporabnik, ki izvaja Docker Compose, mora imeti dovoljenja za branje datoteke `.env`.

## 🔒 Varnostni opomini {#security-notes}

- Uporabite močna gesla in spremenite privzete podatke za prijavo. Gesla morajo biti dolga vsaj 12 znakov in vključevati mešanico velikih in malih črk, številk ter posebnih znakov. Izogibajte se uporabi pogostih besed ali podatkov, ki jih je lahko enostavno ugotoviti.
- Za produkcijo upoštevajte implementacijo HTTPS z obratnim posrednikom (reverse proxy).
- Priporočljive so redne varnostne kopije PostgreSQL baze podatkov. Za podrobne postopke varnostnega kopiranja in obnavljanja poglejte [Backup and Restore Guide](BackupRestore.md).
