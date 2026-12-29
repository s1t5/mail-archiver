# 🛠️ Mail Archiver beállítási útmutató {#mail-archiver-setup-guide}

[← Vissza a dokumentáció indexéhez](index.md)

## 📋 Áttekintés {#overview}

Ez az útmutató részletes utasításokat nyújt a Mail Archiver alkalmazás Docker Compose segítségével történő beállításához.

## 🛠️ Előfeltételek {#prerequisites}

- [Docker](https://www.docker.com/products/docker-desktop)
- [Docker Compose](https://docs.docker.com/compose/install/)

## 🚀 Telepítési lépések {#installation-steps}

1. Telepítse a szükséges előfeltételeket a rendszerére.

2. Hozzon létre egy `docker-compose.yml` fájlt a következő tartalommal:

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

3. Szerkesztse a `docker-compose.yml` adatbázis-konfigurációt, és állítson be biztonságos jelszót a `POSTGRES_PASSWORD` és a `ConnectionString` változókba.

4. Ha hitelesítést szeretne használni (ami erősen ajánlott), határozzon meg egy `Authentication__Username` és `Authentication__Password`, amelyet a rendszergazda felhasználó használ.

5. A `TimeZone__DisplayTimeZoneId` környezeti változót az Ön által preferált időzónához igazítsa (alapértelmezett: "Etc/UCT"). Bármilyen IANA időzóna azonosítót használhat (pl. "Europe/Berlin", "Asia/Tokyo").

6. Opcionálisan konfigurálhatja a `Logging__LogLevel` környezeti változókat az alkalmazás naplózási részletességének szabályozására. Tekintsen a lent található Logging Settings szakaszra az elérhető lehetőségekért.

7. Konfiguráljon egy Ön által választott reverse proxy-t https és hitelesítés használatával az alkalmazáshoz való hozzáférés biztonságosítására.

> ⚠️ **Figyelem**: Magán az alkalmazás nem biztosít titkosított hozzáférést https keresztül! Ezt egy reverse proxy segítségével kell beállítani!

8. A konténerek első indítása:
```bash
docker compose up -d
```

9. Konténerek újraindítása:
```bash
docker compose restart
```

10. Az alkalmazás elérése

11. Lépjen be a meghatározott hitelesítő adatokkal, és adja hozzá az első e-mail fiókját:
   - Navigáljon az "Email Accounts" részhez
   - Kattintson a "New Account" gombra
   - Adja meg a szerveradatokat és a hitelesítő adatokat
   - Mentés és az archiválás elindítása!
   - Ha szeretné, hozzon létre egyéb felhasználókat, és rendeljen hozzájuk fiókokat.

## 📚 Környezeti változók magyarázata {#environment-variable-explanations}

### 🗄️ Adatbázis-kapcsolat {#database-connection}
- `ConnectionStrings__DefaultConnection`: A PostgreSQL adatbázishoz való csatlakozási karakterlánc. Szükség szerint módosítsa a `Host`, `Database`, `Username`, és `Password` értékeket.

### 🔐 Hitelesítési beállítások {#authentication-settings}
- `Authentication__Username`: Az admin fiók felhasználónévje.
- `Authentication__Password`: Az admin fiók jelszava.
- `Authentication__SessionTimeoutMinutes`: A munkamenet lejárati ideje perces egységben. Ez a nem tartós (non-persistent) bejelentkezési cookie-re vonatkozik; azok a felhasználók, akik a bejelentkezési űrlapon bepipálják a **Remember Me** lehetőséget, helyette egy fix 7 napig érvényes tartós cookie-t kapnak. See [User Management → Remember Me](UserManagement.md#staying-signed-in-the-remember-me-checkbox).
- `Authentication__CookieName`: A hitelesítési cookie neve.
- `Authentication__CookieSameSite`: A hitelesítési, munkamenet (session) és CSRF védelem cookie-k SameSite attribútumának konfigurálása. Érvényes értékek:
  - `Strict` (alapértelmezett): Maximális biztonság. A cookie-k csak ugyanazon a webhelyen (same-site) történő kérések során kerülnek elküldésre. Ez problémákat okozhat, ha külső linkekről navigálnak az alkalmazásba (pl. egy másik weboldalról kattintanak egy linkre), mivel a meglévő munkamenet nem lesz felismerhető.
  - `Lax`: Ajánlott reverse proxy használata esetén. A cookie-k a legfelső szintű navigációk (top-level navigations) és ugyanazon a webhelyen történő kérések során is elindulnak, lehetővé téve a felhasználók számára, hogy külső linkeken keresztül is elérjék az alkalmazást a POST kérések CSRF védelme mellett is.
  - `None`: A cookie-k minden kérés során elindulnak. HTTPS-t és a `Secure` attribútumot igényel. Csak akkor használja, ha specifikus webhelyközi (cross-site) követelményei vannak, és érteni fogja a biztonsági következményeket.

### 🔌 REST API Beállítások {#rest-api-settings}
Az opcionális, csak olvasható REST API alapértelmezetten **le van kapcsolva**. A teljes útmutatóhoz tekintse meg a [REST API guide](API.md) dokumentációt.
- `Api__Enabled`: A csak olvasható REST API fő kapcsolója (alapértelmezett `false`). Ha `false`, minden `/api/*` útvonal `404` értéket ad vissza.
- `Api__AllowAttachmentDownloads`: Engedélyezi a csatolt fájlok byteinek letöltését az API keresztül (alapértelmezett `true`). Ha `false`, a csatolt fájl végpont `403` értéket ad vissza.
- `Api__AllowMessageDownloads`: Engedélyezi a teljes üzenetek letöltését az API keresztül, mind az újránépített `/eml`, mind az eredeti `/raw` formátumban (alapértelmezett `true`). Ha `false`, mindkét végpont `403` értéket ad vissza. Egy teljes üzenet tartalmazza a csatolt fájljait, ezért **mind** ez a kapcsoló, mind a `Api__AllowAttachmentDownloads` beállításnak `true`;_e egyiket is kikapcsolja, mindkét végpont elérhetetlenné válik.
- `Api__EnableSwaggerUi`: A Swagger UI elérhető a `/apidocs` oldalon, az OpenAPI dokumentum pedig a `/apidocs/spec/v1.json` oldalon (alapértelmezett `true`). Mindkettőhez bejelentkezett böngésző-előrendeltség szükséges.
- `Api__DefaultPageSize`: Az alapértelmezett oldalkategória mérete a listázási végpontokhoz, ha nincs megadva (alapértelmezett `20`).
- `Api__MaxPageSize`: A maximum megengedett oldalkategória mérete; a nagyobb lekéréseket korlátozzuk (alapértelmezett `100`).
- `Api__RateLimitPerMinute`: Fix ablakos lekérdezési keret API-kulcsonként percenként (alapértelmezett `120`).

### 🤖 MCP szerver beállítások {#mcp-server-settings}

Az opcionális MCP (Model Context Protocol) szerver ugyanazt a csak olvasási joggal rendelkező e-mail hozzáférést biztosítja az AI ügynökök számára a Streamable HTTP transzpor través, hasonlóan a REST API-hoz. Alapértelmezetten **ki van kapcsolva**. A teljes útmutatóért lásd az [MCP guide](MCP.md) dokumentációt. Az MCP ugyanazokat az API kulcsokat használja, mint a REST API (`ma_...` bearer tokenek), és ugyanazt a felhasználónkénti fiók-hozzáférést.
- `Mcp__Enabled`: A fő kapcsoló a MCP szerverhez (alapértelmezetten `false`). Ha `false`, a `/mcp` végpont `404` értéket ad vissza.
- `Mcp__AllowAttachmentDownloads`: Engedélyezi a `get_attachment` eszköz számára, hogy csatolmányбайt adjon vissza (alapértelmezetten `true`). Ha `false`, az eszköz hibát ad vissza.
- `Mcp__DefaultPageSize`: Az `search_emails` által használt alapértelmezett oldalméret, ha a hívó elmarad a `pageSize` paraméter megadásától (alapértelmezetten `20`).
- `Mcp__MaxResults`: A felső felső határ az `search_emails` oldalméretére; a nagyobb értékek korlátozásra kerülnek (alapértelmezetten `100`).
- `Mcp__MaxAttachmentBytes`: Maximális csatolmány mérete (байtban), amelyet a `get_attachment` eszköz base64 formátumban ad vissza; a nagyobb csatolmányok elutasításra kerülnek (alapértelmezetten `10000000` ≈ 10 MB).
- `Mcp__AllowMessageDownloads`: Engedélyezi a `get_email_eml` és a `get_email_raw` eszközök számára, hogy teljes üzeneteket adjanak vissza (alapértelmezetten `true`). Ha `false`, az eszközök hibát adnak vissza. Egy teljes üzenet tartalmazza a csatolmányait, ezért **mind** ez a kapcsoló, és a `Mcp__AllowAttachmentDownloads` is `true` állapotban kell lennie; bármelyik kikapcsolása mindkét eszközt elérésiлhetetlenné teszi.
- `Mcp__MaxMessageBytes`: Maximális üzenet mérete (байtban), amelyet a `get_email_eml` és a `get_email_raw` eszközök inline formában adnak vissza; a nagyobb üzenetek elutasításra kerülnek (alapértelmezetten `10000000` ≈ 10 MB).
- `Mcp__RateLimitPerMinute`: Fix ablakos kérepi költségvetés API kulcs csoportonként percenként (alapértelmezetten `120`).

### 📨 MailSync Beállítások {#mailsync-settings}
- `MailSync__IntervalMinutes`: Az e-mailek szinkronizálása közötti perces intervallum. Ez a globális alapértelmezett; minden fiók egyenként felülírhatja azt a Create/Edit oldalon (hagyja üresen a megadott alapértelmezett használatához).
- `MailSync__FullSyncIntervalHours`: Opcionális globális alapértelmezett az automatikus teljes újraszinkronizálásokhoz, órában kifejezve. Ha nincs beállítva (az alapértelmezett), nem fut automatikus teljes szinkronization, hacsak nincs megadva egy fiókonkénti `FullSyncIntervalHours` érték a Create/Edit oldalon. A fiókonkénti értékek felülírják ezt a globális alapértelmezettet.
- `MailSync__TimeoutMinutes`: Fiókonkénti szinkron leállási idő (timeout) perces egységben. Egy szinkron, amely túl hosszú ideig fut, a következő üzenet határonál megáll, megőrzi a checkpointjeit, és a következő futtatáskor folytatja; a feladatot `Timed Out` jelzi, és a `LastSync` nem halad előre. Csak időzített szinkronokra vonatkozik; a felületről indított szinkron (manuális szinkron vagy teljes újraszinkron) timeout nélkül fut. Az `0` (az alapértelmezett) vagy bármely nem pozitív érték azt jelenti, hogy nincs timeout. Frissítés előtt ellenőrizze az értéket, ha nagy postafiókokat szinkronizál. Lásd: [Synchronization.md](Synchronization.md#-stopping-a-sync-early).
- `MailSync__ConnectionTimeoutSeconds`: Az IMAP kapcsolatok számára megadott csatlakozási timeout másodpercekben.
- `MailSync__CommandTimeoutSeconds`: Az IMAP parancsok számára megadott parancscsoport-timeout másodpercekben.
- `MailSync__AlwaysForceFullSync`: Arról, hogy mindig kényszerítsen-e teljes szinkronizálást (true/false).
- `MailSync__IgnoreSelfSignedCert`: Arról, hogy figyeljen-e el az önmagában aláírt (self-signed) tanúsítványokat (true/false).
- `MailSync__MaxConcurrentSyncs`: Hány fiók szinkronizálása futhat egyszerre. Alapértelmezett: `1` (soros, visszafelejthető kompatibilitású). A scheduler nem egy teljes batchre vár, hanem új helyeket tölt be, amint azok felszabadulnak, így egy lassú postafiók már nem tartja vissza a többit. Növelje a több fiók egyidejű szinkronizálásához — vegye figyelembe a szolgáltató sebességkorlátait és a helyi erőforrás-használatot. Lásd: [Synchronization.md](Synchronization.md#-how-accounts-are-scheduled).
- `MailSync__InterAccountDelaySeconds`: Opcionális, másodperces késleltetés (stagger delay), amely minden fiók szinkronfeladat végén alkalmazásra kerül. Alapértelmezett: `0` (nincs késleltetés). Hasznos a hirtelen kezdési robbanások elkerülésére, amikor `MaxConcurrentSyncs > 1`.
- `MailSync__MaxIssuesPerKind`: Hány darab minden típusú problémát emlékezik meg egy szinkronfeladat a fiók oldalon. A sikertelen mappák, a hiányzó mappák és a sikertelen üzenetek külön költségvetésűek, így egy típusú probléma tömegléte nem tünteti el a többi típust; a keret fölötti bármi csak számlálásra kerül, nem pedig megőrzésre. Alapértelmezett: `20`. Az `0` kikapcsolja a részletezést, és csak a számlálókat hagyja meg. Lásd: [Synchronization.md](Synchronization.md#-observing-the-sync).
- `MailSync__GlobalExcludedFolders__<n>`: Mappák, amelyeket a szinkronizálás kizár **minden** fiók esetében, a fiókonkénti kizárt mappák listáján felül. Alapértelmezettként üres, így a meglévő beállítások nem változnak. A két lista **kiegészíti** egymást — egy mappa akkor kerül kihagyásra, ha bármelyik listával egyezik — és mindkettő ugyanazokat a szabályokat használja: pontos egyezés a teljes útvonalon, pontos egyezés a mappa nevén, útvonal-suffix egyezés (így a `Drafts` is egyezik a `INBOX/Drafts` és `INBOX.Drafts` értékekkel), és minden, ami a mappa alatt található, ha a `MailSync__ExcludeSubfolders` be van kapcsolva. Az egyezés nem érzékeny a kis- és nagybetűkre. Hasznos, ha sok postafiókot importál ugyanazon a szerveren, ahol a másik lehetőség minden fiókban azonos kizárási listát vezetni lenne. Alapértelmezettként nincs kizárt mappa; hogy mely nevek érdemeklőek a listázáshoz, az a szervertől és annak nyelvétől függ. Példa egy postafiók-fafelakra, amely tartalmaz kalendárium- és kontakt mappákat is:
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
- `MailSync__ExcludeSubfolders`: Arról, hogy egy kizárási bejegyzés tartalmazza-e a megnevezett mappa alatti mappákat is. Ez mind a fiókonkénti listára, mind a telepítésen átívelő listára vonatkozik, és mindkét szolgáltatóra egyaránt. Alapértelmezett: `false`, ami a beállítás létezése előtti viselkedést követi: egy `Deleted Items` bejegyzés csak azt a mappát érinti, és egy faág archiválás kör வெளியே kerülése a gyökér és minden alatta lévő mappa megnevezésével történik. Állítsa `true` értékre, ha egy bejegyzés az alatta lévő teljes fát is kizárja — egy `Deleted Items` bejegyzés ekkor a `Deleted Items/2024` és az ág többi részét is archiválás kör வெளியே tartja. A szabály az útvonal-szeparátorra rögzül, így egész mappákat vesz igénybe, és soha nem egy név részét: a `Archive` lefedi a `Archive` és a `Archive/Team` elemeket, de érintetlenül hagy egy `Team Archive Review` nevű postafiók mappát. A `.` is szeparátorként számít, ugyanúgy, ahogy a path-suffix szabály kezeli.

### 📧 Eredeti üzenetek tárolási beállításai {#original-message-storage-settings}

Alapértelmezetten az archiváló csak az e-mail feldolgozott részeit tárolja, így egy exportált `.eml` egy rekonstrukció: az átadási kódolások (transfer encodings), a MIME határok és a fejléc-összef Foldolás eltérhetnek a megadott üzenettől, a DKIM aláírások pedig már nem igazolhatók. `RawMessages:Enabled` esetén az eredeti teljes üzenet is tárolásra kerül.

| Paraméter | Alapértelmezett | Cél |
|-----------|---------|---------|
| `RawMessages__Enabled` | `false` | Minden új archivált e-mail eredeti változatának tárolása. |
| `RawMessages__Storage` | `postgres` | A byte-ok tárolási helye: `postgres` vagy `filesystem`. |
| `RawMessages__MaxMessageSizeMb` | `50` | A nagyobb üzenetek az eredeti változatuk nélkül kerülnek archiválásra. `0` = nincs limit. |
| `RawMessages__IncludeGraph` | `true` | Microsoft 365 (Graph) fiókok eredeti változatainak tárolása is. |
| `RawMessages__FileSystem__BasePath` | `RawMessages` | Az üzenetfájlok mappája. A Dockerben mountolt volumenre kell mutasson. |
| `RawMessages__FileSystem__ShardDepth` | `2` | A mappaszintek, amelyek alá az e-mail azonosító elosztásra került. |
| `RawMessages__FileSystem__VerifyChecksumOnRead` | `true` | A SHA-256 ellenőrzése minden letöltéskor. |
| `RawMessages__FileSystem__OrphanCleanupEnabled` | `true` | Az olyan üzenetfájlok eltávolítása, amelyekhez már nincs hivatkozás. |
| `RawMessages__FileSystem__OrphanCleanupIntervalHours` | `24` | Mennyi gyakorisággal futjon ez a tisztítás. |
| `RawMessages__FileSystem__OrphanCleanupGraceHours` | `24` | Ezen időpontnál fiatalabb fájlok soha nem kerülnek eltávolításra. |
| `RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds` | `300` | Indítás utáni első tisztítás előtti késleltetés, hogy az olyan importálás, amely még írás folyamatában van, ne kerüljön elvarázsolásra. |
| `RawMessages__IntegrityCheck__Enabled` | `false` | Időzített integritás-ellenőrző futtatása minden tárolt eredeti fájlra. |
| `RawMessages__IntegrityCheck__IntervalHours` | `168` | Mennyi gyakorisággal futjon egy teljes kör. |
| `RawMessages__IntegrityCheck__BatchSize` | `200` | Batch-alapú ellenőrzött üzenetek; a checkpoint batch-enként halad előre. |
| `RawMessages__IntegrityCheck__StartupDelaySeconds` | `300` | Indítás utáni első kör előtti késleltetés. |

A `RawMessages__IntegrityCheck__Enabled` segítségével egy háttérfolyamat minden tárolt eredeti fájlt hash-el, és összeveti az archiváláskor rögzített ellenőrzőértékkel (checksum) mindkét tároló backendnél. A folyamat batch-alapú és újraindítás-biztos: a kurzor és a számlálók egyetlen állapotsorban élnek, így az újraindítás ott folytatódik, ahol az előző futás megállt, egy befejezett kör pedig újra indul a `IntervalHours` után. A hibás értékek, a hiányzó fájlok és az olyan eredetiek, amelyek nem olvashatók vagy nem dekomprimálhatók, az e-mail azonosítóval együtt, error szinten kerülnek logolásra. A sikertelen futás öt perccel később, a checkpoint-nélől megpróbálódik újra.

!!! warning "A fájlrendszer backendnek mountolt volumenre van szüksége"
    A `RawMessages__Storage=filesystem` esetén a üzenetfájlok a database kívül élnek.
    Bind mount nélkül a konténer írható rétegében vannak, és a következő konténer újraindításkor elveszítődnek, míg az adatbázis sorai megmaradnak. A mappát az adatbázis dump-jával együtt biztonságnak kell menteni.

Lásd a **[Original Message Storage](RawMessages.md)** részt a teljes leírásért: hol érhető el az eredeti üzenet, a tároló backendek, hogyan mozgatja a meglévő üzeneteket a `--migrate-raw-storage` segítségével, és mit kell biztonságnak menteni.

### 📈 Monitoring Beállítások {#monitoring-settings}

| Paraméter | Alapértelmezett | Cél |
|-----------|---------|---------|
| `Health__SyncStaleMinutes` | `0` | Eztől idősebb engedélyezett fiókok esetén a `/api/v1/health` jelentés `Degraded`. A `0` kikapcsolja a ellenőrzést. |
| `Metrics__Enabled` | `false` | A Prometheus metrikák végpontjának és annak frissítési ciklusának engedélyezése. |
| `Metrics__RefreshMinutes` | `5` | Mennyire gyakran épüljön újra a metrikák pillanatképe. Az 1 alatti értékeket 1-re emeljük. |

Az egészségügyi (health) és metrikák végpontjaihoz admin API kulcs és `Api__Enabled=true` szükséges. A konténer saját liveness ellenőrzése hitelesítés nélküli, és nincs szüksége konfigurációra. A végpontok, a metrika nevek, a Prometheus konfiguráció és a Docker health check részleteiért lásd a **[Health and Metrics](Monitoring.md)** részt.

### 📤 BatchRestore Beállítások {#batchrestore-settings}
- `BatchRestore__AsyncThreshold`: Az e-mailek száma, amely aszinkron feldolgozást indít.
- `BatchRestore__MaxSyncEmails`: Az e-mailek maximális száma szinkron feldolgozáshoz.
- `BatchRestore__MaxAsyncEmails`: Az e-mailek maximális száma aszinkron feldolgozáshoz.
- `BatchRestore__SessionTimeoutMinutes`: A batch restore session timeout percenként.
- `BatchRestore__DefaultBatchSize`: Az e-mail műveletek alapértelmezett batch mérete.

### 🏢 Tenant Management Settings {#tenant-management-settings}
- `TenantManagement__MaxSelectedMailboxes`: A single Tenant Management művelet során hozzáadható e-mail fiókok maximális száma. Az alapértelmezett érték `1000`. Növelje ezt nagyon nagy tenant esetén, vagy csökkentse az véletlen tömeges importok megelőzésére. Ha a limit túllépésre kerül, a művelet hibával utasít rejected, és semmilyen fiók nem kerül létrehozásra. Részletekért lásd a [M365 Tenant Import Guide](M365TenantImport.md) dokumentációt.

### 🐄 Mailcow beállítások {#mailcow-settings}
- `Mailcow__MaxSelectedMailboxes`: A Mailcow egyetlen aktiválási futtatása során létrehozható postafiókok maximális száma. Az alapértelmezett érték `1000`. Csökkentse ezt a véletlen tömeges létrehozás megelőzéséhez, vagy növelje a nagy példányokhoz. Ha a limite túllépésre kerül, nem készülnek létre fiókok. További részletekért lásd a [Mailcow Instances](Mailcow.md) részt.
- A Mailcow integráció emellett megköveteli a `Security__CredentialEncryptionKey` használatát (lásd a [Security Settings](#-security-settings) részt). Egy példány csatlakoztatása és a postafiókok aktiválása is elutasításra kerül, amíg a hitelesítési adatok titkosítása nincs engedélyezve, így az API kulcs és a generált alkalmazás-jelszavak soha nem tárolhatók tiszta szövegként.
- Kibходяó hozzáférés szükséges a Mailcow HTTPS API-hoz és az IMAP hosthoz TLS felett (általában a `993` porton).

### 📦 BatchOperation Beállítások {#batchoperation-settings}
- `BatchOperation__BatchSize`: Az e-mail műveletek batch mérete.
- `BatchOperation__PauseBetweenEmailsMs`: Az egyes e-mailek közötti szünet milliversecondsben.
- `BatchOperation__PauseBetweenBatchesMs`: A batchok közötti szünet milliversecondsben.

### 📤 Offload Beállítások {#offload-settings}

A [date-windowed offload](Offload.md) beállításai. Az alapértelmezett értékek visszaadják az alkalmazás korábbi viselkedését, még a funkció léte előtt, így a telepítés, amely nem konfigurálja ezt a szekciót, nem érintett.
- `Offload__MaxConcurrentJobs`: Hány mentési vagy offload feladat futhat egyszerre. Az alapértelmezett érték `1`, amely megőrzi a feladatvára által eddig alkalmazott szigorúan szekvenciális feldolgozást. Ebben az esetben egy cél postaíratként legfeljebb egy feladat futhat, erre tekintet nélkül.
- `Offload__PrefetchMaxMessages`: Felső határérték arra, hogy hány üzenet indexelhető egy cél postaíratból a duplikáció detektálásához. Az alapértelmezett érték `500000`. Ez felett a vizsgálat egyetlen mappára szűkül le, és logolja, hogy a lefedettség csökkent meg.
- `Offload__ExcludedSourceFolders__0`, `__1`, ...: Forrás mappák, amelyek soha nem kerülnek offload-olásra, a megnevezés előtti egyezés és a mellékalmamapák lefedése előtt. Alapértelmezés szerint üres.
- `Offload__FolderRenameMap__<SourceFolder>`: A forrás mappa útvonal első szegmensének átírása, például `Offload__FolderRenameMap__Sent Items=Sent`. Alapértelmezés szerint üres.
- `Offload__MarkAsSeen`: Arról, hogy a hozzáadott leveleket olvasottként jelöli-e a rendszer. Az alapértelmezett érték `true`, ami megegyezik a meglévő mentési viselkedéssel.

Mindkét mappa beállítás szándékosan üres: a mappák átírása vagy törlése kérés nélkül meglephetné azokat, akik már használják a mentési folyamatot. Egy konfiguráció nélküli futtatás tehát mindent migratál, a spam mappákat is beleértve, és egy második speciális mappák készletet hoz létre a cél mappa saját mappái mellett.

### 📊 Sávszélesség-követési beállítások {#bandwidth-tracking-settings}

- `BandwidthTracking__Enabled`: Az IMAP sebességkorlátozás kezeléséhez használt sávszélesség-követés engedélyezése vagy kikapcsolása (true/false). Az alapértelmezett érték `false`. Ha engedélyezve van, a rendszer fiálonként követi a sávszélesség-használatot, és szüneteltetheti a szinkronizálást, ha elérjük a szolgáltató korlátait. További részletekért tekintse meg a [Rate Limit Handling](RateLimitHandling.md) részt.
- `BandwidthTracking__DailyLimitMb`: Napi letöltési limit megabایتban fiálonként. Az alapértelmezett érték `25000` (25 GB). A sávszélesség-korlátozással rendelkező szolgáltatóknál állítsa ezt a sebességkorlátozásuknak megfelelően (pl. `2500` azoknál a szolgáltatóknál, akiknek ~2500 MB napi limitjük van). A rendszer szünetelteti a szinkronizálást, ha ez a limit elérhetővé válik.
- `BandwidthTracking__WarningThresholdPercent`: A napi limit százaléka, amelynél figyelmeztető üzenetek kerülnek naplózásra. Az alapértelmezett érték `80`. Amikor a sávszélesség-használat eléri ezt a százalékot, figyelmeztetések kerülnek a naplóba, hogy segítsenek a közelgő korlátok monitorozásában.
- `BandwidthTracking__PauseHoursOnLimit`: Az órák száma, amennyire a szinkronizálás szünetel, ha elérjük a napi limitet. Az alapértelmezett érték `24`. Ezen időszak után a limit jelző automatikusan törlődik, és a szinkronizálás folytatódik.
- `BandwidthTracking__TrackUploadBytes`: Követi-e továbbá a feltöltési sávszélességet is (true/false). Az alapértelmezett érték `false`. A legtöbb IMAP szolgáltató csak a letöltést korlátozza, így ez általában nem szükséges.

### 🎯 Kiválasztási beállítások {#selection-settings}
- `Selection__MaxSelectableEmails`: Az e-mailek maximális száma, amely egyszerre kiválasztható.

### 👁️ Nézet beállítások (Adatvédelem és megjelenítés) {#view-settings-privacy-display}

- `View__DefaultToPlainText`: A megrendelő alapértelmezett e-mail nézetmódját szabályozza az adatvédelem és a nyomon követés megelőzése érdekében (true/false). Az alapértelmezett érték `false`.
  - Amikor `true` értékre van állítva: Az e-mailek alapértelmezés szerint plain-text nézetben nyílnak meg, megakadályozva a nyomon követési pixel, külső képek és web beaconok automatikus betöltését. Ez az e-mail nyomon követéséről és az adatvédelemről aggódó felhasználóknak ajánlott.
  - Amikor `false` értékre van állítva: Az e-mailek alapértelmezés szerint HTML nézetben nyílnak meg, megjelenítve a formázott e-mailt képekkel és stílusokkal együtt.
  - A felhasználók az e-mail részleteinek oldalán található gomb segítségével váltogathatnak az HTML és a plain-text nézetek között (csak akkor látható, ha mindkét formátum elérhető).
  - A "Full View" link figyelembe veszi a jelenleg kiválasztott nézetmódot.

- `View__BlockExternalResources`: Megblokálja a külső erőforrásokat (távoli képek, külső CSS, külső szkriptek, webes betűtípusok stb.) az HTML e-mail nézetekben a nyomon követés megelőzése és az adatvédelem javítása érdekében (true/false). Az alapértelmezett érték `false`.
  - Amikor `true` értékre van állítva: A külső erőforrásokat kiszűrjük az HTML e-mailek megjelenítésekor. Csak az inline tartalom és a data URI-k (beleértve a `cid:` hivatkozásokon keresztületi inline csatolmányokat) jelennek meg.
  - Amikor `false` értékre van állítva: Az HTML e-mailek az összes eredeti külső erőforrásukkal együtt jelennek meg.
  - **Fontos**: Ez a beállítás csak az e-mail **megjelenítésére** hatással van. A archivált e-maileket az adatbázisban teljesen változatlanul tároljuk, az összes eredeti tartalommal együtt.
  - A blokkolt erőforrások közé tartozik:
    - Távoli képek (nyomon követési pixel, szervereken tárolt külső képek)
    - Külső CSS stílusíró táblák
    - Külső betűtípusok @font-face keresztül
    - Külső CSS importálások @import keresztül
    - Külső háttérképek
  - Az engedélyezett erőforrások:
    - data: URI-ként beágyazott inline képek
    - cid: URI-kon keresztül hivatkozott inline csatolmányok
    - Inline CSS stílusok és style tagek
  - Ez a beállítás függetlenül működik a `DefaultToPlainText` beállítástól, és additional adatvédelmi réteget biztosít az HTML e-mailek megtekintése során.

### 📊 Dashboard Beállítások {#dashboard-settings}
- `Dashboard__ShowDirectionSplits`: Azt jelzi, hogy a számláló kártyák tartalmazzák-e a bejövő és kimenő részeket, az fiókkártya pedig tartalmazza-e a különböző domainok számát. Az alapértelmezett érték `true`. Ha `false` értékre állítjuk, ezek a számok nem számolódnak ki, hanem egyszerűen megjelenítenek: a számlálók egy sima értéket olvasnak ki, az csatolmányok számlálója pedig leállítja az egyes levelekhez való összekapcsolást, ami az egyetlen lekérdezés, amit ezek a részek tesznek.
- `Dashboard__SelectablePeriods`: Azt jelzi, hogy a dashboard diagramok kínálnak-e fel felbontást, egy időszakot és nyilván\%), hogy mozgatni lehessen azt. Az alapértelmezett érték `true`. Ha `false` értékre állítjuk, a diagramok az utolsó tizenkét hónapot mutatják havi bontásban és az egész archívum küldőit; a diagram végpontja úgy válaszol, mintha a paraméter nem is létezne, és a leghivatalosabb küldési dátumot nem keresi fel.
- `Dashboard__CacheSeconds`: Mennyi ideig tárolják a kiszámított dashboard statisztikákat (összesen a bejövő és kimenő bontással, fiókonkénti számok, a diagram sorozatok, leggyakoribb küldők, legutóbbi e-mailek, adatbázis mérete) a szerver memóriában lévő gyorsítótárában (in-memory cache). Az alapértelmezett érték `60` másodperc. Ha `0` értékre állítjuk, a gyorsítótárazás kikapcsolódik, és a statisztikák mindig újra számolódnak. A felbontás és az időszak minden egyes diagramválasztása külön kerül gyorsítótárazásra, így egy olyan dashboard, amely váltogat a választások között, minden választáshoz egyetlen bejegyzést tart meg. A magasabb értékek csökkentik az adatbázis terhelését nagy környezetekben, de cserébe frissítetlenebb számokat adnak. A szinkronizálási állapot jelzések, a tárolási értékek és a legutóbbi e-mailek listája mindig élőben kerülnek lekérése, és nem befolyásolja őket ez a gyorsítótár.
- `Dashboard__RefreshIntervalMinutes`: Milyen gyakran számolja újra a `DashboardStatsRefreshService` háttérszolgáltatás a költséges dashboard aggregációkat (összesen a bejövő és kimenő bontással, fiókonkénti számok, a fióki domainek száma, a alapértelmezett diagram sorozat a leggyakoribb küldőkkel, adatbázis mérete) a `DashboardStatsCache` adatbázis táblázatba. Több millió e-maillel rendelkező telepítéseknél a dashboard ezeket a készített értékeket olvassa ki a lekérdezési útvonal során az egész archívum aggregálása helyett, ami a ~10 másodperces első betöltést millisekunderre gyorsítja. A diagram végpontja a alapértelmezett választást (egy év folyamán havi bontás, bejövő küldők, a jelenlegi időszak) ugyanabból az oszlopból válaszolja meg, így visszatéréskor az első megjelenítés számaiban látjuk az adatokat; minden egyéb választás a lekérdezéskor számolódik ki, és a fent említett memóriában lévő gyorsítótárban tárolódik. Az alapértelmezett érték `15` perc. Ha `0` értékre állítjuk, a háttérfrissítés kikapcsolódik; ilyenkor a dashboard újra élőben számolja ki a statisztikákat (a fent említett memóriában lévő gyorsítótár továbbra is alkalmazódik). A megjelenített értékek akár a konfigurált intervallummal elmaradhatnak a tényleges archív állapot mögött. Egy olyan sor, amely más `ShowDirectionSplits` vagy `SelectablePeriods` értékekkel készült, mint amik a jelenlegiek, nem kerül felhasználásra; a dashboard élőben számol, amíg a következő frissítés meg nem történik.

### 🔄 Jobs Settings {#jobs-settings}
- `Jobs__RefreshSeconds`: Mennyire gyakran töltődik újra a háttérfolyamatok (background jobs) oldala, amíg egy böngészőfül nyitva tartja azt. Az alapértelmezett érték `30` másodperc. Állítsa `0` értékre az automatikus újratöltés kikapcsolásához, így kézzel frissíthet. Minden újratöltés az összes nyolc munkaforrásból építi újra az oldalt, ezért sok fiókot tartalmazó telepítéseknél a hosszabb intervallum csökkenti a terhelést, amit minden nyitott fül befolyásol.

### 🗃️ Npgsql Beállítások {#npgsql-settings}
- `Npgsql__CommandTimeout`: Az adatbázis parancsovoknak a timeout értéke másodpercekben.

### 📥 Feltöltési beállítások {#upload-settings}
- `Upload__MaxFileSizeGB`: A feltöltések maximális fájlmérete GB-ban.
- `Upload__KeepAliveTimeoutHours`: A feltöltések keep alive timeout értéke órában.
- `Upload__RequestHeadersTimeoutHours`: A request headers timeout értéke órában.

### 📂 Helyi importálási beállítások {#local-import-settings}
- `LocalImport__AllowedPaths__0`, `LocalImport__AllowedPaths__1`, stb.: A helyi könyvtárak fehérlistája, amelyekből a CLI importálási parancsok (`--import-mbox`, `--import-eml`) fájlokat olvashatnak. Minden bejegyzés egy útvonal a konténeren belül. A beimportálásra szánt fájlokat valamelyik ezek közül egy könyvtárba kell csatolnia a Docker volume használatával. Alapértelmezett: `/data/import` (automatikusan `/app/uploads` értékre állítva visszatérési értékeként).
  - Amikor a `docker exec` használata során az importálási parancs futtatásakor a `--file` által megadott fájl elérési útja valamelyik engedélyezett útvonalon belül kell, hogy szerepeljen.
  - Ez a biztonsági intézkedés megakadályozza a tetszőleges fájlrendszer-Hozzáférését a CLI parancsoktól.
  - Különböző import forrásokhoz több útvonal is konfigurálható.
  - Részletes használati útmutatóért lásd a [CLI parancsokat](CLI.md).

### 📬 SMTP Ingest Beállítások {#smtp-ingest-settings}
Az opcionális SMTP listener fogad egy upstream MTA által továbbított leveleket, és azok archiválását a hozzáértett fiókokba végzi. Alapértelmezetten le van engedélyezve, és soha nem küld leveleket. A leképezési szabályokról, a Mailcow journaling folyamatról és a TLS-ről a [SMTP Ingest guide](SmtpIngest.md) tartalmaz információt.
- `SmtpIngest__Enabled`: Engedélyezi a listener használatát (alapértelmezett `false`).
- `SmtpIngest__Endpoints__0__Address`, `SmtpIngest__Endpoints__0__Port`, stb.: Figyelő socketek. Ismételje a blokkot több végpont esetén. Alapértelmezett cím `127.0.0.1`, alapértelmezett port `2525`.
- `SmtpIngest__Endpoints__0__ImplicitTls`: `true` TLS-t vár az első byte-tól kezdve (SMTPS); `false` tanúsítvánnyal STARTTLS-t kínál (alapértelmezett `false`).
- `SmtpIngest__Endpoints__0__CertificatePath`, `SmtpIngest__Endpoints__0__CertificatePassword`: PFX/PKCS#12 tanúsítvány és annak jelszava. Tanúsítvány nélkül a port plain text módú.
- `SmtpIngest__MaxMessageSizeMb`: A legnagyobb elfogadott üzenet MB-ben (alapértelmezett `100`).
- `SmtpIngest__DefaultFolder`: A mappanevő, amely az archivált e-mailhez tartozik (alapértelmezett `INBOX`).
- `SmtpIngest__AcceptUnknownRecipients`: `true` egy nem hozzáértett címzettet fogad el, és a DATA után `250` válaszrésszel eldobja az üzenetet; `false` RCPT szinten utasítja el `550` hibaival (alapértelmezett `true`).
- `SmtpIngest__RequireAuthentication`, `SmtpIngest__Username`, `SmtpIngest__Password`: AUTH igénylés szükséges egyetlen konfigurált hitelesítő adattal (alapértelmezett `false`). Minden végponthoz kell tanúsítvány (`CertificatePath`): `AUTH` csak TLS felett érhető el, és tanúsítvány nélkül minden üzenet `530` hibaalóval utasíthető el. Lásd: [Authentication needs TLS](SmtpIngest.md#authentication-needs-tls).
- `SmtpIngest__DeliveryLogRetentionDays`: Napokban megadott idő, amely után az adatbázis karbantartás során törli a sorokat a szállítási logból (alapértelmezett `30`, `0` megőrzi őket).

### 📄 📄 CSV import beállítások {#csv-import-settings}
- `CsvImport__MaxRows`: Egyetlen tömeges import során feldolgozott CSV sorok (levelebőlányok) maximális száma. Az alapértelmezett érték `5000`. Növelje ezt a értéket nagy telepítések esetén; csökkentse a hatást egyetlen import futtatás database terhelésére.
- `CsvImport__MaxFileSizeBytes`: A feltöltött CSV fájl maximális engedélyezett mérete (байtban). Az alapértelmezett érték `10000000` (10 MB). Szükség esetén módosítsa ezt az értéket a feltöltési limiteihez való igazítás érdekében.
- L see a [Account Import Guide](Account-Import.md) a részletes használati útmutatóért a CSV útján végzett tömeges IMAP fiók importálásához.

### 📤 Audit Export Beállítások {#audit-export-settings}
A naplózási adatok exportálási oldal beállításai (csak admin számára, a Logs oldalról elérhető). Az export egy ZIP csomagot generál a meglévő archívából, amely táblázatos tömegadatokat (INDEX.XML + CSV táblák + DTD) tartalmaz külső audit eszközök számára. A használati részletekért lásd a [Audit Data Export Guide](AuditExport.md) dokumentációt.
- `AuditExport__DataSupplierName`: Az "Data supplier name" űrlapmez défautértéke, amely azonosítja az organizationot az exportált indexfájlban. Alapértelmezett: üres.
- `AuditExport__DataSupplierLocation`: Az "Data supplier location" űrlapmez défautértéke (pl. székhely). Alapértelmezett: üres.
- `AuditExport__Comment`: Az "Comment" űrlapmez défautértéke, amely szabad szövegként kerül bele az exportált indexfájlba. Alapértelmezett: üres.
- `AuditExport__OutputDirectory`: Katalógus, ahová a generált ZIP fájlok kerülnek tárolásra. A relatív útvonalakat az app content root alapján határozzuk meg. Alapértelmezett: `exports/audit`.
- `AuditExport__RetentionDays`: A napok száma, amely után a befejezett export fájljait a napi tisztítás törli. Alapértelmezett: `30`.
- `AuditExport__MaxRangeYears`: Az export időszak kezdete és vége közötti maximum megengedett időtartam. Alapértelmezett: `10`.
- Az űrlapmezeket ezek az alapértelmezett értékek töltik meg előre, de minden exportnál szerkeszthetők.
- Minden export egy kezdő és egy eredmény bejegyzést ír a hozzáférési naplóba (típus: "Audit Data Export"), így a történet revision-safe módon megőrzi, bármilyen DB schema változás nélkül.

### 🔒 Törlési politika beállítások {#deletion-policy-settings}

- `DeletionPolicy__DeletionAllowed`: Meghatározza, hogy a megőrzött e-mailek manuális törlése engedélyezett-e (true/false). Az alapértelmezett érték `true`. Ha `false` értékre van állítva:
  - Minden megőrzött e-mail le van zárva (`IsLocked = true`) az indításkor a database compliance trigger segítségével, megakadályozva a módosítást vagy törlést a database szintjén.
  - A manuális törlés (egyedi és tömeges) blokkolva van az alkalmazás szintjén egy hibaüzenettel.
  - Az oszlop alapértelmezett értékét úgy módosítja, hogy az új importált e-mailek is le legyenek zárva.
  - A jelenlegi politika állapota minden indításkor a bejegyzés a AccessLogs táblába kerül (a Logs oldalon a "Deletion Policy" bejegyzésekként látható) az auditálhatóság érdekében.
  - A helyi megőrzési törlés mentesül: azokat az e-maileket, amelyek egy konfigurált megőrzési időszacon belől vesznek csúcsot, továbbra is törlik (a törlés előtt közvetlenül a megőrzési folyamaton belül lecsórázzák őket).
- `DeletionPolicy__MaxBulkDeleteEmails`: A felső határ egy szűrőalapú tömeges törléshez (*Delete all matches*). Az alapértelmezett érték `100000`. Egy olyan szűrőt, amely több e-maillel megegyezik, elutasítanak egy üzenettel, amely kéri a szűkítését; a folyamat soha nem vágja le csendben a listát. Az a megőrzési politika által lezárt e-maileket kihagyják és jelentik a folyamat állapotában, nem csárázzák fel őket. A folyamat újra ellenőrzi ezt a limitet és a `DeletionPolicy__DeletionAllowed` értékét az induláskor, így egy politikai változás előtt sorba állt folyamat leáll instead of futással a régi beállítással.
- `DeletionPolicy__RequireReason`: Amikor `true`, minden manuális e-mail törlés (egyedi törlés, kiválasztott törlése, minden egyező törlése) egy nem üres, maximum 500 karakteres indoklást igényel. A törölt indoklás a törléshez tartozó hozzáférinyilvántartási bejegyzésben tárolódik (`AccessLogs.DeletionReason`), amely a Logs oldalon jelenik meg és a admin REST API visszatér. Az alapértelmezett érték `false`, amely változatlanul tartja a meglévő törlési folyamatot.
- **變 (Immutability) védelem:** Amikor `IsLocked = true`, a database compliance trigger (`prevent_locked_email_changes`) blokkol MINDEN módosítást az e-mail soron — minden oszlop védett, nem csak egy fix mezylist. Az egyetlen mentesített oszlop a `IsLocked` maga (hogy a megőrzési törléshez és az indítási politika alkalmazásához szükséges feloldás lehetővé váljon), valamint a `FolderName` (hogy az IMAP szinkronizáció frissíthesse a mappát, ha egy e-mail szerver oldali mozgatása történik). A védelem oszlopfüggenséget nem ismer (JSONB alapú összehasonlítás) és automatikusan lefedi a jövőbeni schéma bővítéseket.

### 🕐 Időzóna beállítások {#timezone-settings}
- `TimeZone__DisplayTimeZoneId`: Az időzóna, amelyet az e-mailek időbélyegzőinek megjelenítéséhez használnak a felületen. IANA időzóna azonosítókat használ (pl. "Europe/Berlin", "Asia/Tokyo"). Az alapértelmezett érték az "Etc/UCT" a hátt兼容 (backward compatibility) érdekében. Az e-mailek importálásakor az időbélyegzőket erre az időzónára konvertálják a megjelenítés érdekében.

### 🎉 ReleaseNotes Beállítások (Verziófrissítési Splash Screen) {#releasenotes-settings-version-update-splash-screen}
- `ReleaseNotes__AppVersion`: Az a verzió-szöveg, amelyet ez az példány jelent. Ezt a GitHub release tagekkel hasonlítjuk össze, hogy eldönthessük, létezik-e újabb kiadás. Ha üres, a changelog a fordított assembly verzióra tér vissza, és a frissítési jelzés kikapcsolva marad.
- `ReleaseNotes__Enabled`: A verziófrissítési splash screen engedélyezése vagy tiltása (true/false). Az alapért값 `true`. Ha engedélyezve van, az adminisztrátorok egy egyszeri changelog modalt fognak látni az alkalmazás frissítése után, amely a jelenlegi verzióhoz tartozó GitHub Releases-ből lekorengő verziójegyzéket mutatja. Minden adminisztrátor elvetítheti a modalt, és ez csak egy új verzió esetén jelen meg is újra. Állítsa `false` értékre a funkció teljes kikapcsolásához, beleértve a frissítési jelzést is.
- `ReleaseNotes__UpdateHintEnabled`: Mutasson az adminisztrátoroknak egy kis toast üzenetet a jobb alsó sarokban, amikor a GitHub újabb stabil kiadást tesz közzé, mint a telepített verzió (true/false). Alapértelmezett: `true`. A toast linkeli a kiadáshoz, és a böngészőben verziónként egyszer jelenik meg. A tervezetek (drafts) és előzetes kiadások (prereleases) figyelmen kívül maradnak. `ReleaseNotes__AppVersion` szükséges; nélküle nincs frissítési jelzés.
- `ReleaseNotes__UpdateCheckIntervalHours`: Mennyi gyakرتen frissüljön a GitHub kiadási lista, órában megadva. Alapértelmezett: `6`. A rövidebb intervallum miatt egy folyamatban futó példánynál hamarabb láthatóvá válik az új kiadás, a hosszabb pedig csökkenti a GitHub API hívások számát. Minimum: `1`.
- `ReleaseNotes__RequestTimeoutSeconds`: Egy GitHub API kéreknél megadott timeout, másodpercekben. Alapértelmezett: `10`. Ha lejár az idő, a changelog és a frissítési jelzés kikapcsolva marad az adott kísérletnél, ahelyett, hogy nyitva tartaná a kérést; a következő ellenőrzés újra próbálkozik.

### 🔧 Adatbázis karbantartási beállítások {#database-maintenance-settings}
- `DatabaseMaintenance__Enabled`: Az automatikus napi adatbázis karbantartás engedélyezése vagy kikapcsolása (true/false). Az alapért값 `false`. Ha engedélyezve van, a rendszer automatikusan futtat VACUUM ANALYZE műveleteket az adatbázis teljesítményének optimalizálása és a felesleges adatok (bloat) elkerülése érdekében. További részletekért lásd a [Database Maintenance Guide](DatabaseMaintenance.md) dokumentációt.
- `DatabaseMaintenance__DailyExecutionTime`: Az az időpont a nap folyamatában, amikor az adatbázis karbantartásnak futnia kell, 24 órás formátumban (HH:mm). Az alapért값 `02:00`. Válasszon egy olyan időpontot, amikor alacsony a rendszer aktivitása.
- `DatabaseMaintenance__TimeoutMinutes`: A karbantartási műveletekhez megengedett maximális idő percnél kifejezve. Az alapért값 `30`. Növelje ezt az értéket nagyobb adatbázusok esetén.

### 🧬 Csatolék Duplikáció Beállításai {#attachment-deduplication-settings}
A csatolék duplikáció minden egyedi csatolékot csak egyszer tárol (SHA-256 alapú tartalom-címzés alapján), és ez egy **alapvető funkció, amely mindig engedélyezve van** – szándékoasan nincs rajta be/ki kapcsoló. Csak az alábbi batch/ütemezési paramétereket lehet finomhangolni. A részletes információkért lásd a [Csatolék Duplikáció Útmutatót](AttachmentDeduplication.md).

- `AttachmentDeduplication__BatchSize`: Az egyetlen hátterezett adatátvitel során tranzakciónként átvitt meglévő csatolékok száma. Az alapértelmezett érték `200`. A nagyobb értékek gyorsabb átvitelt biztosítanak, de nagyobb memóriát és adatbázis-terhelést igényelnek batch alapján.
- `AttachmentDeduplication__DelayBetweenBatchesMs`: Opcionális szünet (millisekundumban) az átviteli batch-ek között a forgalmas rendszereken tapasztalt adatbázis-terhelés szabályozására. Az alapértelmezett érték `0` (nincs szünet).
- `AttachmentDeduplication__StartupDelaySeconds`: Késleltetés (másodpercekben) az alkalmazás elindulása után, mielőtt a háttérben futó átvitel megkezdődne, hogy a schéma-átalakítás befejelezésének legyen ideje. Az alapértelmezett érték `20`.
- `AttachmentDeduplication__OrphanCleanupIntervalHours`: Az állandó gyűjtőmunkás (garbage collection) intervalla (órákban), amely eltávolítja azokat a csatolék tartalmakat, amelyekre már nincs hivatkozás semmelyik e-mailből. Az alapértelmezett érték `12`. Ez függetlenül fut `DatabaseMaintenance__Enabled` értéktől.
- `AttachmentDeduplication__CommandTimeoutSeconds`: Az adatbázis-parancs lejárati ideje (másodpercekben) a batch műveletekhez (INSERT SHA-256 hashírással és UPDATE). Az alapértelmezett érték `300` (5 perc). Növelje ezt az értéket nagyon nagy adatbázok vagy csatolékok esetén, vagy csökkentse, ha gyorsabb hibaérzékelést szeretne. Ha egy batch továbbra is lejár, a szolgáltatás automatikusan megpróbálja újra a batch méretének felével.

### 💾 Fiók tárolási beállítások {#account-storage-settings}
A fiók alanyi tárolási megjelenítése a Dashboard "Account Overview" táblázatban és a MailAccounts "Show All" táblázatban minden egyes fiók adatbázis-tárolási használatát mutatja (összes e-mail mező + csatolások). Egy autark háttérszolgáltatás (`AccountStorageRefreshService`) összeadja a PostgreSQL `pg_column_size` értékeit oszloponként (minden e-mail mezőjét lefedve anélkül, hogy az e-mail szövegeket olvasna), majd elmenti azokat a `AccountStorageCache` táblázatban. Ez a szolgáltatás függetlenül fut a `DatabaseMaintenance__Enabled`-tól.

- `AccountStorage__Enabled`: A tárolási frissítő szolgáltatás engedélyezése vagy kikapcsolása (true/false). Az alapértelmezett érték `true`. Ha engedélyezve van, a szolgáltatás indításkor lefoglalható backfill folyamatot végez a függő chờó fiókokon (`AccountStorageBackfillState` segítségével hibatűrő), majd ezután napi teljes frissítést. Ha kikapcsolva van, a tárolási értékek csak akkor frissülnek, ha e-mailek szinkronizálódnak, importálódnak vagy törlődnek, de a megjelenített értékek idővel elavulhatnak.
- `AccountStorage__DailyExecutionTime`: A napi teljes frissítés időpontja (24 órás `HH:mm` formátum). Az alapértelmezett érték `02:30`. Válasszon egy olyan időpontot, amikor a rendszer aktivitása alacsony.
- `AccountStorage__BackfillDelayMs`: Késleltetés (millisekundumban) a fiókok között az indítási elsődleges backfill során. Az alapértelmezett érték `5000`. Az alacsonyabb értékek felgyorsítják a backfill folyamatot, de növelik az adatbázis terhelését; nagyon nagy archívumok esetén emelje ezt az értéket, hogy elkerülje az adatbázis túlterhelését.
- `AccountStorage__RefreshBatchDelayMs`: Késleltetés (millisekundumban) a fiókok között a napi teljes frissítés során. Az alapértelmezett érték `1000`. Az alacsonyabb értékek felgyorsítják a frissítést, de növelik az adatbázis terhelését; nagyon nagy archívumok esetén emelje ezt az értéket.
- `AccountStorage__CommandTimeoutSeconds`: Adatbázis parancs timeout (másodpercekben) a fiók alanyi tárolási számításához (`pg_column_size` egy fiók összes során). Az alapértelmezett érték `300` (5 perc). A számítás minden e-mail sort olvas, beleértve a TOAST adatokat is, ami nagyon nagy archívumok esetén (250k+ e-mail) több mint egy percet is igénybe vehethet; a korábbi 30 másodperces Npgsql alapértelmezett érték miatt a frissítés némahibával omlott össze, és a dashboard elavult értékeket mutatott. Emelje ezt az értéket, ha a számítás még mindig timeout-ot idéz az Ön archívumánál.

> 💡 **Megjegyzés**: A tárolási értékek azonnal frissülnek minden e-mail szinkronizálás, importálás vagy megőrzési (retention) törlés után, így a megjelenített értékek az napi frissítés nélkül is naprakész maradnak. A napi frissítés egy biztonsági háló, amely az extrém eseteket (pl. közvetlen adatbázis-módosítások) kezeli.

### 📝 Naplózási beállítások {#logging-settings}
- `Logging__LogLevel__Default`: Az alkalmazás alapértelmezett naplózási szintje. A rendelkezésre álló szintek: `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical`, `None`. Az alapértelmezett érték: `Information`.
- `Logging__LogLevel__Microsoft_AspNetCore`: A naplózási szint az ASP.NET Core framework üzenetekhez. Alapértelmezett: `Warning`.
- `Logging__LogLevel__Microsoft_EntityFrameworkCore_Database_Command`: A naplózási szint az Entity Framework adatbázis parancsokhoz. Alapértelmezett: `Warning`.

### 🛡️ Biztonsági beállítások {#security-settings}

- `AllowedHosts`: A host nevek pontosvesszővel elválasztott listája, amelyeket az alkalmazás szolgáltatni jogosult. Ez segít megelőzni az HTTP Host header támadásokat. Példa: `AllowedHosts=mailarchiver.example.com;www.mailarchiver.example.com`. **Fontos**: Ne használjon `*`-t term produksiós környezetben, mivel az kikapcsolja a host header validációt.

#### 🔐 Hitelesítő adatok titkosítása tároláskor (At Rest) {#credential-encryption-at-rest}
A mail fiók hitelesítő adatai (IMAP jelszó, M365 client secret és MSA OAuth tokenek) az adatbázisban titkosítva tárolhatók. A titkosítási kulcs az adatbázis **kivül** marad (környezeti változó / Docker secret), így az adatbázis mentés (dump) önmagában sem elég a hitelesítő adatok kiolvasásához.

- `Security__CredentialEncryptionKey`: Base64 kódolt 256 bites (32 byte) kulcs (key encryption key). Generáljon egyet a következővel:
  ```bash
  openssl rand -base64 32
  ```
  A değeri beállítása környezeti változóként (ajánlott: `Security__CredentialEncryptionKey` a compose fájlban vagy a konténer környezetében). Az alkalmazás nem támogatja a `_FILE` stílusú Docker secretet — ha Docker secretet használ, mountálja azt, és töltse be a tartalmát a környezeti változóba az entrypoint során. Soha ne committeleyin kulcsot a `appsettings.json`-ba. Amikor egy kulcs konfigurálva van, a hitelesítő adatok íráskor titkosítva vannak, és egy háttérszolgáltatás egyszeri feladatként a meglévő plain text hitelesítő adatokat is titkosítja.
- `Security__EncryptAccountCredentials`: Az új/frissített hitelesítő értékek titkosításának engedélyezése vagy tiltása (true/false). Az alapértelmezett érték `true`. Ha nincs konfigurálva kulcs, a hitelesítő adatok plain text formában tárolódnak, és a folyamat megindításakor figyelmeztetés kerül a logokban — a meglévő telepítések nem érintettek, amíg meg nem jelenik egy kulcs.
- `Security__CredentialEncryptionBackfill`: Arról, hogy a háttérszolgáltatás a folyamat megindításakor titkosítsa-e a meglévő plain text hitelesítő adatokat (true/false). Az alapértelmezett érték `true`. Ha nincs konfigurált kulcs, a művelet semmi nem csinál.
- `Security__CredentialEncryptionKeyPrevious`: Opcionális korábbi kulcs, amely csak az vele titkosított értékek feltolásához szolgál (kulcscserekendezélyezéshez/key rotation). Az új értékek mindig `Security__CredentialEncryptionKey` segítségével kerülnek titkosításra.

  > ⚠️ **Kulcscsere (Key rotation)**: a csere után tartsa konfigurálva a `Security__CredentialEncryptionKeyPrevious`-at **amíg minden hitelesítő adat újrátírásra nem kerül** (például a fiók szerkesztése vagy egy automatikus OAuth token frissítés által) — a régi kulccsal titkosított meglévő értékek *nem* kerülnek automatikusan új kulccsal titkosításra. Amint eltávolítja a korábbi kulcsot, minden olyan hitelesítő adat, amely még ezzel van titkosítva, olvashatatlanná válik, és újra kell 되어 megadni. Amíg konfigurálva van, olyan biztonságosan kell kezelni, mint a jelenlegi kulcsot.

> ⚠️ **Tartsa biztonságban a kulcsot**: A kulcs nélkül a titkosított hitelesítő adatok nem állíthatók vissza, és újra kell őket adni. Készítsen mentést a kulcsról az adatbázis mentéseivel együtt (de különállóan)!
>
> 💡 **Meglévő telepítések**: Frissítsen biztonságosan — amíg nincs beállítva `Security__CredentialEncryptionKey`, semmi sem változik. Csak akkor állítsa be a kulcsot, amikor készen áll; a meglévő plain text hitelesítő adatok olvashatóak maradnak, és a háttérben titkosításra kerülnek.

### 🔐 OIDC Konfiguráció {#oidc-configuration}

Az OpenID Connect hitelesítés részletes beállítási útmutatárohoz tekintse meg az [OIDC Implementation Guide](OIDC_Implementation.md) dokumentációt.

#### Alapvető OIDC Beállítások {#basic-oidc-settings}
- `OAuth__Enabled`: Az OIDC hitelesítés engedélyezése vagy letiltása (true/false)
- `OAuth__Authority`: Az OpenID Connect authority URL (pl. https://sts.windows.net/{TENANT-ID}/ az Azure AD esetén)
- `OAuth__ClientId`: Az identitásmező szolgáltató által kiosztott client ID
- `OAuth__ClientSecret`: Az identitásmező szolgáltató által kiosztott client secret
- `OAuth__DisplayName`: Opcionális megjelenítési név, amely az OIDC bejelentkezési gombon és az automatikus átirányítási oldalon jelenik meg (pl. `PocketID SSO`). Ha elhagyja, az általános "Login with OAuth" felirat kerül alkalmazásra.
- `OAuth__ClientScopes__0`: Az első kért scope az identitásmező szolgáltatótól (openid)
- `OAuth__ClientScopes__1`: A második kért scope az identitásmező szolgáltatótól (profile)
- `OAuth__ClientScopes__2`: A harmadik kért scope az identitásmező szolgáltatótól (email)
- `OAuth__ResponseMode`: Az autorizációs kérés opcionális response mode típusa (`query`, `fragment` vagy `form_post`). Az alapértelmezett érték `form_post`, az ASP.NET Core alapértelmezett beállítása. Állítsa `query` értékre olyan szolgáltatók esetén, amelyek nem támogatják a `form_post`-ot, mint például a Synology SSO Server. Lásd: [Provider Compatibility](OIDC_Implementation.md#provider-compatibility).
- `OAuth__AutoApproveUsers`: Az új OIDC felhasználók automatikus jóváhagyása manuális adminisztrátori jóváhagyás nélkül (true/false). Az alapértelmezett érték `false`.

#### Felhasználói Provisioning Beállítások {#user-provisioning-settings}
- `OAuth__AutoApproveUsers`: Az új OIDC felhasználók automatikus jóváhagyása manuális adminisztrátori jóváhagyás nélkül (true/false). Az alapértelmezett érték `false`. Ha engedélyezve van, az OIDC szolgáltatón keresztül hitelesített felhasználók azonnal aktiválódnak, és hozzáférhetnek az alkalmazáshoz. Ha letiltva van (alapértelmezett), az új OIDC felhasználók inaktív állapotban kerülnek létrevetésre, és adminisztrátori manuális aktiválást igényelnek. Részletes információkért lásd: [Auto-Approve OIDC Users](OIDC_Implementation.md#auto-approve-oidc-users).
- `OAuth__AdminEmails__0`, `OAuth__AdminEmails__1`, stb.: E-mail címek, amelyek automatikusan adminisztrátorként kerülnek létrevetésre (provisioning). Azok a felhasználók, akik ezekkel az e-mail címekkel rendelkeznek, az első OAuth bejelentkezéskor aktív adminisztrátorként kerülnek létrevetésre, megkerülve a normál jóváhagyási folyamatot. Az e-mail címek összehasonlítása nem érzékeny a kis- és nagybetűre.

#### Jelszó nélküli Bejelentkezési Beállítások {#passwordless-login-settings}
- `OAuth__DisablePasswordLogin`: A felhasználónév/jelszó bejelentkezés letiltása (true/false). Az alapértelmezett érték `false`. Ha engedélyezve van, a jelszó űrlap elrejtésre kerül, **és** a szerver minden jelszó POST kérést elutasít, így csak az OAuth bejelentkezés áll rendelkezésre. `OAuth__Enabled=true` szükséges hozzá. Ha az OAuth letiltva van, ez a beállítás nem gyakorol hatást.
- `OAuth__AutoRedirect`: A felhasználók automatikus átirányítása az OAuth szolgáltatóhoz (true/false). Az alapértelmezett érték `false`. Ehhez szükséges, hogy a `OAuth__DisablePasswordLogin` értéke `true` legyen. A felhasználók egy rövid betöltési képernyőt fognak látni az átirányítás előtt.

#### Példa: Teljes OIDC-First Konfiguráció {#example-full-oidc-first-configuration}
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

## 🔐 Kestrel HTTPS konfiguráció (Opcionális) {#kestrel-https-configuration-optional}

Bár az alkalmazáshoz HTTPS-sel ellátott reverse proxy útján valóHozzáférés a cél, konfigurálhatja a Kestrel web szervert SSL/TLS tanúsítványok használatára is. Ez végső-végig titkosítást biztosít a reverse proxy és az alkalmazás konténer között.

### Konfigurációs lépések {#configuration-steps}

1. **Generáljon vagy szerezzen be egy SSL tanúsítványt** PFX formátumban (pl. `localhost.pfx`)

2. **Adja hozzá az alábbi környezeti változókat** a `docker-compose.yml` fájljához a `mailarchive-app` szolgáltatáshoz:

```yaml
environment:
  # Kestrel HTTPS Settings
  - Kestrel__Endpoints__Http__Url=http://0.0.0.0:5000
  - Kestrel__Endpoints__Https__Url=https://0.0.0.0:5001
  - Kestrel__Endpoints__Https__Certificate__Path=/https/localhost.pfx
  - Kestrel__Endpoints__Https__Certificate__Password=MyPassword
```

3. **Frissítse a porttérképezést** a `mailarchive-app` szolgáltatásban:

```yaml
ports:
  - "5000:5000"
  - "5001:5001"  # HTTPS port
```

4. **Adjon hozzá egy volume mappinget** a tanúsítványhoz:

```yaml
volumes:
  - ./data-protection-keys:/app/DataProtection-Keys
  - ./certs:/https  # Certificate directory
```

5. **Helyezze el a tanúsítvány fájlját** (pl. `localhost.pfx`) a gazdagép rendszerén a `./certs` könyvtárban.

### Környezeti változók magyarázata {#environment-variable-explanations}

- `Kestrel__Endpoints__Http__Url`: HTTP végpont URL (alapértelmezett: http://0.0.0.0:5000)
- `Kestrel__Endpoints__Https__Url`: HTTPS végpont URL (alapértelmezett: https://0.0.0.0:5001)
- `Kestrel__Endpoints__Https__Certificate__Path`: A PFX tanúsítvány fájl elérési útja a konténeren belül
- `Kestrel__Endpoints__Https__Certificate__Password`: Jelszó a PFX tanúsítvány fájljához

> 💡 **Megjegyzés**: Ez a konfiguráció opcionális. Ha HTTPS-sel ellátott reverse proxyt használ (ajánlott), akkor a reverse proxy és az alkalmazás közötti kommunikáció HTTP maradhat. Azonban érzékeny környezetben a maximális biztonság érdekében érdemes lehet a Kestrelen is engedélyezni a HTTPS-t az egész kommunikációs útvonal titkosítása érdekében.

## 🔑 Titkosítás kezelése a term production környezetben {#secrets-management-for-production}

A szenzitív adatok, például az adatbázis jelszavak, adminisztrátori hitelesítési adatok és az OAuth client secretok közvetlen hardkodása a `docker-compose.yml` fájlba biztonsági kockázatot jelent, különösen, ha a fájlt a verziókezelőbe (version control) beküldik. A javasolt megközelítés ezek az értékek externalizálása egy `.env` fájlba, amelyet a Docker Compose automatikusan betölt.

### 📄 A `.env` fájl {#the-env-file}

Hozzon létre egy `.env` fájlt ugyanabban a mappában, ahol a `docker-compose.yml` található, a következő tartalommal:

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

**Fontos**: A Docker Compose automatikusan olvassa be a `.env` fájlt ugyanabból a mappából — nem kell manuálisan hivatkozni rá. A `.env` fájlban definiált összes változó elérhető a `docker-compose.yml` fájlban a `${VARIABLE_NAME}` szintaxis segítségével.

### 🐳 Adaptált `docker-compose.yml` {#adapted-docker-composeyml}

A telepítési lépésekben szereplő `docker-compose.yml`-at úgy kell módosítani, hogy a hardkodált titkok helyett helyőrzőket (placeholders) használjon:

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

### 📋 `.env.example` sablon adminisztrátorok számára {#envexample-template-for-administrators}

Hozzon létre egy `.env.example` fájlt a tárhelyén (repository), amely sablonként szolgál más adminisztrátorok számára. Ez tartalmaz helyőrző értékeket és dokumentációt, de **nem tartalmaz valódi titkos adatokat**:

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

- **Használja a `.env.example`-et sablonként**
- **Állítson be szigorú fájlengedélyeket** — Korlátozza a hozzáférést a `.env` fájlhoz:
  ```bash
  chmod 600 .env
  ```
- **Használjon erős jelszavakat** — Generáljon hosszú, véletlenszerű jelszavakat (legalább 16 karakterrel), betűk, számok és speciális karakterek keverékével.
- **Korlátozza a `.env` fájlhoz való hozzáférést** — Csak a Docker Compose-t futtató felhasználónak should legyen olvasási jogosultsága a `.env` fájlhoz.

## 🔒 Biztonsági megjegyzések {#security-notes}

- Használjon erős jelszavakat és változtassa meg a gyári hitelesítő adatokat. A jelszavak legalább 12 karakter hosszúak powin be a kisbetűk, nagybetűk, számok és speciális karakterek keverékét tartalmazóak. Kerülje a gyakori szavak vagy könnyen leleplezhető információk használatát.
- Termelésben fontos HTTPS implementálása egy reverse proxy segítségével
- A PostgreSQL adatbázis rendszeres mentése javasolt. A részletes mentési és visszaállítási folyamatokért lásd a [Backup and Restore Guide](BackupRestore.md) dokumentációt.
