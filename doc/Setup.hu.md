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

3. Szerkesztse a database konfigurációt a `docker-compose.yml` fájlban, és állítson be biztonságos jelszót a `POSTGRES_PASSWORD` változóban és a `ConnectionString` területen.

4. Ha hitelesítést szeretne használni (ami erősen ajánlott), határozzon meg egy `Authentication__Username` és `Authentication__Password` értéket, amelyet az admin felhasználó használ.

5. A `TimeZone__DisplayTimeZoneId` környezeti változót az Ön által preferált időzónára állítsa be (alapértelmezett: "Etc/UCT"). Bármilyen IANA időzóna azonosítót használhat (pl. "Europe/Berlin", "Asia/Tokyo").

6. Opcionálisan konfigurálhatja a `Logging__LogLevel` környezeti változókat az alkalmazás naplózási részletességének szabályozására. Tekintsen a további lehetőségekre az alábbi Logging Settings szakaszra.

7. Konfiguráljon egy választott reverse proxy-t https és hitelesítés használatával az alkalmazáshoz való hozzáférés biztonságosítására.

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
   - Navigáljon az "Email Accounts" szekcióba
   - Kattintson a "New Account" gombra
   - Adja meg a szerver adatait és a hitelesítő adatokat
   - Mentés és az archiválás megkezdése!
   - Ha szeretné, hozzon létre más felhasználókat, és rendeljen hozzájuk fiókokat.

## 📚 Környezeti változó magyarázatok {#environment-variable-explanations}

### 🗄️ Adatbázis-kapcsolat {#database-connection}
- `ConnectionStrings__DefaultConnection`: A PostgreSQL adatbázishoz való csatlakozási karakterlánc. Szükség szerint módosítsa a `Host`, `Database`, `Username` és `Password` értékeket.

### 🔐 Hitelesítési beállítások {#authentication-settings}

