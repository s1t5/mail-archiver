# 🛠️ Vodnik za nastavitev Mail Archiverja {#mail-archiver-setup-guide}

[← Nazaj na indeks dokumentacije](index.md)

## 📋 Pregled {#overview}

Ta vodnik nudi podrobna navodila za nastavitev aplikacije Mail Archiver z uporabo Docker Compose.

## 🛠️ Predpogoj {#prerequisites}

- [Docker](https://www.docker.com/products/docker-desktop)
- [Docker Compose](https://docs.docker.com/compose/install/)

## 🚀 Koraki za namestitev {#installation-steps}

1. Na sistem namestite predpogojeve.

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

3. Uredite konfiguracijo baze podatkov v `docker-compose.yml` in nastavite varno geslo v spremenljivki `POSTGRES_PASSWORD` ter v `ConnectionString`.

4. Če želite uporabljati avtentikacijo (kar močno priporočamo), določite `Authentication__Username` in `Authentication__Password`, ki se uporabljata za uporabnika administratorja.

5. Prilagodite spremenljivo okolja `TimeZone__DisplayTimeZoneId`, da ustreza vaši izbrani časovni coni (privzeto je "Etc/UCT"). Uporabite lahko katerikoli identifikator časovne cone IANA (npr. "Europe/Berlin", "Asia/Tokyo").

6. Po želji konfigurirajte spremenljive okolja `Logging__LogLevel` za nadzor podrobnosti dnevniških zapisov aplikacije. Za razpoložljive možnosti si oglejte spodnji razdelek Logging Settings.

7. Konfigurirajte obratni proxy po vaši izbiri z https in avtentikacijo za zagotovitev varnega dostopa do aplikacije. 

> ⚠️ **Pozor**: Sama aplikacija ne zagotavlja zaščitenega dostopa prek https! To mora biti nastavljeno prek obratnega proxyja!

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
   - Če želite, ustvarite druge uporabnike in jim dodelite račune.

## 📚 Pojasnila okoljskih spremenljivk {#environment-variable-explanations}

### 🗄️ Povezava z bazo podatkov {#database-connection}
- `ConnectionStrings__DefaultConnection`: Povestitveni niz za PostgreSQL bazo podatkov. Po potrebi spremenite vrednosti `Host`, `Database`, `Username` in `Password`.

### 🔐 Nastavitve avtentikacije {#authentication-settings}
- `Authentication__Username`: Uporabniško ime za administrativni račun.
- `Authentication__Password`: Geslo za administrativni račun.
- `Authentication__SessionTimeoutMinutes`: Čas izteka seance v minutah. To velja za netrajno piškot za prijavo; uporabniki, ki ob prijavi označijo **Remember Me**, prejmejo trajni piškot, ki velja 7 dni. Več na [User Management → Remember Me](UserManagement.md#staying-signed-in-the-remember-me-checkbox).
- `Authentication__CookieName`: Ime piškotka za avtentikacijo.
- `Authentication__CookieSameSite`: Konfigurira atribut SameSite za piškotke za avtentikacijo, seanco in zaščito pred CSRF. Veljavne vrednosti so:
  - `Strict` (privzeto): Maksimalna varnost. Piškotki se pošljejo le pri zahtevah istega mesta (same-site). To lahko povzroči težave pri navigaciji v aplikacijo iz zunanjih povezav (npr. klik na povezavo z druge spletne strani), saj obstoječa seanca ne bo prepoznana.
  - `Lax`: Priporočljivo pri uporabi obratnega proxyja (reverse proxy). Piškotki se pošljejo pri navigacijah na najvišji ravni (top-level) in zahtevah istega mesta, kar uporabnikom omogoča sledenje zunanjim povezavam do aplikacije, hkrati pa ohranja zaščito pred CSRF za POST zahteve.
  - `None`: Piškotki se pošljejo pri vseh zahtevah. Zahteva HTTPS in atribut `Secure`. Uporabite to le, če imate specifične zahteve glede medstranskega komuniciranja in razumete varnostne posledice.

### 🔌 Nastavitve REST API {#rest-api-settings}
Neobvezni REST API v načinu samo branje je **privzeto onemogočen**. Za celoten priročnik si oglejte [REST API guide](API.md).
- `Api__Enabled`: Glavno stikalo za REST API v načinu samo branje (privzeto `false`). Ko je `false`, vsi `/api/*` poti vrnejo `404`.
- `Api__AllowAttachmentDownloads`: Omogoči prenos bajt prilog prek API-ja (privzeto `true`). Ko je `false`, endpoint za priloge vrne `403`.
- `Api__AllowMessageDownloads`: Omogoči prenos celotnih sporočil prek API-ja, tako z obnovljenim `/eml` kot z izvirnim `/raw` (privzeto `true`). Ko je `false`, oba endpointa vrneta `403`. Celotno sporočilo vsebuje svoje priloge, zato morata biti **tako** to stikalo kot `Api__AllowAttachmentDownloads` nastavljena na `true`; izklop katerega koli od tega onemogoči oba endpointa.
- `Api__EnableSwaggerUi`: Razpoložljivost Swagger UI na `/apidocs` in OpenAPI dokumenta na `/apidocs/spec/v1.json` (privzeto `true`). Oba zahtevata prijavljeno v brskalniku uporabniško noto.
- `Api__DefaultPageSize`: Privzeta velikost strani za listne endpointe, če ni navedena (privzeto `20`).
- `Api__MaxPageSize`: Največja dovoljena velikost strani; večji zahtevki bodo omejeni (privzeto `100`).
- `Api__RateLimitPerMinute`: Proračun zahtevkov v fiksnem oknu na ključ API na minuto (privzeto `120`).

### 🤖 Nastavitve MCP strežnika {#mcp-server-settings}
Neobvezen MCP (Model Context Protocol) strežnik omogoča AI agentom isti dostop do pošte kot REST API prek Streamable HTTP prenosa. **Privzeto je onemogočen**. Vsa orodja so samo za branje, razen neobveznega orodja za zapis `create_draft`, ki je omejeno z `Mcp__AllowDraftCreation` in nikoli ne pošilja pošte. Za celoten priročnik si oglejte [MCP guide](MCP.md). MCP ponovno uporablja prav tiste API ključe kot REST API (`ma_...` bearer tokens) in isto omejevanje dostopa do računov na uporabniško raven.
- `Mcp__Enabled`: Glavno stikalo za MCP strežnik (privzeto `false`). Ko je `false`, končnica `/mcp` vrne `404`.
- `Mcp__AllowAttachmentDownloads`: Omogoči, da orodje `get_attachment` vrne bajte prilog (privzeto `true`). Ko je `false`, orodje vrne napako.
- `Mcp__DefaultPageSize`: Privzeta velikost strani, ki jo uporablja `search_emails`, ko klicatelj izpusti `pageSize` (privzeto `20`).
- `Mcp__MaxResults`: Zgornja meja velikosti strani za `search_emails`; večje vrednosti bodo omejene (privzeto `100`).
- `Mcp__MaxAttachmentBytes`: Maksimalna velikost priloge (v bajtih), ki jo bo orodje `get_attachment` vrnilo v obliki base64; večje priloge bodo zavrnjene (privzeto `10000000` ≈ 10 MB).
- `Mcp__AllowMessageDownloads`: Omogoči orodjem `get_email_eml` in `get_email_raw`, da vrneta celotna sporočila (privzeto `true`). Ko je `false`, orodja vrnejo napako. Celotno sporočilo vsebuje svoje priloge, zato morata biti **tako** to stikalo kot `Mcp__AllowAttachmentDownloads` nastavljena na `true`; izklop katerega koli od obeh onemogoči oba orodja.
- `Mcp__MaxMessageBytes`: Maksimalna velikost sporočila (v bajtih), ki jo bosta orodja `get_email_eml` in `get_email_raw` vrnila v obliki inline; večja sporočila bodo zavrnila (privzeto `10000000` ≈ 10 MB).
- `Mcp__AllowDraftCreation`: Glavno stikalo za orodje za zapis `create_draft` (privzeto `false`). Ko je `false`, orodje vrne napako. Predloge se shranijo v mapo drafts v živem poštnem predalu in nič ne bo nikoli poslano.
- `Mcp__MaxDraftBytes`: Zgornja meja telesa predloge, ki ga sprejme `create_draft` (privzeto `10000000` ≈ 10 MB); večja telesa bodo zavrnila.
- `Mcp__RateLimitPerMinute`: Proračun zahtev v fiksnem oknu na ključ API na minuto (privzeto `120`).

### 📨 MailSync Settings {#mailsync-settings}
- `MailSync__IntervalMinutes`: Interval v minutah med sinhronizacijo e-pošt. To je globalni privzeto nastavitve; vsak račun lahko posamezno prekrije na strani Create/Edit (pustite prazno, da uporabite to privzeto vrednost).
- `MailSync__FullSyncIntervalHours`: Neobvezna globalna privzeta vrednost za samodejne popolne ponovne sinhronizacije v urah. Če ni nastavljeno (privzeto), se ne izvaja nobena samodejna popolna sinhronizacija, razen če je na strani Create/Edit nastavljena vrednost `FullSyncIntervalHours` za posamezen račun. Vrednosti za posamezne račune prekrivajo to globalno privzeto vrednost.
- `MailSync__TimeoutMinutes`: Čas izteka (timeout) sinhronizacije za posamezen račun v minutah. Sinhronizacija, ki teče dlje, se ustavi pri naslednji meji sporočila, ohrani svoje kontrolne točke in nadaljuje pri naslednjem zagonu; naloga se prijavi kot `Timed Out` in `LastSync` se ne napreduje. Velja le za načrtovane sinhronizacije; sinhronizacija, začeta iz uporabniškega vmesnika (ročna sinhronizacija ali popolna ponovna sinhronizacija), teče brez časovnega izteka. `0` (privzeto) ali katera koli nepozitivna vrednost pomeni brez časovnega izteka. Pred nadgradnjo preglejte vrednost, če sinhronizirate velike poštne predale. Poglejte [Synchronization.md](Synchronization.md#-stopping-a-sync-early).
- `MailSync__ConnectionTimeoutSeconds`: Čas izteka povezave za IMAP povezave v sekundah.
- `MailSync__CommandTimeoutSeconds`: Čas izteka ukazov za IMAP ukaze v sekundah.
- `MailSync__AlwaysForceFullSync`: Ali naj vedno prisili v popolno sinhronizacijo (true/false).
- `MailSync__IgnoreSelfSignedCert`: Ali naj ignorira samodejno podpisana certifikata (true/false).
- `MailSync__MaxConcurrentSyncs`: Koliko sinhronizacij računov lahko teče hkrati. Privzeto `1` (sekvencialno, združljivo nazaj). Čeznamnik ponovno napolni mesta, ko ta postanejo prosti, namesto da bi čakal na celotno skupino, zato ena počasna poštna predala ne zavira več ostalih. Povečajte za hkrati sinhronizirati več računov — upoštevajte omejitve hitrosti ponudnika in lokalno porabo virov. Poglejte [Synchronization.md](Synchronization.md#-how-accounts-are-scheduled).
- `MailSync__InterAccountDelaySeconds`: Neobvezno zakasnilo zamikanje v sekundah, ki se uporabi ob koncu vsake naloge sinhronizacije računa. Privzeto `0` (brez zakasnitve). Uporabno za izogibanje kratkim udarcem ob zagonu, ko je `MaxConcurrentSyncs > 1`.
- `MailSync__MaxIssuesPerKind`: Koliko težav vsake vrste naloga sinhronizacije zapomni za stran računa. Neuspešni mapi, manjkajoče mapi in neuspešna sporočila so razporejeni posebej, zato množica ene vrste ne more izpodvrgniti drugih iz pregleda; vse, kar presega proračun, se šteje namesto tega, da bi se shranilo. Privzeto `20`. `0` izključi podrobnosti in pusti le številke. Poglejte [Synchronization.md](Synchronization.md#-observing-the-sync).
- `MailSync__GlobalExcludedFolders__<n>`: Mapi, izključene iz sinhronizacije za **vsak** račun, poleg seznama izključenih map vsakega posameznega računa. Privzeto prazno, zato obstoječe nastavitve niso ovirane. Oba seznama sta **dodajatelna** — mapa se preskoči, če ustreza kateremu koli od njima — in oba uporabljata iste pravila ujemanja: natančno ujemanje celotne poti, natančno ujemanje imena mape, ujemanje z nastavkom poti (tako `Drafts` ustreza tudi `INBOX/Drafts` in `INBOX.Drafts`) in vse pod mapo, ki jo vnos navede, ko je `MailSync__ExcludeSubfolders` vklopljen. Ujemanje je neobčutno na velike in male črke. Uporabno pri uvozu številnih poštnih predalov z istega strežnika, kjer bi bila alternativa vzdrževanje identičnega seznama izključitev na vsakem računu. Privzeto nobena mapa ni izključena; to, katera imena je smiselno navesti, je odvisno od strežnika in njegovega jezika. Primer za drevo poštnega predala, ki vsebuje tudi mape za koledar in kontakte:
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
- `MailSync__ExcludeSubfolders`: Ali vnos za izključitev pokriva tudi mape pod tisto, ki jo navaja. Velja tako za seznam za posamezne račune kot za tistega po celotni namestitvi, in za oba ponudnika. Privzeto `false`, kar ustreza vedenju, preden je bila ta možnost na voljo: vnos `Deleted Items` ustreza samo tej mapi, drevo pa se ohrani zunaj arhive tako, da navedete njegovo korenino in vsako mapo pod njo. Nastavite na `true`, da bo vnos zajel tudi drevo pod njim — vnos `Deleted Items` nato tudi ohrani `Deleted Items/2024` in preostanek te veje zunaj arhive. Pravilo se usmerja na ločevalec poti, zato zajema celotne mape in nikoli dela imena: `Archive` pokrije `Archive` in `Archive/Team`, in pusti pošto z imenom `Team Archive Review` brez sprememb. Tudi `.` šteje kot ločevalec, na enak način, kot ga ravna pravilo nastavka poti.

### 📧 Nastavitve shrevovanja originalnih sporočil {#original-message-storage-settings}

Privzeto arhiv shranjuje le razdeljene dele e-pošte, zato je izvozen `.eml`
rekonstrukcija: kodiranja prenosa, MIME meje in prepogib zagotlove se razlikujejo od
prejetega sporočila, DKIM podpisi pa niso več preverljivi. S `RawMessages:Enabled` se shrani tudi
celotno originalno sporočilo.

| Parameter | Default | Namen |
|-----------|---------|---------|
| `RawMessages__Enabled` | `false` | Shranjaj original vsakega novega arhiviranega e-poštnega sporočila. |
| `RawMessages__Storage` | `postgres` | Kje se nahajajo bajti: `postgres` ali `filesystem`. |
| `RawMessages__MaxMessageSizeMb` | `50` | Večja sporočila se arhivirajo brez njihovega originala. `0` = brez omejitve. |
| `RawMessages__IncludeGraph` | `true` | Prav tako shranjuj originale za Microsoft 365 (Graph) račune. |
| `RawMessages__FileSystem__BasePath` | `RawMessages` | Naddirektorij za datoteke sporočil. Nmorati kazati na montiran volumen v Docker. |
| `RawMessages__FileSystem__ShardDepth` | `2` | Stopnje naddirektorijev, na katere je razdeljeno id sporočila. |
| `RawMessages__FileSystem__VerifyChecksumOnRead` | `true` | Preveri SHA-256 ob vsakem prenosu. |
| `RawMessages__FileSystem__OrphanCleanupEnabled` `true` | Odstrani datoteke sporočil, na katere se nobena e-pošta ne nanaša. |
| `RawMessages__FileSystem__OrphanCleanupIntervalHours` | `24` | Kako pogosto se izvaja čiščenje. |
| `RawMessages__FileSystem__OrphanCleanupGraceHours` | `24` | Datoteke, mlajše od tega, se nikoli ne odstranijo. |
| `RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds` | `300` | Zamika pred prvim čiščenjem po zagonu, da se uvoz, ki še vedno piše, ne zbere. |
| `RawMessages__IntegrityCheck__Enabled` | `false` | Izvedi načrtovano preverjanje integritete nad vsakim shranjenim originalom. |
| `RawMessages__IntegrityCheck__IntervalHours` | `168` | Kako pogosto se izvaja celoten prehod. |
| `RawMessages__IntegrityCheck__BatchSize` | `200` | Sporočila preverjena po paketu; kontrolna točka napreduje po paketu. |
| `RawMessages__IntegrityCheck__StartupDelaySeconds` | `300` | Zamika pred prvim prehodom po zagonu. |

S `RawMessages__IntegrityCheck__Enabled` pozadinski prehod izračuna hash vsakega shranjenega originala
in ga primerja s sumo, zabeleženo ob času arhiviranja, na obeh skladiščih.
Prehod je deljen na pakete in varen pri ponovnem zagonu: kazalce in številniki
so v enem vrstičnem zapisu stanja, zato ponovni zagon nadaljuje tam, kjer se je
prejšnji zagon ustavil, in zaključen prehod začne znova po `IntervalHours`. Neskladja, manjkajoče
datoteke in originali, ki jih ni mogoče prebrati ali dekompresirati, so zabeleženi
kot napake z id sporočila. Neuspešen prehod se ponovi pet minut pozneje od njegove
kontrolne točke.

!!! warning "Površina datoteka potrebuje montiran volumen"
    S `RawMessages__Storage=filesystem` datoteke sporočil shranjujemo zunaj baze podatkov.
    Brez vezanega montiranja (bind mount) se nahajajo v zapisljivem sloju kontejnerja
    in se ob naslednjem ponovnem ustvarjanju kontejnerja izgubijo, medtem ko zapisi v
    bazi podatkov preživijo. Naddirektorij varno kopirajte skupaj s kopijo baze podatkov.

Za celovit opis glejte **[Original Message Storage](RawMessages.md)**: kje se poslužba
original, skladišča, kako premakniti obstojača sporočila med njima s `--migrate-raw-storage` in kaj
varno kopirati.

### 📈 Nastavitve spremljanja {#monitoring-settings}

| Parameter | Default | Namen |
|-----------|---------|---------|
| `Health__SyncStaleMinutes` | `0` | Omogočeni računi, starejši od tega, povzročijo poročilo `/api/v1/health` `Degraded`. `0` onemogoči preverjanje. |
| `Metrics__Enabled` | `false` | Omogoči končnico (endpoint) za Prometheus metrike in njen zatečaj za osveževanje. |
| `Metrics__RefreshMinutes` | `5` | Kako pogosto se znova zgradi posnetek (snapshot) metrik. V vrednosti pod 1 se dvigne na 1. |

Končnice za zdravje in metrike zahtevajo API ključ administratorja in `Api__Enabled=true`.
Preverjanje življenja (liveness check) samega kontejnerja je brez avtentikacije in ne zahteva konfiguracije. Za končnice, imena metrik, konfiguracijo Prometheus in Docker health check poglejte **[Health and Metrics](Monitoring.md)**.

### 📤 Nastavitve BatchRestore {#batchrestore-settings}
- `BatchRestore__AsyncThreshold`: Število e-poštnih sporočil, ki sproži asinkrono obdelavo.
- `BatchRestore__MaxSyncEmails`: Največje število e-poštnih sporočil za sinhrono obdelavo.
- `BatchRestore__MaxAsyncEmails`: Največje število e-poštnih sporočil za asinkrono obdelavo.
- `BatchRestore__SessionTimeoutMinutes`: Čas izteka seje za batch restore v minutah.
- `BatchRestore__DefaultBatchSize`: Privzeta velikost paketa (batch size) za operacije z e-pošto.

### 🏢 Nastavitve upravljanja s tenantom {#tenant-management-settings}
- `TenantManagement__MaxSelectedMailboxes`: Najvišji število poštovnih predalov, ki jih je mogoče dodati v eni operaciji upravljanja s tenantom. Privzeto je `1000`. To vrednost povečajte za zelo velike tenantov ali jo znižajte, da preprečite nenamerne masovne uvoze. Če je omejitev presežena, operacija zavrže z napako pri preverjanju in računi niso ustvarjeni. Za podrobnosti po gledujte [M365 Tenant Import Guide](M365TenantImport.md).

### 🐄 Nastavitve Mailcow {#mailcow-settings}
- `Mailcow__MaxSelectedMailboxes`: Najvišja številka poštovnih predalov, ki jih je mogoče pripraviti v enem samem postopku aktivacije Mailcow. Privzeto je `1000`. Zmanjšajte to vrednost, da preprečite nenamerno masovno pripravljanje, ali jo povečajte za velike primere. Če je omejitev presežena, se računi ne ustvarijo. Za podrobnosti poglejte [Mailcow Instances](Mailcow.md).
- Integracija Mailcow dodatno zahteva `Security__CredentialEncryptionKey` (poglejte [Security Settings](#-security-settings)). Povezovanje primera in aktivacija poštovnih predalov sta zavrnjena, dokler je šifriranje poveril onemogočeno, zato API key in ustvarjena gesla aplikacij ne moreta biti nikoli shranjena kot navadni besedilo.
- Za odhodni dostop je potreben dostop do Mailcow HTTPS API in do IMAP gostitelja prek TLS (običajno port `993`).

### 📦 Nastavitve BatchOperation {#batchoperation-settings}
- `BatchOperation__BatchSize`: Velikost paketa (batch size) za e-poštne operacije.
- `BatchOperation__PauseBetweenEmailsMs`: Premor med posameznimi e-poštnimi sporočili v毫秒 (milisekundah).
- `BatchOperation__PauseBetweenBatchesMs`: Premor med paketi (batches) v毫秒 (milisekundah).

### 📤 Nastavitve za prenašanje (Offload) {#offload-settings}
Nastavitve za [date-windowed offload](Offload.md). Vse privzete vrednosti ponovijo vedenje, ki ga je aplikacija imela, preden je ta funkcija obstajala, zato namestitev, ki ne konfigurira tega dela, ni vplivana.
- `Offload__MaxConcurrentJobs`: Koliko opravljenih dejavnosti za obnavo (restore) ali prenašanje (offload) lahko teče hkrati. Privzeto je `1`, kar ohranja strogo zaporedno obdelavo, ki jo je vrstica opravil vedno uporabljala. Največ ena opravljeno na ciljno poštovno predal (mailbox) teče ne glede na to vrednost.
- `Offload__PrefetchMaxMessages`: Zgornja meja za to, koliko sporočil je indeksiranih iz cilšnega poštovnega predala za zaznavanje podvojenih. Privzeto je `500000`. Nad to se preverjanje zoži na eno mapo in zabeleži, da se je obseg zmanjšal.
- `Offload__ExcludedSourceFolders__0`, `__1`, ...: Mapove izvora, ki se nikoli ne prenašajo, ujemajo se pred preimenovanjem in pokrivanjem podmap. Privzeto so prazne.
- `Offload__FolderRenameMap__<SourceFolder>`: Prepiše vodeče segmente poti mape izvora, na primer `Offload__FolderRenameMap__Sent Items=Sent`. Privzeto je prazno.
- `Offload__MarkAsSeen`: Ali je dodana pošta označena kot prebrana. Privzeto je `true`, kar ustreza obstoječemu vedenju ob obnovi (restore).

Obstoječe nastavitve map so namensko poslane prazne: prepisovanje ali odstranjevanje map brez odpiranja bi presenetilo vsakogar, ki že uporablja pot za obnovo (restore). Zato teči brez konfiguracije ne migrirja ničesar, vključno s spam folderji, in ustvari drugo množico posebnih map poleg tistih v cilju.

### 📊 Nastavitve sledenja pasjevni širini {#bandwidth-tracking-settings}
- `BandwidthTracking__Enabled`: Omogoči ali onemogoči sledenje pasje širini za obravnavo omejitev hitrosti IMAP (true/false). Privzeto je `false`. Ko je omogočeno, sistem sledi uporabi pasje širine na račun in lahko ustavi sinhronizacijo, ko so dosežene omejitve ponudnika. Za podrobne informacije poglejte [Obravnavanje omejitev hitrosti](RateLimitHandling.md).
- `BandwidthTracking__DailyLimitMb`: Dnevna omejitev prenosov v megabajtih na račun. Privzeto je `25000` (25 GB). Za ponudnike z omejitvami pasje širine nastavite to vrednost tako, da ustreza njihovi omejitvi hitrosti (npr. `2500` za ponudnike z dnevno omejitvijo okoli ~2500 MB). Sistem bo ustavil sinhronizacijo, ko bo dosežena ta omejitev.
- `BandwidthTracking__WarningThresholdPercent`: Kolicina odstotkov dnevne omejitve, pri kateri se zabeležejo opozorilna sporočila. Privzeto je `80`. Ko uporaba pasje širine doseže ta odstotek, se zabeležejo opozorila, da se lahko spretejšča omejitev.
- `BandwidthTracking__PauseHoursOnLimit`: Število ur za premakanje sinhronizacije, ko je dosežena dnevna omejitev. Privzeto je `24`. Po tem obdobju se zastavica za omejitev samodejno izbriše in sinhronizacija se nadaljuje.
- `BandwidthTracking__TrackUploadBytes`: Ali tudi slediti pasji širini nalaganja (true/false). Privzeto je `false`. Večina IMAP ponudnikov omejuje le prenose, zato to običajno ni potrebno.

### 🎯 Nastavitve izbire {#selection-settings}
- `Selection__MaxSelectableEmails`: Najvišja število e-poštnih sporočil, ki jih je mogoče izbrati hkrati.

### 👁️ Nastavitve ogleda (Zasebnost in prikaz) {#view-settings-privacy-display}
- `View__DefaultToPlainText`: Nadzoruje privzeto vrsto pogleda e-pošte za zasebnost in preprečevanje sledenja (true/false). Privzeto je `false`.
  - Ko je nastavljeno na `true`: E-pošta se privzeto odpre v besedilnem načinu (plain-text), kar preprečuje samodejno nalaganje sledilnih pikselov, zunanjih slik in spletnih žarometov (web beacons). To priporočamo uporabnikom, ki skrbi za sledenje e-pošte in zasebnost.
  - Ko je nastavljeno na `false`: E-pošta se privzeto odpre v HTML načinu, s čimer se prikaže oblikovana e-pošta z slikami in slogovanjem.
  - Uporabniki lahko med HTML in besedilnim prikazom preklapljajo z gumbom na strani s podrobnostmi e-pošte (vidno le, ko sta na voljo oba formata).
  - Povezava "Full View" upošteva trenutno izbran način pogleda.

- `View__BlockExternalResources`: Blokira zunanje vire (oddaljene slike, zunajski CSS, zunanje skripte, spletne police itd.) v HTML prikazih e-pošte, da prepreči sledenje in izboljša zasebnost (true/false). Privzeto je `false`.
  - Ko je nastavljeno na `true`: Zunanji viri so pri prikazovanju HTML e-pošte filtrirani. Prikaže se le vsebina v liniji (inline) in data URIs (vključno z vlinijskimi prilogami prek `cid:` referenc).
  - Ko je nastavljeno na `false`: HTML e-pošta se prikaže z vsemi svojimi prvotnimi zunanjimi viri.
  - **Pomembno**: Ta nastavitev vpliva le na **prikaz** e-pošte. Arhivirana e-pošta je v bazi podatkov shranjena popolnoma nepremenjena, z vsem prvotnim vsebino.
  - Blokirani viri vključujejo:
    - Oddaljene slike (sledilni pikseli, zunanje slike, ki so shranjene na strežnikih)
    - Zunanje CSS slogovnike
    - Zunanje police prek @font-face
    - Zunajske CSS uvoze prek @import
    - Zunanje slike ozadja
  - dovoljeni viri:
    - Vlinijske slike, vključene kot data: URIs
    - Vlinijske priloge, navedene prek cid: URIs
    - Vlinijski CSS slogi in slogovni oznake (style tags)
  - Ta nastavitev deluje neodvisno od `DefaultToPlainText` in zagotavlja dodatno plast zaščite zasebnosti pri ogledu HTML e-pošte.

### 📊 Nastavitve nadzorne plošče {#dashboard-settings}
- `Dashboard__ShowDirectionSplits`: Ali kartice številnic prikazujejo svoje dele za prejemano in pošiljanje e-pošte, kartica računa pa število različnih domen. Privzeto je `true`. Če nastavite na `false`, se te številke ne izračunajo, temveč so namesto izračunavanja le skrite: številniki prikazujejo navadno število, število prilog pa ne izvaja povezovanja z e-pošto, na katero je navezano, kar je edino poizvedbo, ki jo ti deli dodajo.
- `Dashboard__SelectablePeriods`: Ali grafi na nadzorni plošči ponujajo ločljivost, obdobje in puščice za njihovo premikanje. Privzeto je `true`. Če nastavite na `false`, grafi prikazujejo zadnjih dvanajst mesecev po mesecih in pošiljatelje celotnega arhivov; končnica grafa odgovarja, kot da ne bi obstajala, najstarejši datum pošiljanja pa ni iskan.
- `Dashboard__CacheSeconds`: Kako dolgo so izračunana statistična podatki nadzorne plošče (skupni zneski s pripadajočimi deli za prejemano in pošiljanje, številke na račun, serije grafov, najpogostejši pošiljatelji, nedavni e-poštni sporočili, velikost baze podatkov) shranjeni v strežniškem predpomnilniku v pomembni pomnilnik (in-memory cache). Privzeto je `60` sekund. Nastavite na `0`, da onemogočite predpomniljenje in vedno ponovno izračunate statistiko. Vsaka izbira ločljivosti in obdobja grafa je predpomniljena posebej, zato nadzorna plošča, ki se preključa med izbira, shrani en zapis za vsako izbiro. Višje vrednosti zmanjšajo obremenitev baze podatkov v velikih okoljih na račun zastarelih številk. Pripadki statusa sinhronizacije, vrednosti shrambe in seznam nedavnih e-poštnih sporočil se vedno pridobivajo v živo in niso vplivni na ta predpomnilnik.
- `Dashboard__RefreshIntervalMinutes`: Kako pogosto storitev v ozadju `DashboardStatsRefreshService` ponovno izračuna zahtevne agregacije nadzorne plošče (skupna števila s pripadajočimi deli za prejemano in pošiljanje, številke na račun, število domen računov, privzeto serijo grafov z najpogostejšimi pošiljatelji, velikost baze podatkov) v tabelo baze podatkov `DashboardStatsCache`. Pri namestitvah z več milijoni sporočil nadzorna plošča bere te pripravljene vrednosti namesto agregiranja celotnega arhivov v poti zahteve, kar skrajša prvo nalaganje iz približno 10 sekund na milisekunde. Končnica grafa odgovarja na privzeto izbiro (meseci v obdobju enega leta, prejemani pošiljatelji, trenutno obdobje) iz istega vrstice, zato se ob vrnitvi prikazujejo številke ob prvem çizlenju; vse druge izbire se izračunajo ob zahtevi in se shranijo v zgornjem predpomnilniku v pomembni pomnilnik. Privzeto je `15` minut. Nastavite na `0`, da onemogočite osveževanje v ozadju; nadzorna plošča nato ponovno izračuna statistiko v živo (ob še vedno veljavnem predpomnilniku v pomembni pomnilnik, kot je navedeno zgoraj). Prikazane vrednosti so lahko za največ konfiguiran interval zaostale za dejansko stanje arhivov. Vrstica, izračunana z drugimi vrednostmi `ShowDirectionSplits` ali `SelectablePeriods` kot so trenutne, se ne uporabi; nadzorna plošča izračunava v živo do naslednjega osveževanja.

### 🔄 Nastavitve opravil {#jobs-settings}
- `Jobs__RefreshSeconds`: Kako pogosto se stran s podложnimi opravili samodejno osveži, ko je z njo odprta zavihka v brskalniku. Privzeto je `30` sekund. Nastavite na `0`, da izklopite samodejno osveževanje in osvežujete ročno. Vsako osveževanje ponovno zgradi stran iz vseh osmih virov opravil, zato pri namestitvah z veliko računov daljši interval zmanjšuje obremenitev, kar se мноžit s številom odprtih zavihkov na strani.

### 🗃️ Nastavitve Npgsql {#npgsql-settings}
- `Npgsql__CommandTimeout`: Čas izteka za ukaze baze podatkov v sekundah.

### 📥 Nastavitve nalaganja {#upload-settings}
- `Upload__MaxFileSizeGB`: Maksimalna velikost datoteke za nalaganje v GB.
- `Upload__KeepAliveTimeoutHours`: Čas izteka (keep alive timeout) za nalaganje v urah.
- `Upload__RequestHeadersTimeoutHours`: Čas izteka za zagotavitelje zahtevka (request headers) v urah.

### 📂 Nastavitve lokalnega uvoza {#local-import-settings}
- `LocalImport__AllowedPaths__0`, `LocalImport__AllowedPaths__1` itd.: Seznam dovoljenih lokalnih direktorij, iz katerih lahko ukazom za uvoz prek CLI (`--import-mbox`, `--import-eml`) dovolite branje datotek. Vsak vnos je pot znotraj posode. Datoteke za uvoz morate z uporabo Docker volumes priviti v eno od teh direktorij. Z умолчанию: `/data/import` (samodejno nastavljeno na `/app/uploads` kot nadomestno).
  - Pri uporabi `docker exec` za zagon ukaza za uvoz mora biti datoteka, navedena prek `--file`, v eni od teh dovoljenih poti.
  - Ta varnostni ukrep preprečuje nedovoljen dostop do naključnih datotečnih sistemov prek CLI ukazov.
  - Za različne vire uvoza je mogoče konfigurirati več poti.
  - Za podrobna navodila o uporabi poglejte [CLI commands](CLI.md).

### 📬 Nastavitve SMTP uvote (SMTP Ingest Settings) {#smtp-ingest-settings}
Izbirni SMTP poslušalec sprejema pošto, ki jo pošlje MTA višje ravni, in jo arhivira v preslikana računa. Privzeto je onemogočen in nikoli ne pošilja pošte. Za pravila preslikovanja, postopek zapisovanja (journaling) v Mailcow in TLS poglejte [vodnik za SMTP uvote](SmtpIngest.md).
- `SmtpIngest__Enabled`: Vklopi poslušalec (privzeto `false`).
- `SmtpIngest__Endpoints__0__Address`, `SmtpIngest__Endpoints__0__Port`, itd.: Poslušalni vtiki (sockets). Blok ponovite za več kot eno končnico. Privzema naslov `127.0.0.1`, privzeta vrata `2525`.
- `SmtpIngest__Endpoints__0__ImplicitTls`: `true` pričakuje TLS že od prvega bajta (SMTPS); `false` s certifikatom ponuja STARTTLS (privzeto `false`).
- `SmtpIngest__Endpoints__0__CertificatePath`, `SmtpIngest__Endpoints__0__CertificatePassword`: Certifikat PFX/PKCS#12 in njegova geslo. Brez certifikata je promet na vratu v obliki plain text.
- `SmtpIngest__MaxMessageSizeMb`: Največja sprejeta sporočila v MB (privzeto `100`).
- `SmtpIngest__DefaultFolder`: Ime mapi, shranjene na arhiviranem e-poštnem sporočilu (privzeto `INBOX`).
- `SmtpIngest__AcceptUnknownRecipients`: `true` sprejme nepreslikanega prejemnika in po pošiljanju DATA zavrne sporočilo z odzivom `250`; `false` ga zavrne pri RCPT z odzivom `550` (privzeto `true`).
- `SmtpIngest__RequireAuthentication`, `SmtpIngest__Username`, `SmtpIngest__Password`: Zahtevajo AUTH z eno konfigurirano identičnostjo (privzeto `false`). Vsaka končnica potrebuje certifikat (`CertificatePath`): `AUTH` se ponuja samo prek TLS, brez certifikata pa je vsako sporočilo zavrnjeno z odzivom `530`. Poglejte [Avtentacija zahteva TLS](SmtpIngest.md#authentication-needs-tls).
- `SmtpIngest__DeliveryLogRetentionDays`: Starost v dneh, po kateri se vrstice v dnevniku dostave odstranijo zaradi vzdrževanja baze podatkov (privzeto `30`, `0` jih ohranja).

### 📄 Nastavitve uvoza CSV datotek {#csv-import-settings}
- `CsvImport__MaxRows`: Najvišja številka vrstev CSV (poštovnih predalov), obdelanih pri enem masovnem uvozu. Privzeto je `5000`. Za velike namene povečajte to vrednost; znižajte jo, da omejite vpliv enega izvoza na obremenitev baze podatkov.
- `CsvImport__MaxFileSizeBytes`: Najvišja dovoljena velikost (v bajtih) naložene CSV datoteke. Privzeto je `10000000` (10 MB). Po potrebi prilagodite to vrednost svojim omejitvam nalaganja.
- Za podrobna navodila o uporabi masovnega uvoza IMAP računov prek CSV datotek poglejte [Account Import Guide](Account-Import.md).

### 📤 Nastavitve izvoza revizije {#audit-export-settings}
Nastavitve za stran za izvoz revizijskih podatkov (samo za administratorje, dostopno s strani Logs). Izvoz ustvari ZIP paket s tabelnimi masovnimi podatki (INDEX.XML + CSV tabele + DTD) iz obstoječega arhiv kind za zunanje revizijske orodje. Za podrobnosti o uporabi si oglejte [Audit Data Export Guide](AuditExport.md).
- `AuditExport__DataSupplierName`: Privzena vrednost za polje obrazca "Data supplier name", ki identificira vašo organizacijo v izvoženem indeksnem 파일u. Privzeto: prazno.
- `AuditExport__DataSupplierLocation`: Privzena vrednost za polje obrazca "Data supplier location" (npr. sedež podjetja). Privzeto: prazno.
- `AuditExport__Comment`: Privzena vrednost za polje obrazca "Comment", ki je vključeno kot prost tekst v izvoženem indeksnem datoteki. Privzeto: prazno.
- `AuditExport__OutputDirectory`: Direktorij, kjer so shranjene ustvarjene ZIP datoteke. Relativne poti se razrešujejo glede na korenino vsebine aplikacije. Privzeto: `exports/audit`.
- `AuditExport__RetentionDays`: Število dni, po katerih dnevno čiščenje izbriše dokončane datoteke izvoza. Privzeto: `30`.
- `AuditExport__MaxRangeYears`: Največji dovoljeni razpon med začetnim in končnim datumom obdobja izvoza. Privzeto: `10`.
- Polja obrazca so predpolnjena s temi privzetimi vrednostmi, vendar jih je mogoče urediti za vsak izvoz posebej.
- Vsak izvoz v dostopni dnevnik zapiše vnos o začetku in vnos o rezultatu (tip "Audit Data Export"), tako da je zgodovina varna pred spremembami brez kakršnih koli sprememb sheme DB.

### 🔒 Nastavitve politike brisanja {#deletion-policy-settings}
- `DeletionPolicy__DeletionAllowed`: Nadzoruje, ali je dovoljeno ročno brisanje arhiviranih e-poštnih sporočil (true/false). Privzeto je `true`. Ko je nastavljeno na `false`:
  - Vsa arhivirana e-poštna sporočila so zaklenjena (`IsLocked = true`) ob zagonu prek sprožilca skladnosti v bazi podatkov, kar preprečča kakršna koli spremembo ali brisanje na ravni baze podatkov.
  - Ročno brisanje (posamezno in množinsko) je blokirano na ravni aplikacije z besedilom o napaki.
  - Privzete vrednosti v stolpcih so prilagojene tako, da so tudi novovhodno uvožena e-poštna sporočila zaklenjena.
  - Trenutno stanje politike se ob vsakem zagonu zabeleži v tabelo AccessLogs (vidno na strani Logs kot vlaki "Deletion Policy") za potrebe revizije.
- `DeletionPolicy__MaxBulkDeleteEmails`: Zgornja meja za množinsko brisanje na podlagi enega filtra (*Delete all matches*). Privzeto je `100000`. Filter, ki ustreza več e-poštnim sporočilom, bo zavrnjeno z sporočilom, ki zahteva zoбjenje filtra; naloga nikoli ne obravnava prekraćevanja v tihih procesih. E-poštna sporočila, zaklenjena zaradi politike zadrževanja, so preskočena in poročena v statusu naloge, ne odblokirana. Naloga ob zagonu ponovno preveri to omejitev in `DeletionPolicy__DeletionAllowed`, zato se naloga, pozametnina v vrstici pred spremembo politike, ustavi namesto da bi se izvedla s starimi nastavitvami.
- `DeletionPolicy__RequireReason`: Ko je `true`, vsako ročno brisanje e-poštnega sporočila (posamezno brisanje, izbriši izbrano, izbriši vse ustrezne) zahteva neprazen razlog, dolg največ 500 znakov. Obdelan razlog je shranjen v vnosu dostopniga dne samega brisanja (`AccessLogs.DeletionReason`), prikazan na strani Logs in vrne ga admin REST API. Privzeto je `false`, kar ohranja obstoječ način brisanja nespremenjen.
- **Zaščita pred spremembami (Immutability protection):** Ko je `IsLocked = true`, sprožilec skladnosti baze podatkov (`prevent_locked_email_changes`) blokira KAKŠNOKAKŠNO spremembo vrstice e-poštnega sporočila — vsi stolpci so zaščiteni, ne le določena seznam polj. Edini iz exceptions so stolpci `IsLocked` (da ostane mogoče odblokavanje za brisanje zaradi zadrževanja in uporabo politike ob zagonu) in `FolderName` (da lahko IMAP sinhronizacija posodobi mapo, ko je e-poštno sporočilo premeščeno na strani strede). Zaščita je neodvisna od stolpcev (primerjava na podlagi JSONB) in samodejno pokriva prihodnje dodajanja v shemo.

### 🕐 Nastavitve časovnega pasu {#timezone-settings}
- `TimeZone__DisplayTimeZoneId`: Časovni pas, ki se uporablja za prikazovano časovne žigov e-pošte v uporabniškem vmesniku. Uporablja identifikatorje časovnih pasov IANA (npr. "Europe/Berlin", "Asia/Tokyo"). Privzeto je "Etc/UCT" zaradi združljivosti s starejšimi različicami. Ob uvozu e-pošte bodo časovni žigi pretvoreni v ta časovni pas za namene prikaza.

### 🎉 ReleaseNotes Settings (Version Update Splash Screen) {#releasenotes-settings-version-update-splash-screen}
- `ReleaseNotes__AppVersion`: String verzije, ki ga prijavlja ta instanca. Primerjava poteka s GitHub release oznakami in določa, ali obstaja novejša različica. Če je prazno, se changelog vrne na verzijo kompajlirane assemblies in ukaz za posodobitev ostane izklopljen.
- `ReleaseNotes__Enabled`: Omogoči ali onemogoči pojavno okno za posodobitev verzije (true/false). Z умолчанию je `true`. Ko je funkcija omogočena, bodo administratorji po posodobitvi aplikacije videli enkratni modalni okno s spremembami, ki prikazuje zapiski o izdaji, pridobljene iz GitHub Releases za trenutno različico. Vsak administrator lahko modalno okno zapre in ponovno se bo pojavilo le pri novi različici. Nastavite na `false`, da popolnoma onemogočite to funkcijo, vključno z ukazom za posodobitev.
- `ReleaseNotes__UpdateHintEnabled`: Administratorjem prikaži majhno obvestilo (toast) v spodnjem desnem kotu, ko GitHub objavi novejšo stabilno različico od nameščene različice (true/false). Z умолчанию je `true`. Obvestilo je povezano z to različico in se v brskalniku zapre za vsako različico posebej. Osnutki (drafts) in predizdaje (prereleases) so prezrti. Zahteva `ReleaseNotes__AppVersion`; brez tega se noben ukaz ne prikaže.
- `ReleaseNotes__UpdateCheckIntervalHours`: Kako pogosto se osveži seznam GitHub izdaj, v urah. Z умолчанию je `6`. Krajši interval omogoča, da je nova različica v dolgotrajni instanci vidna hitreje, daljši interval pa zmanjša število pozivov GitHub API. Minimum je `1`.
- `ReleaseNotes__RequestTimeoutSeconds`: Čas izteka (timeout) za en poziv GitHub API, v sekundah. Z умолчанию je `10`. Ko čas poteče, changelog in ukaz za posodobitev ostanejo izklopljeni za ta poskus namesto otežževanja zahtevka; naslednji prevernik ponovi poskus.

### 🔧 Nastavitve vzdrževanja baze podatkov {#database-maintenance-settings}
- `DatabaseMaintenance__Enabled`: Omogoči ali onemogoči samodejno dnevno vzdrževanje baze podatkov (true/false). Privzeto je `false`. Ko je funkcija omogočena, bo sistem samodejno izvajal operacije VACUUM ANALYZE za optimizacijo zmogljivosti baze podatkov in preprečevanje nabiranja nepotrebne rasti (bloat). Za več podrobnosti si oglejte [Database Maintenance Guide](DatabaseMaintenance.md).
- `DatabaseMaintenance__DailyExecutionTime`: Čas dne, ko se mora izvesti vzdrževanje baze podatkov, v 24-urnem formatu (HH:mm). Privzeto je `02:00`. Izberite čas med nizko aktivnostjo sistema.
- `DatabaseMaintenance__TimeoutMinutes`: Najvišji dovoljeni čas za operacije vzdrževanja v minutah. Privzeto je `30`. Za večje baze podatkov povečajte to vrednost.

### 🧬 Nastavitve deduplikacije prilog {#attachment-deduplication-settings}

Deduplikacija prilog shrani vsako edinstveno vsebino priloge le enkrat (identifikacija vsebine s SHA-256) in je **osnovna funkcija, ki je vedno vklopljena** – namerno ni izklopiteča stikala. Razpolagajo lahko le nastavitve za obdelavo na ob了吗 (batch) in načrtovanje, navedene spodaj. Za celovite podrobnosti si oglejte [Priročnik za deduplikacijo prilog](AttachmentDeduplication.md).

- `AttachmentDeduplication__BatchSize`: Število obstoječih prilog, prevedenih v okviru transakcije med enkratno procesom migracije obstoječih podatkov v ozadju. Privzeto je `200`. Večje vrednosti omogočajo hitrejšo migracijo, vendar uporabljajo več memorije/obremenitve baze podatkov na paket.
- `AttachmentDeduplication__DelayBetweenBatchesMs`: Valjček (v milisekundah) med paketi migracije za omejitev obremenitve baze podatkov na obremenjenih sistemih. Privzeto je `0` (brez pavze).
- `AttachmentDeduplication__StartupDelaySeconds`: Zamuditev (v sekundah) po zagonu aplikacije, preden se začne migracija v ozadju, da se bo migracija sheme lahko dokončala. Privzeto je `20`.
- `AttachmentDeduplication__OrphanCleanupIntervalHours`: Interval (v urah) stalnega čiščenja (garbage collection), ki odstranjuje vsebine prilog, ki jih več ne povezuje noben e-poštni zapis. Privzeto je `12`. To teče neodvisno od `DatabaseMaintenance__Enabled`.
- `AttachmentDeduplication__CommandTimeoutSeconds`: Čas izteka ukaz za bazo podatkov (v sekundah) za operacije paketov migracije (INSERT s SHA-256 hashiranje in UPDATE). Privzeto je `300` (5 minut). Povečajte to vrednost za zelo velike baze podatkov ali priloge ali jo zmanjšajte, če želite hitrejšo zaznavo napake. Če paket še vedno izteče, servis samodejno poskusi ponovno z polovico velikosti paketa.

### 💾 Nastavitve shrambe za račune {#account-storage-settings}

Prikaz shrambe na račun prikazuje porabo shrambe baze podatkov (vsa polja e-pošte + priloge) za vsak račun v tabeli "Account Overview" v nadzorni plošči in tabeli "Show All" v MailAccounts. Samostojna procesna storitev v ozadju (`AccountStorageRefreshService`) izračuna vrednosti tako, da sešteje PostgreSQL `pg_column_size` po vsaki stolbci (ki zajema vsa polja e-pošte brez branja vsebine e-pošte) in jih predrami v tabeli `AccountStorageCache`. Ta storitev deluje neodvisno od `DatabaseMaintenance__Enabled`.

- `AccountStorage__Enabled`: Omogoči ali onemogoči storitev osveževanja shrambe (true/false). Privzeto je `true`. Ko je omogočena, storitev ob zagonu opravi obnavo (backfill) preostalih računov, ki se lahko nadaljuje (varno pri okvarah prek `AccountStorageBackfillState`), nato pa izvaja dnevno popolno osveževanje. Ko je onemogočena, se vrednosti shrambe posodabijo le, ko so e-poštna sporočila sinhronizirana, uvožena ali izbrana, vendar se prikazane vrednosti lahko čez čas zastarejo.
- `AccountStorage__DailyExecutionTime`: Čas dneva (24-urnski format `HH:mm`) za dnevno popolno osveževanje vseh računov. Privzeto je `02:30`. Izberite čas med nizko aktivnostjo sistema.
- `AccountStorage__BackfillDelayMs`: Zamuditev (v milisekundah) med računi med začetno obnovo (backfill) ob zagonu. Privzeto je `5000`. Nižje vrednosti pospešijo obnovo, vendar povečajo obremenitev baze podatkov; za zelo velike arhive povečajte to vrednost, da preprečite preobremenitev baze podatkov.
- `AccountStorage__RefreshBatchDelayMs`: Zamuditev (v milisekundah) med računi med dnevnim popolnim osveževanjem. Privzeto je `1000`. Nižje vrednosti pospešijo osveževanje, vendar povečajo obremenitev baze podatkov; za zelo velike arhive povečajte to vrednost.
- `AccountStorage__CommandTimeoutSeconds`: Čas izteka ukaza baze podatkov (v sekundah) za izračun shrambe na račun (`pg_column_size` nad vsemi vrsticami računa). Privzeto je `300` (5 minut). Izračun bere vsako vrstico e-pošte, vključno s TOAST podatki, kar lahko pri zelo velikih arhivah (več kot 250k e-poštnih sporočil) traja več kot minuto; prejšnja 30-sekundna privzeta vrednost Npgsql je povzročala tiho neuspelo osveževanje in povzročila, da je nadzorna plošča prikazovala zastarele vrednosti. Če se izračun pri vašem arhivu še vedno izteče, povečajte to vrednost.

> 💡 **Opomba**: Vrednosti shrambe se osvežijo takoj po vsaki sinhronizaciji, uvozu ali izbrisu zaradi politike zadrževanja (retention), zato so prikazane vrednosti aktualne tudi brez dnevnega osveževanja. Dnevno osveževanje je varnostna mreža, ki zajame izjemne primere (npr. neposredne spremembe v bazi podatkov).

### 📝 Nastavitve beleženja {#logging-settings}
- `Logging__LogLevel__Default`: Privzeta raven beleženja za aplikacijo. Razpoložljive ravni so: `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical`, `None`. Privzeto je `Information`.
- `Logging__LogLevel__Microsoft_AspNetCore`: Raven beleženja za sporočila okvira ASP.NET Core. Privzeto je `Warning`.
- `Logging__LogLevel__Microsoft_EntityFrameworkCore_Database_Command`: Raven beleženja za ukaze baze podataka Entity Framework. Privzeto je `Warning`.

### 🛡️ Varnostne nastavitve {#security-settings}
- `AllowedHosts`: Seznam gostiteljev, ločen s točka, ki jih lahko aplikacija poslužuje. To pomaga preprečiti napade na HTTP Host header. Primer: `AllowedHosts=mailarchiver.example.com;www.mailarchiver.example.com`. **Pomembno**: V produkcijskih okoljih ne uporabljajte `*`, saj to onemogoča preverjanje host headerja.

#### 🔐 Šifriranje poverilnikov pri shranjevanju {#credential-encryption-at-rest}
Poverila e-poštnih računov (IMAP geslo, M365 client secret in MSA OAuth tokeni) lahko v bazi podatkov šifrirate. Ključ za šifriranje se shranjuje **zunaj** baze podatkov (pod متغيرna okolja / Docker secret), zato sama kopija baze podatkov ni dovoljna za branje poveril.

- `Security__CredentialEncryptionKey`: Base64 kodiran 256-bitni (32 bajta) ključ za šifriranje. Generirajte ga z:
  ```bash
  openssl rand -base64 32
  ```
  Vrednost nastavite kot okoljsko spremenljivko (priporočeno: `Security__CredentialEncryptionKey` v vašem datoteki compose ali v okolju kontejnerja). Aplikacija ne podpira Docker secret v slogu `_FILE` — če uporabljate Docker secret, ga montirajte in naložite njegovo vsebino v okoljsko spremenljivko v vašem entrypointu. Ključa nikoli ne dodajajte v `appsettings.json`. Ko je ključ konfiguriran, se poverila šifrirajo ob zapisu, servis v ozadju pa enkrat prešifrirata obstoječa poverila v besedilni obliki.
- `Security__EncryptAccountCredentials`: Omogoči ali onemogoči šifriranje novih/posodobljenih vrednosti poveril (true/false). Privzeto je `true`. Ko ključ ni konfiguriran, se poverila shranijo kot besedilo in se ob zagonu zabeleži opozorilo — obstoječe namestitve niso vplivane, dokler ni zagotovljen ključ.
- `Security__CredentialEncryptionBackfill`: Ali naj servis v ozadju ob zagonu šifriral obstoječa poverila v besedilni obliki (true/false). Privzeto je `true`. Če ključ ni konfiguriran, se ne bo nič zgodilo.
- `Security__CredentialEncryptionKeyPrevious`: Ob optionalni prejšnji ključ, uporabljen le za dešifriranje vrednosti, ki so bile šifrirane s tem ključem (za rotacijo ključev). Nove vrednosti so vedno šifrirane s `Security__CredentialEncryptionKey`.

  > ⚠️ **Rotacija ključev**: po rotaciji ohranite `Security__CredentialEncryptionKeyPrevious` konfiguriran **dokler vsako poverilo ni ponovno zapisano** (npr. z urejanjem računa ali samodejnim osvežitvanjem OAuth tokena) — obstoječe vrednosti, šifrirane s starim ključem, niso samodejno ponovno šifrirane s novim ključem. Ko odstranite prejšnji ključ, postane katero koli poverilo, ki je še vedno šifrirano s tem, nečitljivo in ga je treba znova vnesti. Dokler je konfiguriran, ga morate skrbeti tako varno kot trenutni ključ.

> ⚠️ **Ključ varujte**: Brez ključa šifriranih poveril ni mogoče povrniti in jih je treba znova vnesti. Združite ga z varnostno kopijo skupaj z (vendar ločeno od) vašimi varnostnimi kopijami baze podatkov.
>
> 💡 **Obstoječe namestitve**: Varno nadgradite — dokler ni nastavljen `Security__CredentialEncryptionKey`, se nič ne spremeni. Ključ nastavite, ko ste pripravljeni; obstoječa poverila v besedilni obliki ostanejo čitljiva in se v ozadju šifrirajo.

### 🔐 OIDC Configuration {#oidc-configuration}

Za podrobna navodila za nastavitev avtentikacije OpenID Connect si oglejte [OIDC Implementation Guide](OIDC_Implementation.md).

#### Basic OIDC Settings {#basic-oidc-settings}
- `OAuth__Enabled`: Omogoči ali onemogoči OIDC avtentikacijo (true/false)
- `OAuth__Authority`: URL avtoritete OpenID Connect (npr. https://sts.windows.net/{TENANT-ID}/ za Azure AD)
- `OAuth__ClientId`: Client ID, ki ga je dodelil vaš ponudnik identitete
- `OAuth__ClientSecret`: Client secret, ki ga je dodelil vaš ponudnik identitete
- `OAuth__DisplayName`: Nepriobvezilno ime za prikaz na gumbu za OIDC prijavo in strani za samodejni preusmeritev (npr. `PocketID SSO`). Če je izpuščeno, se uporabi splošni napis "Login with OAuth".
- `OAuth__ClientScopes__0`: Prvi scope, zahtevan od ponudnika identitete (openid)
- `OAuth__ClientScopes__1`: Drugi scope, zahtevan od ponudnika identitete (profile)
- `OAuth__ClientScopes__2`: Tretji scope, zahtevan od ponudnika identitete (email)
- `OAuth__ResponseMode`: Nepriobvezilni način odgovora za zahtevo za avtorizacijo (`query`, `fragment` ali `form_post`). Privzeto je `form_post`, privzeto za ASP.NET Core. Nastavite na `query` za ponudnike, ki ne podpirajo `form_post`, kot je Synology SSO Server. Oglejte si [Provider Compatibility](OIDC_Implementation.md#provider-compatibility).
- `OAuth__AutoApproveUsers`: Samodejno odobrite nove OIDC uporabnike brez zahtevanja ročnega odobritve administratorja (true/false). Privzeto je `false`.

#### User Provisioning Settings {#user-provisioning-settings}
- `OAuth__AutoApproveUsers`: Samodejno odobrite nove OIDC uporabnike brez zahtevanja ročnega odobritve administratorja (true/false). Privzeto je `false`. Ko je funkcija omogočena, so uporabniki, ki se avtenticirajo prek ponudnika OIDC, takoj aktivirani in lahko dostopajo do aplikacije. Ko je onemogočena (privzeto), so novi OIDC uporabniki ustvarjeni kot neaktivni in zahtevajo ročno aktivacijo s strani administratorja. Za podrobne informacije oglejte [Auto-Approve OIDC Users](OIDC_Implementation.md#auto-approve-oidc-users).
- `OAuth__AdminEmails__0`, `OAuth__AdminEmails__1`, itd.: E-poštni naslovi, ki bi morali biti samodejno dodeljeni kot administratorji. Uporabniki s temi e-poštnimi naslovi bodo ob prvi OAuth prijavi ustvarjeni kot aktivni administratorji, s čimer bodo preskočili običajni postopek odobritve. Primerjava e-poštnih naslovov ni občutljiva na velike in male črke.

#### Passwordless Login Settings {#passwordless-login-settings}
- `OAuth__DisablePasswordLogin`: Onemogoči prijavo z uporabniškim imenom/geslom (true/false). Privzeto je `false`. Ko je funkcija omogočena, je obrazec za geslo skrit **in** strežnik zavrne vsak POST za geslo, zato je na voljo le OAuth prijava. Zahteva `OAuth__Enabled=true`. Če je OAuth onemogočen, ta nastavitev nima učinka.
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

## 🔐 Kestrel HTTPS Configuration (Optional) {#kestrel-https-configuration-optional}

Čeprav je namen aplikacije dostop preko obratnega proxyja (reverse proxy) s protokolom HTTPS, lahko nastavite tudi spletni strežnik Kestrel za uporabo SSL/TLS certifikatov. To zagotavlja končno šifriranje (end-to-end encryption) med obratnim proxyjem in posojednikom (container) aplikacije.

### Configuration Steps {#configuration-steps}

1. **Generirajte ali pridobite SSL certifikat** v PFX formatu (npr. `localhost.pfx`)

2. **Dodajte naslednje spremenljivke okolja** v vaš `docker-compose.yml` za storitev `mailarchive-app`:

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

4. **Dodajte preslikavo volumena** za certifikat:

```yaml
volumes:
  - ./data-protection-keys:/app/DataProtection-Keys
  - ./certs:/https  # Certificate directory
```

5. **Namestite datoteko certifikata** (npr. `localhost.pfx`) v direktorij `./certs` na vašem gostiteljskem sistemu.

### Environment Variable Explanations {#environment-variable-explanations}

- `Kestrel__Endpoints__Http__Url`: URL končnega mesta HTTP (privzeto: http://0.0.0.0:5000)
- `Kestrel__Endpoints__Https__Url`: URL končnega mesta HTTPS (privzeto: https://0.0.0.0:5001)
- `Kestrel__Endpoints__Https__Certificate__Path`: Pot do PFX datoteke certifikata znotraj posojednika
- `Kestrel__Endpoints__Https__Certificate__Password`: Geslo za PFX datoteko certifikata

> 💡 **Note**: Ta konfiguracija je neobvezna. Če uporabljate obratni proxy z HTTPS (priporočeno), lahko komunikacija med obratnim proxyjem in aplikacijo ostane na HTTP. Vendar pa za največjo varnost v občutljivih okoljih morda želite omogočiti tudi HTTPS na Kestrelu, da zašifrirate celotno pot komunikacije.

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

**Pomembno**: Docker Compose samodejno bere datoteko `.env` iz istega direktorija — datoteke **ne** morate navajati ročno. Vse spremenljivke, definirane v `.env`, so na voljo v `docker-compose.yml` prek sintakse `${VARIABLE_NAME}`.

### 🐳 Prilagojena `docker-compose.yml` {#adapted-docker-composeyml}

`docker-compose.yml` iz korakov za namestitev je treba prilagoditi tako, da namesto trdno vstavljenih tajnosti uporabite vstavke (placeholders):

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

- Uporabite močna gesla in spremenite privzete poverilnice. Gesla morajo biti dolga vsaj 12 znakov in vključevati mešanico velikih in malih črk, številk ter posebnih znakov. Izogibajte se uporabi pogostih besed ali podatkov, ki jih je lahko enostavno ugani.
- Za produkcijo upoštevajte implementacijo HTTPS z obratovalno posrednico (reverse proxy).
- Priporočamo redno varnostno kopiranje PostgreSQL baze podatkov. Za podrobne postopke varnostnega kopiranja in obnavljanja poglejte [Backup and Restore Guide](BackupRestore.md).