- `Authentication__Username`: Az admin fiók felhasználóneve.
- `Authentication__Password`: Az admin fiók jelszava.
- `Authentication__SessionTimeoutMinutes`: A munkamenet lejárati ideje perces egységben. Ez a nem tartós (non-persistent) bejelentkezési sütire vonatkozik; azok a felhasználók, akik bepipálják az **Remember Me** lehetőséget a bejelentkezési űrlapon, helyette egy fix 7 napig érvényes tartós sütit kapnak. Lásd: [User Management → Remember Me](UserManagement.md#staying-signed-in-the-remember-me-checkbox).
- `Authentication__CookieName`: A hitelesítési süti neve.
- `Authentication__CookieSameSite`: A hitelesítési, munkamenet (session) és CSRF védelem sütikének SameSite attribútumának konfigurálása. Érvényes értékek:
  - `Strict` (alapértelmezett): Maximális biztonság. A sütiket csak ugyanazon a webhelyen (same-site) történő kérésekkel küldik el. Ez problémákat okozhat, ha külső linkekről navigálnak az alkalmazáshoz (pl. egy másik weboldalról kattintanak egy linkre), mivel a meglévő munkamenet nem lesz felismerhető.
  - `Lax`: Javasolt reverse proxy használata esetén. A sütiket a legfelső szintű navigációk (top-level navigations) és ugyanazon a webhelyen történő kérések során küldik el, lehetővé téve a felhasználók számára, hogy külső linkeken keresztül is elérjék az alkalmazást a POST kérések CSRF védelmének megőrzése mellett.
  - `None`: A sütiket minden kérésrel küldik el. HTTPS-t és a `Secure` attribútumot igényel. Csak akkor használja, ha specifikus webhelyen keresztüli (cross-site) követelményei vannak, és érti a biztonsági következményeket.

### 🔌 REST API Beállítások {#rest-api-settings}
Az opcionális, csak olvasható REST API alapértelmezetten **letiltva van**. A teljes referenciához tekintse meg a [REST API útmutatót](API.md).
- `Api__Enabled`: A csak olvasható REST API mesterkapcsolója (alapértelmezett `false`). Ha `false`, az összes `/api/*` útvonal `404` értéket ad vissza.
- `Api__AllowAttachmentDownloads`: Engedélyezi a csatolmányбайt (attachment bytes) letöltését az API keresztül (alapértelmezett `true`). Ha `false`, a csatolmány végpont `403` értéket ad vissza.
- `Api__AllowMessageDownloads`: Engedélyezi a teljes üzenetek letöltését az API keresztül, mind az újránépített `/eml`, mind az eredeti `/raw` formátumban (alapértelmezett `true`). Ha `false`, mindkét végpont `403` értéket ad vissza. Egy teljes üzenet magával viszi a csatolmányait, ezért **mind** ez a kapcsoló, mind a `Api__AllowAttachmentDownloads` kapcsolónak `true` állapotban kell lennie; bármelyik kikapcsolása mindkét végpontot letiltja.
- `Api__EnableSwaggerUi`: A Swagger UI elérhető a `/apidocs` oldalon, az OpenAPI dokumentum pedig a `/apidocs/spec/v1.json` oldalon (alapértelmezett `true`). Mindkettőhez bejelentkezett böngészőutas munkamenetre van szükség.
- `Api__DefaultPageSize`: Az alapértelmezett oldal mérete a listázó végpontokhoz, ha nincs megadva (alapértelmezett `20`).
- `Api__MaxPageSize`: A maximális engedélyezett oldal mérete; a nagyobb kéréseket korlátozzuk (alapértelmezett `100`).
- `Api__RateLimitPerMinute`: Fix ablakos kéresek költségvetése (request budget) API kulcsonként percenként (alapértelmezett `120`).

### 🤖 MCP szerver beállítások {#mcp-server-settings}
Az opcionális MCP (Model Context Protocol) szerver ugyanazt az olvasható levél-Hozzáférési lehetőséget biztosítja az AI ügynökök számára a Streamable HTTP transzpor travésán, mint a REST API. Ez **alapértelmezés szerint le van engedélyezve**. A teljes útmutatóért lásd az [MCP guide](MCP.md) dokumentációt. Az MCP ugyanazokat az API kulcsokat használja, mint a REST API (`ma_...` bearer tokenek), és ugyanazt az felhasználónkénti fiók-Hozzáférési korlátozást alkalmazza.
- `Mcp__Enabled`: A MCP szerver fő kapcsolója (alapértelmezett `false`). Ha `false`, akkor a `/mcp` végpont `404` értéket ad vissza.
- `Mcp__AllowAttachmentDownloads`: Engedélyezi, hogy a `get_attachment` eszköz csatolt fájlok bytes adatokat adjon vissza (alapértelmezett `true`). Ha `false`, az eszköz hibát ad vissza.
- `Mcp__DefaultPageSize`: Az `search_emails` által használt alapértelmezett oldalméret, ha a hívó elhagyja a `pageSize` paramétert (alapértelmezett `20`).
- `Mcp__MaxResults`: A `search_emails` oldalméret felső határa; a nagyobb értékek korlátozásra kerülnek (alapértelmezett `100`).
- `Mcp__MaxAttachmentBytes`: A maximális csatolt fájl mérete (byte-okban), amelyet a `get_attachment` eszköz inline base64 formátumban ad vissza; a nagyobb csatolt fájlokat elutasítja (alapértelmezett `10000000` ≈ 10 MB).
- `Mcp__AllowMessageDownloads`: Engedélyezi a `get_email_eml` és a `get_email_raw` eszközök számára a teljes üzenetek visszatérését (alapértelmezett `true`). Ha `false`, az eszközök hibát adnak vissza. Egy teljes üzenet tartalmazza a csatolt fájljait is, ezért **mind** ez a kapcsoló, **mind** az `Mcp__AllowAttachmentDownloads` kapcsolónak `true` állapotban kell lennie; bármelyik kikapcsolása mindkét eszközt le shuts.
- `Mcp__MaxMessageBytes`: A maximális üzenetméret (byte-okban), amelyet a `get_email_eml` és a `get_email_raw` eszköz inline ad vissza; a nagyobb üzenetek visszatérítése elutasított (alapértelmezett `10000000` ≈ 10 MB).
- `Mcp__RateLimitPerMinute`: Fix ablakos kérést budzsét API kulcsonként percenként (alapértelmezett `120`).

### 📨 MailSync Beállítások {#mailsync-settings}
- `MailSync__IntervalMinutes`: Az e-mailek szinkronizálásának perces intervalla. Ez a globális alapértelmezett; minden fiók egyenként felülírhatja azt a Create/Edit oldalon (hagyja üresen a használatához).
- `MailSync__FullSyncIntervalHours`: Opcionális globális alapértelmezett az automatikus teljes újraszinkronizálásokhoz, órában kifejezve. Ha nincs beállítva (az alapértelmezett), nem fut automatikus teljes szinkronization, hacsak nincs beállítva egy fiókra vonatkozó `FullSyncIntervalHours` érték a Create/Edit oldalon. A fiókonkénti értékek felülírják ezt a globális alapértelmezettet.
- `MailSync__TimeoutMinutes`: Fiókonkénti szinkron leállási idő (timeout) perces egységben. Egy szinkron, amely tovább fut, mint amennyit engedélyezett, megáll a következő üzenet határonál, megőrzi a checkpointjeit, és folytatja a következő futtatáskor; a feladatot `Timed Out` jelzi, és a `LastSync` nem halad előre. Csak időzített szinkronokra vonatkozik; a felületről indított szinkron (manuális szinkron vagy teljes újraszinkronizálás) timeout nélkül fut. A `0` (az alapértelmezett) vagy bármilyen nem pozitív érték azt jelenti, hogy nincs timeout. Frissítés előtt ellenőrizze az értéket, ha nagy postafiókokat szinkronizál. Lásd: [Synchronization.md](Synchronization.md#-stopping-a-sync-early).
- `MailSync__ConnectionTimeoutSeconds`: Az IMAP kapcsolatoknak megfelelő csatlakozási timeout másodpercekben.
- `MailSync__CommandTimeoutSeconds`: Az IMAP parancsoknak megfelelő parancscsoport-timeout másodpercekben.
- `MailSync__AlwaysForceFullSync`: Azzal, hogy mindig kényszerített teljes szinkron történjen-e (true/false).
- `MailSync__IgnoreSelfSignedCert`: Azzal, hogy figyeljen-e el az önmagában aláírt tanúsítványokat (true/false).
- `MailSync__MaxConcurrentSyncs`: Hány fiók szinkronizálása futhat egyszerre. Alapértelmezett: `1` (soros, visszafelejthető). Az időzítő új helyeket tölt be, amint azok felszabadulnak, ahelyett, hogy egy teljes csomakra várna, így egy lassú postafiók már nem tartja vissza a többit. Növelheti a több fiók egyidejű szinkronizálásához — vegye figyelembe a szolgáltató sebességkorlátozásait és a helyi erőforrás-használatot. Lásd: [Synchronization.md](Synchronization.md#-how-accounts-are-scheduled).
- `MailSync__InterAccountDelaySeconds`: Opcionális, másodperces késleltetés (stagger delay), amely minden fiók szinkronfeladat végén alkalmazásra kerül. Alapértelmezett: `0` (nincs késleltetés). Hasznos a hirtelen kezdés (burst-start) elkerülésére, amikor `MaxConcurrentSyncs > 1`.
- `MailSync__MaxIssuesPerKind`: Hány problémát emlékszik meg a szinkronfeladat minden típusból a fiók oldalon. A sikertelen mappák, a hiányzó mappák és a sikertelen üzenetek külön költségvetésűek, így egy típusú tömeg nem tudja eltüntetni a többi típust a nézetből; a keret oltre mutató bármi csak számlálódik, nem pedig tárolódik. Alapértelmezett: `20`. A `0` kikapcsolja a részletezést, és csak a számlálókat hagyja meg. Lásd: [Synchronization.md](Synchronization.md#-observing-the-sync).
- `MailSync__GlobalExcludedFolders__<n>`: Mappák, amelyek a szinkronizálásból kizárva vannak **minden** fiók esetében, a fiókonkénti kizárt mappák listáján felül. Alapértelmezettként üres, így a meglévő beállítások nem változnak. A két lista **adódó** (additive) — egy mappa akkor kerül kihagyásra, ha bármelyik listával egyezik — és mindkettő ugyanazokat a szabályokat használja: pontos egyezés a teljes útvonalon, pontos egyezés a mappa nevén, útvonali suffix egyezés (így a `Drafts` is egyezik a `INBOX/Drafts` és `INBOX.Drafts` értékekkel), és minden, ami a mappa alatt található, ha a `MailSync__ExcludeSubfolders` be van kapcsolva. Az egyezés nem érzékeny a kis- és nagybetűkre. Hasznos, ha sok postafiókot importál ugyanazon a szerveren, ahol a másik lehetőség az, hogy minden fiókhoz azonos kizárási listát kellene fenntartani. Alapértelmezettként nincs kizárt mappa; hogy mely nevek érdemeklőek a listázáshoz, az a szervertől és annak nyelvétől függ. Példa egy postafiók-fafelakra, amely tartalmaz kalendár- és kontakt mappákat is:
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
- `MailSync__ExcludeSubfolders`: Azzal, hogy egy kizárási bejegyzés a megnevezett mappa alatti mappákat is lefedje-e. Ez egyaránt a fiókonkénti listára és a telepítés-szintű listára is vonatkozik, valamint mindkét szolgáltatóra. Alapértelmezett: `false`, ami a lehetőség létezése előtti viselkedést követi: egy `Deleted Items` bejegyzés csak azt a mappát érinti, és egy faág archiválásból való kizárásához a gyökerét és minden alatta lévő mappát meg kell nevezni. Állítsa `true` értékre, ha egy bejegyzés az alatta lévő fát is lefedje — egy `Deleted Items` bejegyzés ekkor a `Deleted Items/2024` és az ág többi részét is archiválásból zárja ki. A szabály az útvonal-szeparátorra rögzül, így egész mappákat vesz igénybe, és soha nem egy név részét: a `Archive` lefedi a `Archive` és a `Archive/Team` elemeket, de hagyja érintetlenül a `Team Archive Review` nevű postafiókot. A `.` is szeparátorként számít, ugyanúgy, ahogy a path-suffix szabály kezeli.

### 📧 Eredeti üzenetek tárolási beállításai {#original-message-storage-settings}

Alapértelmezés szerint az archívum csak az e-mailek elemzett részeit tárolja, így egy exportált `.eml` egy rekonstrukció: az átviteli kódolások, a MIME határértékek és a fejléc-összehajtások eltérhetnek a megkapott üzenettől, a DKIM aláírások pedig már nem ellenőrizhetőek. A `RawMessages:Enabled` beállítás mellett az eredeti, teljes üzenet is tárolásra kerül.

| Paraméter | Alapértelmezett | Cél |
|-----------|---------|---------|
| `RawMessages__Enabled` | `false` | Minden új archivált e-mail eredeti példányának tárolása. |
| `RawMessages__Storage` | `postgres` | Hol tárolódnak a byte-ok: `postgres` vagy `filesystem`. |
| `RawMessages__MaxMessageSizeMb` | `50` | A nagyobb üzenetek az eredeti változat nélkül kerülnek archivásra. `0` = nincs korlát. |
| `RawMessages__IncludeGraph` | `true` | Microsoft 365 (Graph) fiókok esetén is az eredeti üzenetek tárolása. |
| `RawMessages__FileSystem__BasePath` | `RawMessages` | Az üzenetfájlok könyvtára. Dockerben felszerelt (mounted) volument kell指mutatnia. |
| `RawMessages__FileSystem__ShardDepth` | `2` | A könyvtár mélysége, amelyre az e-mail id kiterjed. |
| `RawMessages__FileSystem__VerifyChecksumOnRead` | `true` | A SHA-256 ellenőrzése minden letöltéskor. |
| `RawMessages__FileSystem__OrphanCleanupEnabled` | `true` | Az olyan üzenetfájlok törlése, amelyekre már nincs hivatkozás. |
| `RawMessages__FileSystem__OrphanCleanupIntervalHours` | `24` | Mennyire gyakran fut le ez a tisztítás. |
| `RawMessages__FileSystem__OrphanCleanupGraceHours` | `24` | Ebbennél fiatalabb fájlok sosem kerülnek törlésre. |
| `RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds` | `300` | Késleltetés az indítás utáni első tisztítás előtt, hogy az éppen írás alatt lévő importálás fájljait ne gyűjtsék össze. |

!!! warning "A fájlrendszer backendnek szüksége van felszerelt volumentre"
    A `RawMessages__Storage=filesystem` beállítással az üzenetfájlok aຖານadat outside helyen élnek.
    Bind mount nélkül a konténer írható rétegében maradnak, és elvesznek a következő konténer újrakreáláláskor, míg az adatbázis sorai megmaradnak. A könyvtárat az adatbázis mentésével (dump) együtt biztonságba mentse!

Lásd a **[Original Message Storage](RawMessages.md)** részletes leírásért: hol érhető el az eredeti üzenet, a tároló backendek, hogyan lehet a meglévő üzeneteket `--migrate-raw-storage` segítségével mozgatni közöttük, és mit kell biztonságba menteni.

### 📈 Monitoring beállítások {#monitoring-settings}

| Paraméter | Alapértelmezett | Cél |
|-----------|---------|---------|
| `Health__SyncStaleMinutes` | `0` | Ebbe a határértéknél idősebb engedélyezett fiókok esetén a `/api/v1/health` jelent `Degraded`. A `0` kikapcsolja a vizsgálatot. |
| `Metrics__Enabled` | `false` | A Prometheus metrik endpoint és annak frissítési ciklusának engedélyezése. |
| `Metrics__RefreshMinutes` | `5` | Mennyire gyakran épüljen újra a metrika pillanatképek. 1 alatti értékek 1-re kerülnek emeltségre. |

Az egészségügyi (health) és metrika endpointekhez admin API kulcs és `Api__Enabled=true` szükséges. A konténer saját liveness ellenőrzése hitelesítés nélküli, és nincs szükség konfigurációra. A végpontok, metrika nevek, a Prometheus konfiguráció és a Docker health check tekintetében lásd a **[Health and Metrics](Monitoring.md)** részt.

### 📤 BatchRestore Beállítások {#batchrestore-settings}
- `BatchRestore__AsyncThreshold`: Az e-mailek száma, amely aszinkron feldolgozást vált ki.
- `BatchRestore__MaxSyncEmails`: Az e-mailek maximális száma szinkron feldolgozáshoz.
- `BatchRestore__MaxAsyncEmails`: Az e-mailek maximális száma aszinkron feldolgozáshoz.
- `BatchRestore__SessionTimeoutMinutes`: A batch restore session timeout percenként.
- `BatchRestore__DefaultBatchSize`: Az e-mail műveletek alapértelmezett batch mérete.

### 🏢 🏢 Bárány (Tenant) kezelési beállítások {#tenant-management-settings}
- `TenantManagement__MaxSelectedMailboxes`: A single Tenant Management művelet során hozzáadhatóan elérhető postalakcók maximális száma. Az alapértelmezett érték `1000`. Növelje ezt nagyon nagy bárányok esetén, vagy csökkentse a véletlen tömeges importálások megelőzésére. Ha a limit túllépésre kerül, a művelet hibával kerül elutasításra, és nem kerülnek létre fiókok. Részletekért lásd a [M365 Tenant Import Guide](M365TenantImport.md) dokumentációt.

### 🐄 Mailcow Beállítások {#mailcow-settings}
- `Mailcow__MaxSelectedMailboxes`: A Mailcow egyetlen aktiválási futtatás során létrehozható postalakások maximális száma. Az alapértelmezett érték `1000`. Csökkentse az értéket a véletlenszerű tömeges létrehozás megelőzésére, vagy növelje a nagyobb példányokhoz. Ha a limit túllépésre kerül, nem készülnek létre fiókok. Részletekért lásd a [Mailcow Instances](Mailcow.md) oldalt.
- A Mailcow integráció zusätzlich megköveteli a `Security__CredentialEncryptionKey` használatát (lásd: [Security Settings](#-security-settings)). Egy példány csatlakoztatása és a postalakások aktiválása is elutasításra kerül, amíg a hitelesítő adat tit加密 (credential encryption) ki van kapcsolva, így az API kulcs és a generált alkalmazási jelszavak soha nem tárolhatók tiszta szövegként.
- Kibocsátási hozzáférés szükséges a Mailcow HTTPS API eléréséhez, valamint az IMAP host eléréséhez TLS felett (általában `993` port).

### 📦 `BatchOperation__BatchSize` BatchOperation Beállítások {#batchoperation-settings}
- `BatchOperation__BatchSize`: Az e-mail műveletek batch mérete.
- `BatchOperation__PauseBetweenEmailsMs`: A szünet az egyes e-mailek között millisecondében.
- `BatchOperation__PauseBetweenBatchesMs`: A szünet a batchok között millisecondében.

### 📤 Offload beállítások {#offload-settings}
A [date-windowed offload](Offload.md) beállításai. Az alapértelmezett értékek visszaállítják az alkalmazás korábbi viselkedését, így az olyan telepítések, amelyek nem konfigurálják ezt a szekciót, nem érintettek.
- `Offload__MaxConcurrentJobs`: Hány visszaállítási (restore) vagy offload feladat futhat egyszerre. Az alapértelmezett érték `1`, amely megőrzi a feladatlista korábban alkalmazott szigorúan szériális feldolgozását. Ebben az esetben is legfeljebb egy feladat futhat céllevált mailboxonként, függetlenül ettől az értéktől.
- `Offload__PrefetchMaxMessages`: A cs duplicates detekcióhoz egy célmailboxból hányan indexelt üzenet felső határa. Az alapértelmezett érték `500000`. E felett a ellenőrzés egyetlen mappára szűkül le, és azt naplózza, hogy a lefedettség csökkentve lett.
- `Offload__ExcludedSourceFolders__0`, `__1`, ...: Forrásmappák, amelyek soha nem kerülnek offload-ba, az átnevezés előtt kerülnek összevetésre, és tartalmazzák az alsó mappákat is. Alapértelmezés szerint üresek.
- `Offload__FolderRenameMap__<SourceFolder>`: Egy forrásmapp útvonal első részeit írja át, például: `Offload__FolderRenameMap__Sent Items=Sent`. Alapértelmezés szerint üres.
- `Offload__MarkAsSeen`: Arról, hogy az hozzáadott leveleket olvashatónak kell-e jelölni. Alapértelmezett érték `true`, ami a meglévő visszaállítási (restore) viselkedésnek felel meg.

Mindkét mappa beállítás szándékosan üres: a mappák átírása vagy törlése kérés nélkül meglevenné azokat, akik már használják a visszaállítási folyamatot. Így konfiguráció nélküli futtatás esetén minden migrálódik, beleértve a spam mappákat is, és a célmappók mellett egy második speciális mappák készletet hoz létre.

### 📊 Sávszélesség-követési beállítások {#bandwidth-tracking-settings}
- `BandwidthTracking__Enabled`: Engedélyezi vagy letiltja a sávszélesség-követést az IMAP sebességkorlátozás kezeléséhez (true/false). Az alapértő érték `false`. Ha engedélyezve van, a rendszer fiókonként követi a sávszélesség-használatot, és szünetelteti a szinkronizálást, ha elérhetővé st become a provider korlátai. Részletes információért lásd a [Rate Limit Handling](RateLimitHandling.md) részt.
- `BandwidthTracking__DailyLimitMb`: Napi letöltési limit megabajtban fiókonként. Az alapértő érték `25000` (25 GB). A sávszélesség-korláttal rendelkező szolgáltatóknál állítsa ezt a sebességkorlátozásuknak megfelelően (például `2500` a ~2500 MB napi limitrel rendelkező szolgáltatóknál). A rendszer szünetelteti a szinkronizálást, amint elérhetővé st become a limit.
- `BandwidthTracking__WarningThresholdPercent`: A napi limit százalékos értéke, amelynél figyelmeztető üzenetek kerülnek naplózásra. Az alapértő érték `80`. Amikor a sávszélesség-használat elér reaches ez a százalék, figyelmeztetések kerülnek naplózásra, hogy segítsen a közelítő korlátok nyomon követésében.
- `BandwidthTracking__PauseHoursOnLimit`: Órák száma, amennyi ideig szüneteltetni kell a szinkronizálást, ha elérhetővé st become a napi limit. Az alapértő érték `24`. Ezen időszak után a limit jelzés automatikusan törlődik, és a szinkronizálás folytatódik.
- `BandwidthTracking__TrackUploadBytes`: Követi-e tovább a feltöltési sávszélességet is (true/false). Az alapértő érték `false`. A legtöbb IMAP szolgáltató csak a letöltést korlátozza, így ez általában nem szükséges.

### 🎯 Kiválasztási beállítások {#selection-settings}
- `Selection__MaxSelectableEmails`: Az e-mailek maximális száma, amely egyszerre kiválasztható.

### 👁️ Megtekintési beállítások (Adatvédelem és megjelenítés) {#view-settings-privacy-display}
- `View__DefaultToPlainText`: Kontrollálja az e-mailek alapértelmezett megtekintési módját a magánélet és a nyomon követés megakadályozása érdekében (true/false). Az alapértelmezett érték `false`.
  - Ha `true` értékre van állítva: Az e-mailek alapértelmezés szerint plain-text módban nyílnak meg, megakadályozva a tracking pixel, külső képek és web-beaconok automatikus betöltését. Ez az e-mail nyomon követéséről és az adatvédelemről concernsált felhasználóknak ajánlott.
  - Ha `false` értékre van állítva: Az e-mailek alapértelmezés szerint HTML módban nyílnak meg, megjelenítve a formázott e-mailt képekkel és stílusokkal.
  - A felhasználók az e-mail részleteinek oldalán található gombbal váltogathatnak az HTML és a plain-text nézetek között (csak akkor látható, ha mindkét formátum elérhető).
  - A "Full View" link tiszteleg az aktuálisan kiválasztott megtekintési móddal.

- `View__BlockExternalResources`: Megblokkolja a külső erőforrásokat (távoli képek, külső CSS, külső szkriptek, webes betűtípusok stb.) az HTML e-mail nézetekben a nyomon követés megakadályozása és az adatvédelem javítása érdekében (true/false). Az alapértelmezett érték `false`.
  - Ha `true` értékre van állítva: A külső erőforrásokat kiszűrjük az HTML e-mailek megjelenítésekor. Csak az inline tartalom és a data URI-k (beleértve a `cid:` hivatkozáson keresztül elérhető inline csatolmányokat) jelennek meg.
  - Ha `false` értékre van állítva: Az HTML e-mailek az összes eredeti külső erőforrásukkal együtt jelennek meg.
  - **Fontos**: Ez a beállítás csak az e-mail **megjelenítésére** hatással van. A архівolt e-maileket az adatbázisban teljesen változatlanul tároljuk, az összes eredeti tartalommal együtt.
  - A blokkolt erőforrások közé tartozik:
    - Távoli képek (tracking pixel, szervereken tárolt külső képek)
    - Külső CSS stílus táblázatok
    - Külső betűtípusok @font-face használatával
    - Külső CSS importálások @import segítségével
    - Külső háttérképek
  - Engedélyezett erőforrások:
    - Data: URI-ként beágyazott inline képek
    - cid: URI-n keresztül hivatkozott inline csatolmányok
    - Inline CSS stílusok és style tagek
  - Ez a beállítás függetlenül működik a `DefaultToPlainText` beállítástól, és plusz adatvédelmi réteget biztosít az HTML e-mailek megtekintésekor.

### 📊 Dashboard Beállítások {#dashboard-settings}
- `Dashboard__ShowDirectionSplits`: Azzal, hogy a számláló kártyák tartalmazzák-e a beérkező és kimenő részeket, az обліkártya pedig a különböző domainok számát. Az alapértelmezett érték `true`. Ha `false` értékre állítjuk, ezek a számok nem számolódnak ki, hanem egyszerűen nem jelennek meg: a számlálók egyszerű számot olvasnak ki, a csatolmányok számlálója pedig felhagy az ahhoz csatolt e-mailek egyesítésével, ami az egyetlen lekérdezés, amit ezek a részek tesznek szükségessé.
- `Dashboard__SelectablePeriods`: Azzal, hogy a dashboard diagramok kínálnak-e fel felløpítést, egy időszakot és nyilalakat a mozgatáshoz. Az alapértelmezett érték `true`. Ha `false` értékre állítjuk, a diagramok az utolsó tizenkét hónapot mutatják havi bontásban és az egész archívum küldőit; a diagram végpont úgy válaszol, mintha a paraméter nem létezne, és a leghitelesebb küldési dátumot nem keresi fel.
- `Dashboard__CacheSeconds`: Mennyi ideig tárolják a kiszámolt dashboard statisztikákat (összesítések a beérkező és kimenő bontással, fiókonkénti számlálók, a diagram sorozata, leggyakoribb küldők, legutóbbi e-mailek, adatbázis mérete) a szerver léptetőmemóriás (in-memory) gyorsítótárában. Az alapértelmezett érték `60` másodperc. Ha `0` értékre állítjuk, a gyorsítótárazás kikapcsolódik, és a statisztikák mindig újra számolódnak. A felløpítés és az időszak minden egyes diagramválasztása külön kerül gyorsítótárazásra, így egy olyan dashboard, amely vált a választások között, minden választáshoz egyetlen bejegyzést tart meg. A nagyobb értékek csökkentik az adatbázis terhelését nagy környezetekben, de cserébe frissítetlenebb számokat adnak. A szinkronization állapot jelzők, a tárolási értékek és a legutóbbi e-mailek listája mindig élő adatokból kerülnek lekérzésre, és nem érintődnek ettől a gyorsítótárcsaként.
- `Dashboard__RefreshIntervalMinutes`: Milyen gyakran számolja újra a `DashboardStatsRefreshService` háttérszolgáltatás a költséges dashboard összesítéseket (összesített számlálók a beérkező és kimenő bontással, fiókonkénti számlálók, a fiókonkénti domainok száma, az alapértelmezett diagram sorozat a leggyakoribb küldőkkel, adatbázis mérete) a `DashboardStatsCache` adatbázis táblázatba. Több millió e-mailet tartalmazó telepítéseknél a dashboard ezeket a előkészített értékeket olvassa ki a lekérdezési útvonal során történő teljes archívum összesítés helyett, ami a ~10 másodperces első betöltést millisekunderre csökkenti. A diagram végpont a megadott alapértelmezett választást (egy év folyamán eltelt hónapok, beérkező küldők, a jelenlegi időszak) ugyanabból az oszlopból szolgálja ki, így visszatérve az alapértelmezett nézetre az első betöltéskor megjelenő számokat mutatja; minden egyéb választást a lekérdezéskor számolják ki, és a fent említett léptetőmemóriás gyorsítótárban tárolják. Az alapértelmezett érték `15` perc. Ha `0` értékre állítjuk, a háttérben történő frissítés kikapcsolódik; ilyenkor a dashboard újra élő módon számolja ki a statisztikákat (a fent említett léptetőmemóriás gyorsítótár továbbra is érvényes). A megjelenített értékek akár a konfigurált intervallummal elmaradhatnak a tényleges archív állapot mögött. Egy olyan sor, amely más `ShowDirectionSplits` vagy `SelectablePeriods` értékekkel lett kiszámolva, mint amik jelenleg érvényesek, nem kerül felhasználásra; a dashboard élő módon számol tovább a következő frissítésig.

### 🔄 Jobs Settings {#jobs-settings}
- `Jobs__RefreshSeconds`: Mennyire gyakran töltődik újra a háttérfolyamatok (background jobs) oldala, miközben egy böngészőfül nyitva tartja azt. Az alapértelmezett `30` másodperc. Állítsa `0` értékre az automatikus újratöltés kikapcsolásához, hogy kézzel frissíthesseni. Minden újratöltés az összes nyolc munkaterelű forrásból építi újra az oldalt, így sok fiókot tartalmazó telepítéseken a hosszabb intervallum csökkenti a terhelést, amelyet minden megnyitott böngészőfül tovább szaporít.

### 🗃️ Npgsql beállítások {#npgsql-settings}
- `Npgsql__CommandTimeout`: Az adatbázis-parancsok timeout értéke másodpercekben.

### 📥 Feltöltési beállítások {#upload-settings}
- `Upload__MaxFileSizeGB`: A feltöltések maximális fájlmérete GB-ban.
- `Upload__KeepAliveTimeoutHours`: A feltöltések keep alive timeout órában.
- `Upload__RequestHeadersTimeoutHours`: A request headers timeout órában.

### 📂 Helyi importálási beállítások {#local-import-settings}
- `LocalImport__AllowedPaths__0`, `LocalImport__AllowedPaths__1`, stb.: A helyi directory-k fehér listája, amelyeket a CLI import parancsok (`--import-mbox`, `--import-eml`) jogosultak beolvasni. Minden bejegyzés egy útvonal a konténeren belül. A beimportálandó fájlokat a Docker volume-ök segítségével az egyik ilyen directory-be kell csatolnia (mount). Alapértelmezett: `/data/import` (automatikusan `/app/uploads` beállítva tartalékként).
  - Amikor `docker exec` eszközt használ a parancs futtatásához, a `--file` által megadott fájl útvonalnak az egyik engedélyezett útvonalon belül kell lennie.
  - Ez a biztonsági intézkedés megakadályozza a tetszőleges fájlrendszer-Hozzáférésre való próbálkozást a CLI parancsoktól.
  - Több útvonal is konfigurálható a különböző import forrásokhoz.
  - Részletes használati útmutatóért lásd a [CLI parancsokat](CLI.md).

### 📄 CSV import beállítások {#csv-import-settings}
- `CsvImport__MaxRows`: Egyetlen tömeges import során feldolgozott CSV sorok (postafiókok) maximális száma. Az alapértelmezett érték `5000`. Növelje ezt az értéket nagy instalációk esetén; csökkentse, hogy korlátozza egyetlen import futtatás hatását az adatbázus terhelésére.
- `CsvImport__MaxFileSizeBytes`: A feltöltött CSV fájl maximális engedélyezett mérete (byte-okban). Az alapértelmezett érték `10000000` (10 MB). Szükség esetén állítsa ezt az értéket az upload korlátainak megfelelően.
- A CSV alapú tömeges IMAP fiók importálásáról szóló részletes használati útmutatóért lásd az [Account Import Guide](Account-Import.md) dokumentációt.

### 📤 Audit Export Settings {#audit-export-settings}

A beviteli adatok exportálásának beállításai (csak adminisztrátorok számára, a Logs oldalról elérhető). Az export egy ZIP csomagot generál a meglévő archívából, amely táblázatos tömbszerű adatokat tartalmaz (INDEX.XML + CSV táblák + DTD) külső auditáló eszközök számára. A használati részletekért lásd a [Audit Data Export Guide](AuditExport.md) dokumentációt.

- `AuditExport__DataSupplierName`: A "Data supplier name" kitöltési mező alapértelmezett értéke, amely az exportált indexfájlban azonosítja az organization szervezetét. Alapértelmezett: üres.
- `AuditExport__DataSupplierLocation`: A "Data supplier location" kitöltési mező alapértelmezett értéke (pl. cég székhely). Alapértelmezett: üres.
- `AuditExport__Comment`: A "Comment" kitöltési mező alapértelmezett értéke, amely szabad szövegként kerül bele az exportált indexfájlba. Alapértelmezett: üres.
- `AuditExport__OutputDirectory`: A generált ZIP fájlok tárolására szolgáló könyvtár. A relatív utak az app content root alapján kerülnek feloldva. Alapértelmezett: `exports/audit`.
- `AuditExport__RetentionDays`: A napok száma, amely után a befejezett export fájlokat a napi tisztítás törli. Alapértelmezett: `30`.
- `AuditExport__MaxRangeYears`: A megengedett maximum különbség az export időszak kezdete és vége között. Alapértelmezett: `10`.
- A kitöltési mezők ezekről az alapértelmezett értékekről vannak előre kitöltve, de minden export során módosíthatók.
- Minden export egy kezdési és egy eredmény bejegyzést ír az access logba (típus: "Audit Data Export"), így a történet módosításálló (revision-safe) bármilyen DB schema változás nélkül is.

### 🔒 Törlési szabályzat beállításai {#deletion-policy-settings}
- `DeletionPolicy__DeletionAllowed`: Meghatározza, hogy a meg archivált e-mailek kézi törlése engedélyezett-e (true/false). Az alapértelmezett érték `true`. Ha `false` értékre van állítva:
  - Minden archivált e-mail le van zárva (`IsLocked = true`) a rendszerindításkor az adatbázis-megfelelőségi trigger (compliance trigger) segítségével, megakadályozva bármilyen módosítást vagy törlést az adatbázis szintjén.
  - A manuális törlés (egyedi és tömeges) az alkalmazás szintjén blokkolva van egy hibaüzenettel.
  - Az oszlop alapértelmezett értéke úgy módosodik, hogy az újabb beimportált e-mailek is le legyenek zárva.
  - A jelenlegi szabályzat állapota minden indításkor a naplóba (AccessLogs táblába) kerül rögzítésre (a Logs oldalon "Deletion Policy" bejegyzésekként látható) a módszertani ellenőrizhetőség érdekében.
  - A helyi tárolási idő (retention) szerinti törlés mentesül ettől: a konfigurált tárolási időn belül eső e-maileket továbbra is törölhetők (a tárolási folyamat során a törlés előtt azonnal feloldják őket).
- `DeletionPolicy__MaxBulkDeleteEmails`: A szűrőalapú tömeges törlés (*Delete all matches*) felső határa. Az alapértelmezett érték `100000`. Ha egy szűrő több e-mailre is vonatkozik, mint ez a limit, a rendszer egy üzenettel visszautasítja azt, és kéri a szűrő szűkítését; a folyamat soha nem vágja le csendben a találatokat. A tárolási szabályzat (retention policy) által lezárt e-maileket kihagyja és jelentésben rögzíti a folyamat állaputánban, nem pedig feloldja őket. A folyamat újra ellenőrzi ezt a limitet és a `DeletionPolicy__DeletionAllowed` értéket indításkor, így a szabályzat módosítása előtt a sorba került feladat leáll, ahelyett hogy a régi beállítással futna le.
- `DeletionPolicy__RequireReason`: Amikor `true`, minden manuális e-mail törlés (egyedi törlés, kiválasztottak törlése, minden találat törlése) legfeljebb 500 karakter hosszú, nem üres indoklás megadását igényel. A letisztított indoklás a törlés hozzáférési naplójának bejegyzésében tárolódik (`AccessLogs.DeletionReason`), megjelenik a Logs oldalon, és visszatér az admin REST API keresztül. Az alapértelmezett érték `false`, amely változatlanul hagyja a meglévő törlési folyamatot.
- **Immutable védelem:** Amikor `IsLocked = true`, az adatbázis-megfelelőségi trigger (`prevent_locked_email_changes`) bárminemű módosítást blokkol az e-mail sorban — minden oszlop védett, nem csak egy fix mezőlista. Az egyetlen mentesült oszlop a `IsLocked` maga (hogy a tárolási idő szerinti törléshez és a rendszerindítási szabályzat alkalmazásához szükséges feloldás lehetséges maradjon), valamint a `FolderName` (hogy az IMAP szinkronizálás frissíthesse a mappát, ha egy e-mail a szerver oldalon mozog). A védelem oszlopfüggetlen (JSONB-alapú összehasonlítás), és automatikusan lefedi a későbbi sémakiegészítéseket is.

### 🕐 Időzóna beállítások {#timezone-settings}
- `TimeZone__DisplayTimeZoneId`: Az időzóna, amely az e-mailek időbélyegűinek megjelenítéséhez használatos a felületen. IANA időzóna azonosítókat használ (pl. "Europe/Berlin", "Asia/Tokyo"). Az alapértelmezett érték a "Etc/UCT" a háttatartozó kompatibilitás érdekében. E-mailek importálásakor az időbélyegeket erre az időzónára konvertáljuk a megjelenítés céljából.

### 🎉 ReleaseNotes Settings (Verziófrissítési felugró ablak) {#releasenotes-settings-version-update-splash-screen}
- `ReleaseNotes__AppVersion`: A verzió szövege, amelyet ez az példány jelent meg. Ezt a GitHub release tagekkel hasonlítja össze, hogy eldöntse, létezik-e újabb kiadás. Üres esetén a changelog a fordított assembly verzióra tér vissza, és a frissítés inadvertently (update hint) kikapcsolva marad.
- `ReleaseNotes__Enabled`: A verziófrissítési felugró ablak engedélyezése vagy letiltása (true/false). Az alapért값 `true`. Ha engedélyezve van, az adminisztrátorok egyetlen alkalommal látni fognak egy changelog modalt az alkalmazás frissítése után, amely a jelenlegi verzióhoz a GitHub Releases oldalról lekelt release note-okat mutatja. Minden adminisztrátor el tudja zárni a modalt, és ez csak egy új verzió esetén jelenik meg újra. Állítsa `false` értékre a funkció teljes kikapcsolásához, beleértve a frissítés inadvertentlyet is.
- `ReleaseNotes__UpdateHintEnabled`: Mutasson-e egy kis toast üzenetet az adminisztrátorok számára a jobb alsó sarokban, ha a GitHub újabb stabil kiadást tesz közzé, mint a telepített verzió (true/false). Az alapértelmezett `true`. A toast linkeli a kiadáshoz, és verzióonként elhárítható a böngészőben. A tervezetek (drafts) és a korai kiadások (prereleases) figyelmen kívül maradnak. Requires `ReleaseNotes__AppVersion`; nélküle semmilyen jelzés nem jelenik meg.
- `ReleaseNotes__UpdateCheckIntervalHours`: Gyakran frissüljön a GitHub release lista, órában megadva. Az alapértelmezett `6`. A rövidebb intervallum miatt egy futó példányban hamarabb láthatóvá válik az új kiadás, a hosszabb pedig csökkenti a GitHub API hívások számát. A minimum `1`.
- `ReleaseNotes__RequestTimeoutSeconds`: Egy GitHub API kérés timeout értéke, másodpercekben. Az alapértelmezett `10`. Ha lejár, a changelog és a frissítés inadvertently helyettejesen kikapcsolva maradnak az adott kísérletnél, ahelyett hogy nyitva tartanák a kérést; a következő ellenőrzés megkísérli újra.

### 🔧 Űradatbázis karbantartási beállítások {#database-maintenance-settings}
- `DatabaseMaintenance__Enabled`: Az automatikus napi adatbázis karbantartás engedélyezése vagy kikapcsolása (true/false). Az alapértelmezett érték `false`. Ha engedélyezve van, a rendszer automatikusan futт VACUUM ANALYZE műveleteket az adatbázis teljesítményének optimalizálása és a túlterheltség (bloat) megelőzése érdekében. További részletekért lásd a [Database Maintenance Guide](DatabaseMaintenance.md) dokumentációt.
- `DatabaseMaintenance__DailyExecutionTime`: Az az időpont napközben, amikor az adatbázis karbantartás futnia kell, 24 órás formátumban (HH:mm). Az alapértelmezett érték `02:00`. Olyan időpontot válasszon, amikor a rendszer aktivitása alacsony.
- `DatabaseMaintenance__TimeoutMinutes`: A karbantartási műveletekhez megengedett maximális idő percenként. Az alapértelmezett érték `30`. Növelje ezt az értéket nagyobb adatbázok esetén.

### 🧬 Melléklet de Duplikáció Beállításai {#attachment-deduplication-settings}
A melléklet de duplikáció minden egyedi melléklet-payloadot csak egyszer tárol (SHA-256 alapú tartalom-címzés), és ez egy **alapvető funkció, amely mindig engedélyezve van** – szándékosan nincs be/ki kapcsoló. Csak az alábbi tömeges/ütemezési paraméterek állíthatók be. A teljes részletért lásd a [Attachment Deduplication Guide](AttachmentDeduplication.md) dokumentációt.

- `AttachmentDeduplication__BatchSize`: Az meglévő adatok egyszeri háttérben történő migrációja során tranzakciónként migrált meglévő mellékletek száma. Az alapértelmezett érték `200`. A nagyobb értékek gyorsabban migrálnak, de több memóriát/adatbázis-terhelést igényelnek batchonként.
- `AttachmentDeduplication__DelayBetweenBatchesMs`: Opcionális szünet (millisekundyban) a migrációs batchek között a busy rendszereken tapasztalható adatbázis-terhelés korlátozására. Az alapértelmezett érték `0` (nincs szünet).
- `AttachmentDeduplication__StartupDelaySeconds`: Késleltetés (másodpercekben) az alkalmazás indítása után, mielőtt a háttérben futó migráció megkezdődne, hogy a schema migrációnak legyen ideje befejeződni. Az alapértelmezett érték `20`.
- `AttachmentDeduplication__OrphanCleanupIntervalHours`: Az állandóan futó garbage collection intervalluma (órákban), amely eltávolítja azokat a melléklet-payloadokat, amelyekre már egyetlen e-mail sem hivatkozik. Az alapértelmezett érték `12`. Ez függetlenül fut `DatabaseMaintenance__Enabled` folyamattól.
- `AttachmentDeduplication__CommandTimeoutSeconds`: Adatbázis parancs timeout (másodpercekben) a migrációs batch műveletekhez (INSERT SHA-256 hash-eléssel és UPDATE). Az alapértelmezett érték `300` (5 perc). Növelje ezt az értéket nagyon nagy adatbázok vagy mellékletek esetén, vagy csökkentse, ha gyorsabb hibalehetőséget szeretne. Ha egy batch még mindig timeoutot idéz elő, a szolgáltatás automatikusan megpróbálkozik a batch méretének felétől kezdve.

### 💾 Fiók tárolási beállítások {#account-storage-settings}

A fiokonkénti tárolási megjelenítés a megadott adatbázis tárolási felhasználását mutatja (összes e-mail mez + csatolások) a Dashboard "Account Overview" táblázatban és a MailAccounts "Show All" táblázatban. Egy önálló háttérszolgáltatás (`AccountStorageRefreshService`) kiszámítja az értékeket azáltal, hogy összeadja a PostgreSQL `pg_column_size`-et oszloponként (minden e-mail mezét lefedve anélkül, hogy az e-mail testét kellene beolvasnia), majd elmenti őket a `AccountStorageCache` táblázatba. Ez a szolgáltatás függetlenül fut a `DatabaseMaintenance__Enabled`-tól.

- `AccountStorage__Enabled`: A tárolási frissítési szolgáltatás engedélyezése vagy kikapcsolása (true/false). Az alapértő érték `true`. Ha engedélyezve van, a szolgáltatás indításkor az összes függőben lévő fiókot lefuttható módon feltölti (`AccountStorageBackfillState` segítségével a hibatűrő módszerrel), majd ezután napi teljes frissítést végez. Ha kikapcsolva van, a tárolási értékek csak akkor frissülnek, amikor e-maileket szinkronizálnak, importálnak vagy törölnek, de a megjelenített értékek idővel elavulhatnak.
- `AccountStorage__DailyExecutionTime`: A nap folyamán meghatározott időpont (24 órás `HH:mm` formátum) az összes fiók napi teljes frissítéséhez. Az alapértő érték `02:30`. Egy olyan időpontot válasszon, amikor a rendszer aktivitása alacsony.
- `AccountStorage__BackfillDelayMs`: Késleltetés (millisekundyegységben) a fiókok között az indítási első feltöltés során. Az alapértő érték `5000`. Az alacsonyabb értékek felgyorsítják a feltöltést, de növelik az adatbázis terhelését; nagyon nagy archivák esetén emelje ezt az értéket, hogy elkerülje az adatbázis túlterhelését.
- `AccountStorage__RefreshBatchDelayMs`: Késleltetés (millisekundyegységben) a fiókok között a napi teljes frissítés során. Az alapértő érték `1000`. Az alacsonyabb értékek felgyorsítják a frissítést, de növelik az adatbázis terhelését; nagyon nagy archivák esetén emelje ezt az értéket.
- `AccountStorage__CommandTimeoutSeconds`: Adatbázis parancs timeout (másodpercekben) a fiokonkénti tárolási számításhoz (`pg_column_size` egy fiók összes során). Az alapértő érték `300` (5 perc). A számítás minden e-mail sort beolvas, beleértve a TOAST adatokat is, ami nagyon nagy archiváknál (250k+ e-mail) jóval több mint egy percet is igénybe vehet; a korábbi 30 másodperces Npgsql alapértelmezett érték miatt a frissítés néma módon elbukott, és a dashboard elavult értékeket mutatott. Ha a számítás még mindig lejár az Ön archiváján, emelje ezt az értéket.

> 💡 **Megjegyzés**: A tárolási értékek azonnal frissülnek minden e-mail szinkronizálás, import vagy megőrzési törlés után, így a megjelenített értékek az napi frissítés nélkül is naprakész maradnak. A napi frissítés egy biztonsági háló, amely az extrém eseteket (pl. közvetlen adatbázis-változtatások) is kezeli.

### 📝 Naplózási beállítások {#logging-settings}
- `Logging__LogLevel__Default`: Az alkalmazás alapértelmezett naplózási szintje. Elérhető szintek: `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical`, `None`. Az alapértelmezett érték: `Information`.
- `Logging__LogLevel__Microsoft_AspNetCore`: A naplózási szint az ASP.NET Core framework üzenetekhez. Alapértelmezett: `Warning`.
- `Logging__LogLevel__Microsoft_EntityFrameworkCore_Database_Command`: A naplózási szint az Entity Framework adatbázis parancsokhoz. Alapértelmezett: `Warning`.

### 🛡️ Biztonsági beállítások {#security-settings}
- `AllowedHosts`: Pontozóval elválasztott host nevek listája, amelyeket az alkalmazásnak szabad kiszolgálnia. Ez segít megelőzni az HTTP Host header támadásokat. Példa: `AllowedHosts=mailarchiver.example.com;www.mailarchiver.example.com`. **Fontos**: Ne használja a `*` értéket termelési környezetben, mivel az kikapcsolja a host header validációt.

#### 🔐 Hitelesítő adatok tárolás alatti titkosítása {#credential-encryption-at-rest}
A levelezési fiók hitelesítő adatai (IMAP jelszó, M365 client secret és MSA OAuth tokenek) titkosítva tárolhatók az adatbázisban. A titkosítás kulcsát az adatbázis **kívül** tartjuk (környezeti változó / Docker secret), így az adatbázis mentése önmagában nem elég a hitelesítő adatok kiolvasásához.

- `Security__CredentialEncryptionKey`: Base64 kódolt 256 bites (32 byte) kulcs (key encryption key). Generáljon egyet a következővel:
  ```bash
  openssl rand -base64 32
  ```
  A değeri beállítása környezeti változóként (ajánlott: `Security__CredentialEncryptionKey` a compose fájlban vagy a konténer környezetében). Az alkalmazás nem támogatja a `_FILE` stílusú Docker secreteket — ha Docker secretet használ, csengje be (mount), és a tartalmát töltje be a környezeti változóba az entrypoint során. Soha ne committeleyin kulcsot a `appsettings.json`-hoz. Ha kulcs van konfigurálva, a hitelesítő adatokat íráskor titkosítják, és egy háttérszolgáltatás egyszer lefut, hogy a meglévő plain text hitelesítő adatokat is titkosítsa.
- `Security__EncryptAccountCredentials`: Az új/frissített hitelesítő adatértékek titkosításának engedélyezése vagy tiltása (true/false). Az alapértelmezett érték a `true`. Ha nincs konfigurálva kulcs, a hitelesítő adatok plain text formátumban kerülnek tárolásra, és a folyamat megindulásakor figyelmeztetés kerül a logokba — a meglévő telepítések nem érintettek, amíg meg nem adnak egy kulcsot.
- `Security__CredentialEncryptionBackfill`: A háttérszolgáltatás titkosítsa-e a meglévő plain text hitelesítő adatokat a folyamat megindulásakor (true/false). Az alapértelmezett érték a `true`. Ha nincs konfigurálva kulcs, semmi nem történik.
- `Security__CredentialEncryptionKeyPrevious`: Opcionális korábbi kulcs, amely csak az azzal titkosított értékek dekódolására szolgál (kulcsforgatás esetén). Az új értékeket mindig a `Security__CredentialEncryptionKey` kulccal titkosítják.

  > ⚠️ **Kulcsforgatás**: a forgatás után tartsa konfigurálva a `Security__CredentialEncryptionKeyPrevious` értéket **amíg minden hitelesítő adat újrétrendezésre nem került** (például a fiók szerkesztésével vagy egy automatikus OAuth token frissítéssel) — a régi kulccsal titkosított meglévő értékek *nem* kerülnek automatikusan új titkosítás alá az új kulccsal. Amint eltávolítja a korábbi kulcsot, minden olyan hitelesítő adat, amely még azzal van titkosítva, olvashatatlanná válik, és újra kell megadni. Amíg konfigurálva van, olyan biztonságosan kell kezelni, mint a jelenlegi kulcsot.

> ⚠️ **Tartsa biztonságban a kulcsot**: A kulcs nélkül a titkosított hitelesítő adatok nem állíthatók vissza, és újra kell őket adni. Biztosítmányozza a kulcsot az adatbázis mentéseivel együtt (de külön is).
>
> 💡 **Meglévő telepítések**: Frissítsen biztonságosan — amíg nincs beállítva `Security__CredentialEncryptionKey`, semmi sem változik. A kulcsot akkor állítsa be, amikor készen áll. A meglévő plain text hitelesítő adatok olvashatóak maradnak, és a háttérben titkosítás alá kerülnek.

### 🔐 OIDC Konfiguráció {#oidc-configuration}

Az OpenID Connect hitelesítés részletes beállítási útmutatóért lásd az [OIDC Implementation Guide](OIDC_Implementation.md) dokumentációt.

#### Alapvető OIDC Beállítások {#basic-oidc-settings}
- `OAuth__Enabled`: Az OIDC hitelesítés engedélyezése vagy tiltása (true/false)
- `OAuth__Authority`: Az OpenID Connect hitelesítő URL (pl. https://sts.windows.net/{TENANT-ID}/ az Azure AD esetén)
- `OAuth__ClientId`: Az identitásszolgáltató által kiosztott client ID
- `OAuth__ClientSecret`: Az identitásszolgáltató által kiosztott client secret
- `OAuth__DisplayName`: Opcionális megjelenítendő név az OIDC bejelentkezési gombon és az automatikus átirányítási oldalon (pl. `PocketID SSO`). Ha elmarad, az általános "Login with OAuth" felirat kerül alkalmazásra.
- `OAuth__ClientScopes__0`: Az első kért scope az identitásszolgáltatótól (openid)
- `OAuth__ClientScopes__1`: A második kért scope az identitásszolgáltatótól (profile)
- `OAuth__ClientScopes__2`: A harmadik kért scope az identitásszolgáltatótól (email)
- `OAuth__ResponseMode`: Az engedélyezési kérés opcionális válaszmódja (`query`, `fragment` vagy `form_post`). Az alapértelmezett a `form_post`, az ASP.NET Core alapértelmezett értéke. Állítsa `query` értékre olyan szolgáltatók esetén, amelyek nem támogatják a `form_post` funkciót, mint például a Synology SSO Server. Lásd a [Provider Compatibility](OIDC_Implementation.md#provider-compatibility) részt.
- `OAuth__AutoApproveUsers`: Az új OIDC felhasználók automatikus jóváhagyása manuális admin jóváhagyás nélkül (true/false). Az alapértelmezett érték `false`.

#### Felhasználói Provisioning Beállítások {#user-provisioning-settings}
- `OAuth__AutoApproveUsers`: Az új OIDC felhasználók automatikus jóváhagyása manuális admin jóváhagyás nélkül (true/false). Az alapértelmezett érték `false`. Ha engedélyezve van, az OIDC szolgáltatón keresztül hitelesített felhasználók azonnal aktiválódnak és hozzáférhetnek az alkalmazáshoz. Ha letiltva van (alapértelmezett), az új OIDC felhasználók inaktív állapotban kerülnek létrevetésre, és manuális admin aktiválást igényelnek. Részletes információért lásd az [Auto-Approve OIDC Users](OIDC_Implementation.md#auto-approve-oidc-users) részt.
- `OAuth__AdminEmails__0`, `OAuth__AdminEmails__1`, stb.: Az e-mail címek, amelyek automatikusan adminisztrátorként kerülnek létrevetésre (provisioning). Az ezekkel az e-mail címekkel rendelkező felhasználók az első OAuth bejelentkezés során aktív adminisztrátorként kerülnek létrevetésre, megkerülve a normál jóváhagyási folyamatot. Az e-mail címek összehasonlítása nem érzékeny a kis/nagybetű különbségre.

#### Jelszó nélküli Bejelentkezési Beállítások {#passwordless-login-settings}
- `OAuth__DisablePasswordLogin`: A felhasználónév/jelszó bejelentkezés letiltása (true/false). Az alapértelmezett érték `false`. Ha engedélyezve van, a jelszó formájú mező el van rejtve, **és** a szerver minden jelszó POST kérést elutasít, így csak az OAuth bejelentkezés áll rendelkezésre. Ehhez `OAuth__Enabled=true` szükséges. Ha az OAuth letiltva van, ez a beállítás nem hatással.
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

Bár az alkalmazáshoz HTTPS-sel ellátott reverse proxy útján valóHozzáférés a cél, konfigurálhatja a Kestrel web szervert SSL/TLS tanúsítványok használatára is. Ez végpont-végre néző titkosítást biztosít a reverse proxy és az alkalmazás konténer között.

### Konfigurációs lépések {#configuration-steps}

1. **Generáljon vagy szerezzen be egy SSL tanúsítványt** PFX formátumban (pl. `localhost.pfx`)

2. **Adja hozzá az alábbi környezeti változókat** a `mailarchive-app` szolgáltatáshoz a `docker-compose.yml` fájlban:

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

5. **Helyezze el a tanúsítvány fájlját** (pl. `localhost.pfx`) a gazdán a `./certs` könyvtárban.

### Környezeti változók magyarázata {#environment-variable-explanations}

- `Kestrel__Endpoints__Http__Url`: HTTP endpoint URL (alapértelmezett: http://0.0.0.0:5000)
- `Kestrel__Endpoints__Https__Url`: HTTPS endpoint URL (alapértelmezett: https://0.0.0.0:5001)
- `Kestrel__Endpoints__Https__Certificate__Path`: Az elérési út a PFX tanúsítvány fájljához a konténeren belül
- `Kestrel__Endpoints__Https__Certificate__Password`: Jelszó a PFX tanúsítvány fájljához

> 💡 **Megjegyzés**: Ez a konfiguráció opcionális. Ha HTTPS-sel ellátott reverse proxyt használ (ajánlott), akkor a reverse proxy és az alkalmazás közötti kommunikáció HTTP maradhat. Azonban érzékeny környezetben a maximális biztonság érdekében érdemes lehet a Kestrelnél is engedélyezni a HTTPS-t az egész kommunikációs útvonal titkosítása érdekében.

## 🔑 Titkok kezelése a termeléshez {#secrets-management-for-production}

A biztonságérzékeny adatok, például az adatbázis jelszavak, adminisztrátori hitelesítési adatok és az OAuth client secret-ek közvetlen hardkodálása a `docker-compose.yml` fájlba biztonsági kockázatot jelent, különösen, ha a fájl bekerül a verziókezelésbe. A javasolt megközelítés ezeknek az értékeknek a külsőre helyezése egy `.env` fájlba, amelyet a Docker Compose automatikusan betölt.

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

**Fontos**: A Docker Compose automatikusan beolvassa a `.env` fájlt ugyanabból a mappából — **nem** kell manuálisan hivatkoznia rá. A `.env` fájlban definiált összes változó elérhető a `docker-compose.yml` fájlban a `${VARIABLE_NAME}` szintaxis révén.

### 🐳 Adaptált `docker-compose.yml` {#adapted-docker-composeyml}

A telepítési lépésekben szereplő `docker-compose.yml`-at úgy kell módosítani, hogy a hardkodált titkok helyett helyőrzőket használjon:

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

Hozzon létre egy `.env.example` fájlt a tárhelyében (repository), amely sablonként szolgál más adminisztrátorok számára. Ez tartalmaz helyőrző értékeket és dokumentációt, de **nem tartalmaz valódi titkokat**:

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

- **Használja a `.env.example`-ot sablonként**
- **Állítson be szigorú fájlengedélyeket** — Korlátozza a hozzáférést a `.env` fájlhoz:
  ```bash
  chmod 600 .env
  ```
- **Használjon erős jelszavakat** — Generáljon hosszú, véletlenszerű jelszavakat (legalább 16 karakterrel), betűkkel, számokkal és speciális karakterekkel keverve.
- **Korlátozza a `.env` fájl elérését** — Csak a Docker Compose-t futtató felhasználónak should legyen olvasási jogosultsága a `.env` fájlhoz.

## 🔒 Biztonsági megjegyzések {#security-notes}

- Használjon erős jelszavakat, és değiştirje az alapértelmezett hitelesítő adatokat. A jelszavak legalább 12 karakter hosszúak powinak lenniük, és tartalmazniuk kell nagybetűket, kisbetűket, számokat és speciális karaktereket. Kerülje a gyakori szavak vagy könnyen kitalálható információk használatát.
- Ügyeljen a HTTPS implementációra reverse proxy segítségével a termelési környezetben.
- A PostgreSQL adatbázis rendszeres biztonsági mentése javasolt. A részletes mentési és visszaállítási folyamatokért lásd a [Backup and Restore Guide](BackupRestore.md) dokumentációt.
