# 🛠️ Mail Archiver beállítási útmutató {#mail-archiver-setup-guide}

[← Vissza a dokumentáció indexéhez](index.md)

## 📋 Áttekintés {#overview}

Ez az útmutató részletes utasításokat nyújt a Mail Archiver alkalmazás Docker Compose használatával történő beállításához.

## 🛠️ Előfeltételek {#prerequisites}

- [Docker](https://www.docker.com/products/docker-desktop)
- [Docker Compose](https://docs.docker.com/compose/install/)

## 🚀 Telepítési lépések {#installation-steps}

1. Telepítse a rendszer előfeltételeit.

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

3. Szerkesztse az adatbázis konfigurációját a `docker-compose.yml` fájlban, és állítson be biztonságos jelszót a `POSTGRES_PASSWORD` változóban és a `ConnectionString` területen.

4. Ha hitelesítést szeretne használni (ami erősen javasolt), határozzon meg egy `Authentication__Username` és `Authentication__Password` értéket, amelyet az admin felhasználó használ.

5. A `TimeZone__DisplayTimeZoneId` környezeti változót állítsa az Ön által preferált időzónára (alapértelmezett: "Etc/UCT"). Bármilyen IANA időzóna azonosítót használhat (pl. "Europe/Berlin", "Asia/Tokyo").

6. Opcionálisan konfigurálhatja a `Logging__LogLevel` környezeti változókat az alkalmazás naplózási részletességének szabályozására. Tekintse meg az alábbi Logging Settings részt az elérhető lehetőségekről.

7. Konfiguráljon egy választott reverse proxy-t https és hitelesítéssel az alkalmazáshoz való hozzáférés biztonságosítására. 

> ⚠️ **Figyelem**: Maga az alkalmazás nem biztosít titkosított hozzáférést https keresztül! Ezt egy reverse proxy segítségével kell beállítani!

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
   - Mentés és az archiválás megkezdése!
   - Ha szeretné, hozzon létre egyéb felhasználókat, és rendeljen hozzájuk fiókokat.

## 📚 Környezeti változók magyarázata {#environment-variable-explanations}

### 🗄️ Adatbázis-kapcsolat {#database-connection}
- `ConnectionStrings__DefaultConnection`: A PostgreSQL adatbázishoz való csatlakozási kulcs (connection string). A `Host`, `Database`, `Username` és `Password` értékeket szükség szerint módosítsa.

### 🔐 Hitelesítési beállítások {#authentication-settings}
- `Authentication__Username`: Az admin fiók felhasználóneve.
- `Authentication__Password`: Az admin fiók jelszava.
- `Authentication__SessionTimeoutMinutes`: A munkamenet lejárati ideje perces egységben. Ez a nem tartós (non-persistent) bejelentkezési cookie-re vonatkozik; azok a felhasználók, akik bepipálják az **Remember Me** opciót a bejelentkezési űrlapon, helyette egy fix 7 napig érvényes tartós cookie-t kapnak. See [User Management → Remember Me](UserManagement.md#staying-signed-in-the-remember-me-checkbox).
- `Authentication__CookieName`: A hitelesítési cookie neve.
- `Authentication__CookieSameSite`: A hitelesítési, munkamenet (session) és CSRF védelem cookie-k SameSite attribútumának konfigurálása. Érvényes értékek:
  - `Strict` (alapértelmezett): Maximális biztonság. A cookie-k csak azonos oldal (same-site) kérések során kerülnek elküldésre. Ez problémákat okozhat, ha külső linkekről navigálnak az alkalmazásba (pl. egy másik weboldalról kattintanak egy linkre), mivel a meglévő munkamenet nem lesz felismerhető.
  - `Lax`: Ajánlott reverse proxy használata esetén. A cookie-k a legfelső szintű navigációk (top-level navigations) és az azonos oldal (same-site) kérések során is elindulnak, lehetővé téve a felhasználók számára, hogy külső linkeken keresztül is elérjék az alkalmazást a POST kérések CSRF védelmének megőrzése mellett.
  - `None`: A cookie-k minden kérés során elindulnak. HTTPS-t és a `Secure` attribútumot igényel. Csak akkor használja, ha specifikus webhelyen keresztüli (cross-site) követelményei vannak, és értékeli a biztonsági következményeket.

### 🔌 REST API Beállítások {#rest-api-settings}
Az opcionális, olvasható REST API alapértelmezetten **letiltva van**. A teljes útmutatóhoz tekintse meg a [REST API guide](API.md) dokumentációt.
- `Api__Enabled`: A master kapcsoló a olvasható REST API-hoz (alapértelmezetten `false`). Ha `false`, minden `/api/*` útvonal `404` értéket ad vissza.
- `Api__AllowAttachmentDownloads`: Engedélyezi a csatolmányok bájtokának letöltését az API-n keresztül (alapértelmezetten `true`). Ha `false`, a csatolmány végpont `403` értéket ad vissza.
- `Api__AllowMessageDownloads`: Engedélyezi a teljes üzenetek letöltését az API-n keresztül, mind az újrabetöltött `/eml`, mind az eredeti `/raw` formátumban (alapértelmezetten `true`). Ha `false`, mindkét végpont `403` értéket ad vissza. Egy teljes üzenet magával viszi a csatolmányait, ezért **mind** ez a kapcsoló, mind a `Api__AllowAttachmentDownloads` beállítónak `true` kell lennie; bármelyik kikapcsolása mindkét végpontot letiltja.
- `Api__EnableSwaggerUi`: A Swagger UI elérhető a `/apidocs` oldalon, az OpenAPI dokumentum pedig a `/apidocs/spec/v1.json` oldalon (alapértelmezetten `true`). Mindkettőhez bejelentkezett böngésző-ügyeldés szükséges.
- `Api__DefaultPageSize`: Az alapértelmezett oldalszám a listázó végpontokhoz, ha nincs megadva (alapértelmezetten `20`).
- `Api__MaxPageSize`: A maximum megengedett oldalszám; a nagyobb kéréseket korlátozzuk (alapértelmezetten `100`).
- `Api__RateLimitPerMinute`: Fix ablakos kéresek költségvetése API-kulcsonként percenként (alapértelmezetten `120`).

### 🤖 MCP Server Beállítások {#mcp-server-settings}
Az opcionális MCP (Model Context Protocol) szerver ugyanazt a csak olvasható e-mail hozzáférést biztosítja az AI ügynökök számára a Streamable HTTP transzpor 통한 a REST API-hoz hasonlóan. Ez **alapértelmezés szerint le van kapcsolva**. A teljes referenciához tekintse meg az [MCP guide](MCP.md) dokumentációt. Az MCP ugyanazokat az API kulcsokat használja, mint a REST API (`ma_...` bearer tokenek), valamint ugyanazt a felhasználónkénti fiók-hozzáférési korlátozást.
- `Mcp__Enabled`: A MCP szerver fő kapcsolója (alapértelmezett `false`). Ha `false`, akkor a `/mcp` végpont `404` értéket ad vissza.
- `Mcp__AllowAttachmentDownloads`: Engedélyezi, hogy a `get_attachment` eszköz csatolmányбайt adjon vissza (alapértelmezett `true`). Ha `false`, az eszköz hibát ad vissza.
- `Mcp__DefaultPageSize`: Az `search_emails` által használt alapértelmezett oldalméret, ha a hívó elhagyja a `pageSize` paramétert (alapértelmezett `20`).
- `Mcp__MaxResults`: A `search_emails` oldalméretének felső határa; a nagyobb értékeket korlátozzák (alapértelmezett `100`).
- `Mcp__MaxAttachmentBytes`: Maximális csatolmány méret (byte-ban), amelyet a `get_attachment` eszköz inline base64 formátumban ad vissza; a nagyobb csatolmányokat elutasítjuk (alapértelmezett `10000000` ≈ 10 MB).
- `Mcp__AllowMessageDownloads`: Engedélyezi, hogy a `get_email_eml` és `get_email_raw` eszközök teljes üzeneteket adjanak vissza (alapértelmezett `true`). Ha `false`, az eszközök hibát adnak vissza. Egy teljes üzenet magával viszi a csatolmányait, ezért **mind** ez a kapcsoló, **mind** az `Mcp__AllowAttachmentDownloads` értékének `true` kell lennie; bármelyik kikapcsolása mindkét eszközt lekapcsolja.
- `Mcp__MaxMessageBytes`: Maximális üzenetméret (byte-ban), amelyet a `get_email_eml` és `get_email_raw` eszközök inline adnak vissza; a nagyobb üzeneteket elutasítjuk (alapértelmezett `10000000` ≈ 10 MB).
- `Mcp__RateLimitPerMinute`: Fix ablakos kérés-keret (request budget) API kulcsonként percenként (alapértelmezett `120`).

### 📨 MailSync Beállítások {#mailsync-settings}
- `MailSync__IntervalMinutes`: Az e-mailek szinkronizálása közötti intervallum percenként. Ez a globális alapértelmezett; minden fiók egyen individually felülírhatja azt a Létrehozás/Szerkesztés oldalon (hagyja üresen a megmaradásához).
- `MailSync__FullSyncIntervalHours`: Opcionális globális alapértelmezett az automatikus teljes újraszinkronizálásokhoz, órában kifejezve. Ha nincs beállítva (az alapértelmezett), nem fut automatikus teljes szinkronizálás, hacsak nincs beállítva egy fiókonkénti `FullSyncIntervalHours` érték a Létrehozás/Szerkesztés oldalon. A fiókonkénti értékek felülírják ezt a globális alapértelmezettet.
- `MailSync__TimeoutMinutes`: Fiókonkénti szinkronizálási timeout percenként. Egy szinkronizálás, amely tovább tart, a következő üzenet határonál megáll, megőrzi a checkpointjeit, és a következő futtatáskor folytatja; a feladatot `Timed Out`-ként jelzi, és a `LastSync` nem halad előre. Csak a tervezett szinkronizálásokra vonatkozik; a fel{{\text{UI}}}}ből indított szinkronizálás (manuális szinkronizálás vagy teljes újraszinkronizálás) timeout nélkül fut. A `0` (az alapértelmezett) vagy bármely nem pozitív érték azt jelenti, hogy nincs timeout. Frissítés előtt ellenőrizze az értéket, ha nagy postalakları szinkronizálása történik. Lásd: [Synchronization.md](Synchronization.md#-stopping-a-sync-early).
- `MailSync__ConnectionTimeoutSeconds`: Az IMAP kapcsolatok egyesítésési timeout ideje másodpercekben.
- `MailSync__CommandTimeoutSeconds`: Az IMAP parancsok parancscsoport-timeout ideje másodpercekben.
- `MailSync__AlwaysForceFullSync`: Arról, hogy mindig kényszerítsen-e teljes szinkronizálást (true/false).
- `MailSync__IgnoreSelfSignedCert`: Arról, hogy figyeljen-e el az önmagában aláírt tanúsítványokat (true/false).
- `MailSync__MaxConcurrentSyncs`: Hány fiók szinkronizálása futhat egyszerre. Alapértelmezett `1` (szekvenciális, háttáttal kompatibilis). Az ükemlő (scheduler) akkor tölti vissza a helyeket, amint azok felszabadulnak, nem pedig egy egész batch megvárására, így egy lassú postalakár már nem tartja vissza a többi folyamatot. Növelje a több fiók egyidejű szinkronizálásához — vegye figyelembe a szolgáltató sebességhatárainak (rate limits) és a helyi erőforrás-használat korlátait. Lásd: [Synchronization.md](Synchronization.md#-how-accounts-are-scheduled).
- `MailSync__InterAccountDelaySeconds`: Opcionális csúszó késleltetés (stagger delay) másodpercekben, amelyet minden fiók szinkronizálási feladat végén alkalmaznak. Alapértelmezett `0` (nincs késleltetés). Hasznos a hirtelen indulások (burst-starts) elkerülésére, amikor `MaxConcurrentSyncs > 1`.
- `MailSync__MaxIssuesPerKind`: Hány olyan problémát emlékezik meg egy szinkronizálási feladat minden típusból a fiók oldalon. A hibás mappák, a hiányzó mappák és a hibás üzenetek külön költségvetésben szerepelnek, így egy típusú probléma tömegléte nem tudja átárnyítani a többi típusét; a keret túlmutató bármi csak számlálásra kerül, nem pedig tárolásra. Alapértelmezett `20`. Az `0` kikapcsolja a részletezést, és csak a számlálókat hagyja meg. Lásd: [Synchronization.md](Synchronization.md#-observing-the-sync).
- `MailSync__GlobalExcludedFolders__<n>`: Mely mappák kerülnek ki a szinkronizálásból **minden** fiók esetében, a fiók saját kizárási listáján felül. Alapértelmezettként üres, így a meglévő beállítások nem változnak. A két lista **adódó** (additive) — egy mappa akkor kerül elkerülésre, ha bármelyik lista alapján megfelel — és mindkettő ugyanazokat a szabályokat használja: pontos egyezés a teljes útvonalon, pontos egyezés a mappa nevén, útvonali suffix egyezés (így `Drafts` is megfelel `INBOX/Drafts` és `INBOX.Drafts` esetén), és minden, ami a mappa alatt található, amennyiben `MailSync__ExcludeSubfolders` be van kapcsolva. A keresés törvényszeresen nem figyeli a kis/nagybetű különbséget. Hasznos, amikor sok postalakárt importálunk ugyanazon a szerveren, ahol az alternatíva minden fiókra azonos kizárási lista karbantartása lenne. Alapértelmezettként nincs kizárt mappa; ami érdemes listázni, az a szerverről és annak nyelvéről függ. Példa egy postalakár-fánra, amely tartalmaz naptár- és kontakt mappákat is:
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
- `MailSync__ExcludeSubfolders`: Arról, hogy egy kizárási bejegyzés a megnevezett mappa alatti mappákat is lefeddel-e. Ez egyaránt a fiókonkénti listára és a telepítés alatti globális listára is vonatkozik, valamint mindkét szolgáltatóra. Alapértelmezett `false`, ami a beállítás létezése előtti viselkedést követi: egy bejegyzés `Deleted Items` csak azt a mappát fedezi le, és egy fa tör可以用 a tárolóból a gyökér és minden alatta lévő mappa megnevezésével. Állítsa `true`-re, hogy egy bejegyzés a gyökér alatti fát is lefedjen — egy `Deleted Items` bejegyzés ekkor `Deleted Items/2024` és az ág többi része esetén is távol tartja a tárolótól. A szabály az útvonal-elválasztónál rögzül, így egész mappákat vesz igénybe, és soha nem egy név részét: `Archive` lefedi a `Archive` és a `Archive/Team` elemeket, és érintetlenül hagy egy `Team Archive Review` nevű mappát. A `.` is elisméthető elválasztóként, ugyanúgy, ahogy a suffix szabály is kezeli azt.

### 📧 Eredeti üzenetek tárolási beállításai {#original-message-storage-settings}

Alapértelmezés szerint az archívum csak az e-mail feldolgozott részeit tárolja, így egy exportált `.eml` egy rekonstrukció: az átviteli kódolások (transfer encodings), a MIME határértékek (MIME boundaries) és a fejléc-összehajtások (header folding) eltérhetnek a megérkezett üzenettől, a DKIM aláírások pedig már nem ellenőrizhetőek. `RawMessages:Enabled` esetén az eredeti, teljes üzenet is tárolásra kerül.

| Paraméter | Alapértelmezett | Cél |
|-----------|---------|---------|
| `RawMessages__Enabled` | `false` | Minden új archivált e-mail eredeti példányának tárolása. |
| `RawMessages__Storage` | `postgres` | Hol tárolódnak a byte-ok: `postgres` vagy `filesystem`. |
| `RawMessages__MaxMessageSizeMb` | `50` | A nagyobb üzenetek az eredeti változat nélkül kerülnek archiválásba. `0` = nincs korlát. |
| `RawMessages__IncludeGraph` | `true` | Microsoft 365 (Graph) fiókok esetén is az eredeti üzenetek tárolása. |
| `RawMessages__FileSystem__BasePath` | `RawMessages` | Az üzenetfájlok könyvtára. Dockerben felszerelt (mounted) volumenre kell mutasson. |
| `RawMessages__FileSystem__ShardDepth` | `2` | A könyvtár mélysége, amelyre az e-mail id szét van osztva. |
| `RawMessages__FileSystem__VerifyChecksumOnRead` | `true` | A SHA-256 ellenőrzése minden letöltéskor. |
| `RawMessages__FileSystem__OrphanCleanupEnabled` | `true` | Az olyan üzenetfájlok törlése, amelyekre már nincs hivatkozás. |
| `RawMessages__FileSystem__OrphanCleanupIntervalHours` | `24` | Mennyi gyakorisággal fut ez a tisztító folyamat. |
| `RawMessages__FileSystem__OrphanCleanupGraceHours` | `24` | Ebbennél fiatalabb fájlok soha nem kerülnek törlésre. |
| `RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds` | `300` | Késleltetés az indítás utáni első tisztítás előtt, hogy az éppen írás alatt lévő importálás ne kerüljön törlésre. |

!!! warning "A fájlrendszer backendnek szüksége van felszerelt volumenre"
    A `RawMessages__Storage=filesystem` beállítás esetén az üzenetfájlok aຖານadat (database) outside helyen vannak.
    Bind mount nélkül a konténer írható rétegében (writable layer) maradnak, és a következő konténer újrakreálásakor elvesznek, míg az adatbázis sorai megmaradnak. A könyvtárat az adatbázis mentésével (database dump) együtt biztonságba mentse!

Lásd a **[Original Message Storage](RawMessages.md)** részt a teljes leírásért: hol érhető el az eredeti üzenet, a tároló backendek, hogyan lehet a meglévő üzeneteket `--migrate-raw-storage` segítségével mozgatni közöttük, és mit kell biztonságba menteni.

### 📈 Monitoring Beállítások {#monitoring-settings}

| Paraméter | Alapértelmezett | Cél |
|-----------|---------|---------|
| `Health__SyncStaleMinutes` | `0` | Ebbe a határértéknél idősebb engedélyezett fiókok `/api/v1/health` jelentést `Degraded`. A `0` kikapcsolja a ellenőrzést. |
| `Metrics__Enabled` | `false` | A Prometheus metrik endpoint és annak frissítési ciklusának engedélyezése. |
| `Metrics__RefreshMinutes` | `5` | Mennyire gyakran épül fel újra a metrikák pillanatképe. Az 1 alatti értékeket 1-re emelisz. |

Az egészségügyi (health) és metrik endpointekhez admin API kulcs és `Api__Enabled=true` szükséges. A konténer saját liveness ellenőrzése hitelesítés nélküli, és nem igényel konfigurációt. Lásd: **[Health and Metrics](Monitoring.md)** az endpointek, a metrika nevek, a Prometheus konfiguráció és a Docker health check miatt.

### 📤 BatchRestore Beállítások {#batchrestore-settings}
- `BatchRestore__AsyncThreshold`: Az e-mailek száma, amely aszinkron feldolgozást indít.
- `BatchRestore__MaxSyncEmails`: A szinkron feldolgozáshoz használandó e-mailek maximális száma.
- `BatchRestore__MaxAsyncEmails`: Az aszinkron feldolgozáshoz használandó e-mailek maximális száma.
- `BatchRestore__SessionTimeoutMinutes`: A batch restore session timeout perces értéke.
- `BatchRestore__DefaultBatchSize`: Az e-mail műveletek alapértelmezett batch mérete.

### 🏢 Tenant Management Settings {#tenant-management-settings}
- `TenantManagement__MaxSelectedMailboxes`: A single Tenant Management művelet során hozzáadható postalakások maximális száma. Az alapértelmezett érték `1000`. Növelje ezt nagyon nagy tenant esetén, vagy csökkentse a véletlen tömeges importok megelőzése érdekében. Ha a limite vượtül, a művelet hibával kerül elutasításra, és semmilyen fiók nem jön létre. További részletekért lásd a [M365 Tenant Import Guide](M365TenantImport.md) dokumentációt.

### 🐄 Mailcow Beállítások {#mailcow-settings}
- `Mailcow__MaxSelectedMailboxes`: A Mailcow egyetlen aktiválási futtatása során létrehozható postafiókok maximális száma. Az alapértelmezett érték `1000`. Csökkentse ezt a véletlen tömeges létrehozás megelőzése érdekében, vagy növelje a nagy példányok esetén. Ha a limite vượt wordt, nem kerülnek létre fiókok. See [Mailcow Instances](Mailcow.md) a részletekért.
- A Mailcow integráció emellett megköveteli a `Security__CredentialEncryptionKey` használatát (lásd [Security Settings](#-security-settings)). Egy példány csatlakoztatása és a postafiókok aktiválása is elutasításra kerül, amíg a hitelesítési adatok titkosítása (credential encryption) nincs engedélyezve, így az API kulcs és a generált alkalmazásjelszavak soha nem tárolhatók szöveges formátumban.
- Kibходя (Outbound) hozzáférés szükséges a Mailcow HTTPS API-hoz és az IMAP hosthoz TLS felett (általában a `993` porton keresztül).

### 📦 BatchOperation Beállítások {#batchoperation-settings}
- `BatchOperation__BatchSize`: Az e-mail műveletek batch mérete.
- `BatchOperation__PauseBetweenEmailsMs`: Az egyes e-mailek közötti szünet millisekundokban.
- `BatchOperation__PauseBetweenBatchesMs`: A batchok közötti szünet millisekundokban.

### 📤 Offload Beállítások {#offload-settings}
A [date-windowed offload](Offload.md) beállításai. Az alapértelmezett értékek visszaállítják az alkalmazás korábbi viselkedését, így az olyan telepítések, amelyek nem konfigurálják ezt a szakaszt, nem érintettek.
- `Offload__MaxConcurrentJobs`: Hány visszaállítási (restore) vagy offload feladat futhat egyszerre. Az alapértelmezett érték `1`, ami megőrzi a feladatsor (job queue) által eddig alkalmazott szigorúan szériális feldolgozást. ESE értéktől függetlenül céllevélbOxonként legfeljebb egy feladat futhat.
- `Offload__PrefetchMaxMessages`: A felső határ arra vonatkozóan, hogy hány üzenet indexelhető egy céllevélbOxból a duplikáció detektálása érdekében. Az alapértelmezett érték `500000`. E felett a ellenőrzés egyetlen mappára szűkül, és logolja, hogy a lefedettség csökkent.
- `Offload__ExcludedSourceFolders__0`, `__1`, ...: Forrásmappák, amelyeket soha nem offloadolunk, a nevek átnevezése előtt kerülnek összevetésre, és tartalmazzák az almappákat is. Alapértelmezés szerint üres.
- `Offload__FolderRenameMap__<SourceFolder>`: Egy forrásmappapálya első részeit írja át, például: `Offload__FolderRenameMap__Sent Items=Sent`. Alapértelmezés szerint üres.
- `Offload__MarkAsSeen`: A hozzáfüggött levelek jelölése olvashatónak-e. Az alapértelmezett érték `true`, ami megegyezik a meglévő visszaállítási (restore) viselkedéssel.

Mindkét mappa beállítás szándékosan üres: a mappák átírása vagy törlése kérés nélkül meglepetés lenne mindenki számára, aki már használja a visszaállítási (restore) folyamatot. Így egy konfiguráció nélküli futtatás mindent migrál, a spam mappákat is beleértve, és létrehoz egy második speciális mappák készletet a célmappák mellett.

### 📊 Sávszélesség-követési beállítások {#bandwidth-tracking-settings}
- `BandwidthTracking__Enabled`: Engedélyezi vagy kikapcsolja a sávszélesség-követést az IMAP sebességkorlátozás kezeléséhez (true/false). Az alapértelmezett érték `false`. Ha engedélyezve van, a rendszer fiálonként követi a sávszélesség-használatot, és szüneteltetheti a szinkronizálást, ha elérkezik a szolgáltató korlátai. See [Rate Limit Handling](RateLimitHandling.md) a részletes információkért.
- `BandwidthTracking__DailyLimitMb`: Napi letöltési limit megabytegekben, fiálonként. Az alapértelmezett érték `25000` (25 GB). A sávszélesség-korlátozással rendelkező szolgáltatóknál állítsa ezt a sebességkorlátuknak megfelelően (pl. `2500` az ~2500 MB napi limitrel rendelkező szolgáltatóknál). A rendszer szünetelteti a szinkronizálást, ha ez a limit elérhetővé válik.
- `BandwidthTracking__WarningThresholdPercent`: A napi limit százaléka, amelynél figyelmeztető üzenetek kerülnek naplózásra. Az alapértelmezett érték `80`. Amikor a sávszélesség-használat eléri ezt a százalékot, figyelmeztetések kerülnek a naplóba, hogy segítsék a közelgő korlátozások nyomon követését.
- `BandwidthTracking__PauseHoursOnLimit`: Az órák száma, amennyire a szinkronizálás szünetel, ha elérkezik a napi limit. Az alapértelmezett érték `24`. Ezen időszak után a limit flag automatikusan törlődik, és a szinkronizálás folytatódik.
- `BandwidthTracking__TrackUploadBytes`: A feltöltési sávszélesség nyomon követése is szükséges-e (true/false). Az alapértelmezett érték `false`. A legtöbb IMAP szolgáltató csak a letöltéseket korlátozza, így ez általában nem szükséges.

### 🎯 Kiválasztási beállítások {#selection-settings}
- `Selection__MaxSelectableEmails`: Az e-mailek maximális száma, amely egyszerre kiválasztható.

### 👁️ Beállítások megtekintéséhez (Adatvédelem és megjelenítés) {#view-settings-privacy-display}
- `View__DefaultToPlainText`: A privát szféra védelmére és a nyomon követés megelőzésére szolgáló alapértelmezett e-mail nézet módját szabályozza (true/false). Az alapértelmezett érték `false`.
  - Ha `true` értékre van állítva: Az e-mailek alapértelmezés szerint plain-text nézetben nyílnak meg, megakadályozva a nyomon követési pixel, külső képek és web-beaconok automatikus betöltését. Ez azoknak a felhasználóknak ajánlott, akik aggódnak az e-mail nyomon követése és az adatvédelem miatt.
  - Ha `false` értékre van állítva: Az e-mailek alapértelmezés szerint HTML nézetben nyílnak meg, megjelenítve a formázott e-mailt képekkel és stílusokkal.
  - A felhasználók az e-mail részleteinek oldalán található gombbal váltogathatnak az HTML és a plain-text nézetek között (csak akkor látható, ha mindkét formátum elérhető).
  - A "Full View" link tiszteledi az aktuálisan kiválasztott nézet módot.

- `View__BlockExternalResources`: Megblokkolja a külső erőforrásokat (távoli képek, külső CSS, külső szkriptek, web betűtípusok stb.) az HTML e-mail nézetekben a nyomon követés megelőzése és az adatvédelem javítása érdekében (true/false). Az alapértelmezett érték `false`.
  - Ha `true` értékre van állítva: A külső erőforrásokat kiszűrik az HTML e-mailek megjelenítésekor. Csak az inline tartalmak és a data URI-k (beleértve a `cid:` hivatkozásokon keresztül elérhető inline csatolmányokat) jelennek meg.
  - Ha `false` értékre van állítva: Az HTML e-mailek az összes eredeti külső erőforrásukkal együtt jelennek meg.
  - **Fontos**: Ez a beállítás csak az e-mail **megjelenítésére** vonatkozik. Az archivált e-maileket teljesen változatlanul tároljuk az adatbázisban, az összes eredeti tartalom megőrzésével.
  - A blokkolt erőforrások közé tartozik:
    - Távoli képek (nyomon követési pixel, szervereken tárolt külső képek)
    - Külső CSS stíluslapok
    - Külső betűtípusok @font-face használatával
    - Külső CSS importálások @import használatával
    - Külső háttérképek
  - Engedélyezett erőforrások:
    - data: URI-ként beágyazott inline képek
    - cid: URI-n keresztül hivatkozott inline csatolmányok
    - Inline CSS stílusok és style tagek
  - Ez a beállítás függetlenül működik a `DefaultToPlainText` beállítástól, és extra adatvédelmi réteget biztosít az HTML e-mailek megtekintésekor.

### 📊 Dashboard Settings {#dashboard-settings}

- `Dashboard__ShowDirectionSplits`: Azt jelzi, hogy a számláló kártyák tartalmazzák-e a beérkező és kimenő részeket, az fiókkártya pedig tartalmazza-e a különböző domainok számát. Az alapértelmezett érték `true`. Ha `false` értékre állítjuk, ezek a számok nem számolódnak ki, hanem egyszerűen megjelennek: a számlálók egy sima értéket olvasnak ki, a csatolmányok számlálója pedig leáll a levélhez való kapcsolódásról, ami az egyetlen lekérdezés, amit ezek a részek tesznek.
- `Dashboard__SelectablePeriods`: Azt jelzi, hogy a dashboard diagramok kínálnak-e fel felbontást, egy időszakot és nyilván\%), hogy azt mozgatni lehessen. Az alapértelmezett érték `true`. Ha `false` értékre állítjuk, a diagramok az utolsó tizenkét hónapot mutatják havi bontásban és az egész archívum küldőit; a diagram végpontja úgy válaszol, mintha a paraméter nem is létezne, és a leghitelesebb küldési dátumot nem keresi fel.
- `Dashboard__CacheSeconds`: Mennyi ideig tárolják a kiszámított dashboard statisztikákat (összesen a beérkező és kimenő bontással, fiókonkénti számok, a diagram sorozatok, leggyakoribb küldők, legutóbbi e-mailek, adatbázis mérete) a szerver memóriában lévő gyorsítótárában (in-memory cache). Az alapértelmezett érték `60` másodperc. Ha `0` értékre állítjuk, a gyorsítótárazás kikapcsolódik, és a statisztikákat mindig újra kell számolni. A felbontás és az időszak minden egyes diagramválasztása külön kerül gyorsítótárazásra, így egy olyan dashboard, amely vált a választások között, minden választáshoz egyetlen bejegyzést tart meg. A magasabb értékek csökkentik az adatbázis terhelését nagy környezetekben, de cserébe aktuálisabb számok helyett régebbi adatokat mutatnak. A szinkronization állapot jelzések, a tárolási értékek és a legutóbbi e-mailek listája mindig élőben kerülnek lekérése, és nem érintik ez a gyorsítótár.
- `Dashboard__RefreshIntervalMinutes`: Milyen gyakran számolja újra a `DashboardStatsRefreshService` háttérszolgáltatás a költséges dashboard aggregációkat (összesen a beérkező és kimenő bontással, fiókonkénti számok, a fiókok domainjeinek száma, az alapértelmezett diagram sorozat a leggyakoribb küldőkkel, adatbázis mérete) a `DashboardStatsCache` adatbázis táblázatba. Több millió e-mailt tartalmazó telepítéseknél a dashboard ezeket a készített értékeket olvassa ki a lekérdezési útvonal során az egész archívum aggregálása helyett, ami a ~10 másodperces első betöltést millisekunderre gyorsítja. A diagram végpontja a megadott alapértelmezett választást (hónapok egy éven keresztül, beérkező küldők, a jelenlegi időszak) ugyanabból az oszlopból válaszolja meg, így visszatérve az alapértelmezett nézetre az első megjelenítés számaiban látjuk az adatokat; minden egyéb választást a lekérdezéskor számol ki, és a fent említett memóriában lévő gyorsítótárban tárolja. Az alapértelmezett érték `15` perc. Ha `0` értékre állítjuk, a háttérfrissítés kikapcsolódik; ilyenkor a dashboard újra élőben számolja ki a statisztikákat (a fent említett memóriában lévő gyorsítótár továbbra is érvényes). A megjelenített értékek akár a konfigurált intervallummal elmaradhatnak a tényleges archív állapot mögött. Egy olyan sor, amelyet más `ShowDirectionSplits` vagy `SelectablePeriods` értékekkel számoltak ki, mint amelyek jelenleg érvényesek, nem kerül felhasználásra; a dashboard élőben számol tovább a következő frissítésig.

### 🔄 Jobs Settings {#jobs-settings}
- `Jobs__RefreshSeconds`: Mennyire gyakran töltődik újra a háttérfolyamatok (background jobs) oldala, amíg egy böngészőfül nyitva tartja azt. Az alapértelmezett érték `30` másodperc. Állítsa `0` értékre az automatikus újratöltés kikapcsolásához, így kézzel frissíthet. Minden újratöltés az összes nyolc munkaforrásból építi újra az oldalt, ezért sok fiókot tartalmazó telepítéseknél a hosszabb intervallum csökkenti a terhelést, amelyet minden nyitott fül megismétel.

### 🗃️ Npgsql Beállítások {#npgsql-settings}
- `Npgsql__CommandTimeout`: Az adatbázis-parancsok időtúllépési ideje másodpercekben.

### 📥 Feltöltési beállítások {#upload-settings}
- `Upload__MaxFileSizeGB`: A feltöltések maximális fájlmérete GB-ban.
- `Upload__KeepAliveTimeoutHours`: A feltöltések keep alive timeout értéke órában.
- `Upload__RequestHeadersTimeoutHours`: A request headers timeout értéke órában.

### 📂 Helyi importálási beállítások {#local-import-settings}
- `LocalImport__AllowedPaths__0`, `LocalImport__AllowedPaths__1`, stb.: A helyi könyvtárak fehérlistája, amelyből a CLI importálási parancsok (`--import-mbox`, `--import-eml`) fájlokat olvashatnak. Minden bejegyzés egy elérési út a konténeren belül. A Docker volume-ok segítségével valamelyik ezek közül egybe kell csatolnia az importálandó fájlokat. Alapértelmezett: `/data/import` (automatikusan `/app/uploads` értékre áll, ha nincs megadva).
  - Amikor a `docker exec` parancsot használja az importálási parancs futtatásához, a `--file` paraméteren keresztül megadott fájl elérési útnak az egyik engedélyezett úton belül kell lennie.
  - Ez a biztonsági intézkedés megakadályozza a tetszőleges fájlrendszer-hozzáférést a CLI parancsokból.
  - Különböző import forrásokhoz több elérési út is konfigurálható.
  - Részletes használati utasításokért lásd a [CLI parancsok](CLI.md) részt.

### 📬 SMTP Ingest Beállítások {#smtp-ingest-settings}
Az opcionális SMTP listener elfogadja egy upstream MTA által továbbított leveleket, és azokból a hozzáértett fiókokba archiválja őket. Alapértelmezetten le van kapcsolva, és soha nem küld leveleket. A hozzáértési szabályokért, a Mailcow journaling útmutatóért és a TLS-ért lásd a [SMTP Ingest guide](SmtpIngest.md) dokumentációt.
- `SmtpIngest__Enabled`: Bekapcsolja a listenert (alapértelmezett `false`).
- `SmtpIngest__Endpoints__0__Address`, `SmtpIngest__Endpoints__0__Port`, stb.: Figyelő socketek. Több végpont esetén ismételjük a blokkot. Alapértelmezett cím `127.0.0.1`, alapértelmezett port `2525`.
- `SmtpIngest__Endpoints__0__ImplicitTls`: `true` az első bytetól TLS-t vár (SMTPS); `false` tanúsítvánnyal STARTTLS-t kínál (alapértelmezett `false`).
- `SmtpIngest__Endpoints__0__CertificatePath`, `SmtpIngest__Endpoints__0__CertificatePassword`: PFX/PKCS#12 tanúsítvány és annak jelszava. Tanúsítvány nélkül a port sima szövegű (plain text).
- `SmtpIngest__MaxMessageSizeMb`: A legnagyobb elfogadott üzenet MB-ben (alapértelmezett `100`).
- `SmtpIngest__DefaultFolder`: A lementendő mappanev megnevezése az archivált e-mailnél (alapértelmezett `INBOX`).
- `SmtpIngest__AcceptUnknownRecipients`: `true` egy nem hozzáértett címzett otherwise elutasítja az üzenetet `250` válaszszal a DATA után; `false` a RCPT szintén elutasítja `550` hibaival (alapértelmezett `true`).
- `SmtpIngest__RequireAuthentication`, `SmtpIngest__Username`, `SmtpIngest__Password`: AUTH igénylése egyetlen konfigurált hitelesítéssel (alapértelmezett `false`). Minden végpontnak szüksége van tanúsítványra (`CertificatePath`): `AUTH` csak TLS felett érhető el, tanúsítvány nélkül pedig minden üzenet `530` hibaival utasításra kerül. Lásd a [Authentication needs TLS](SmtpIngest.md#authentication-needs-tls) részt.
- `SmtpIngest__DeliveryLogRetentionDays`: Napokban megadott korlást, amelynél a szállítási napló (delivery log) sorai törlődnek az adatbázis karbantartás során (alapértelmezett `30`, `0` megőrzi őket).

### 📄 CSV Import beállítások {#csv-import-settings}
- `CsvImport__MaxRows`: A single tömeges import során feldolgozott CSV sorok (postaboxok) maximális száma. Az alapértelmezett érték `5000`. Növelje ezt a értéket nagy implementációk esetén; csökkentse a hatást aຖານadat terhelésre egyetlen import futtatás során.
- `CsvImport__MaxFileSizeBytes`: A feltöltött CSV fájl maximális engedélyezett mérete (byte-ban). Az alapértelmezett érték `10000000` (10 MB). Szükség esetén igazítsa ezt az értéket az upload limiteihez.
- Lásd a [Account Import Guide](Account-Import.md) részletes használati utasításokat a CSV útján történő tömeges IMAP account importálásához.

### 📤 Audit Export Beállítások {#audit-export-settings}
A naplózási adatok exportálási oldalának beállításai (csak adminisztrátorok számára, a Logs oldalról elérhető). Az export egy ZIP csomagot generál a meglévő archívából, amely táblázatos tömegadatokat (INDEX.XML + CSV táblák + DTD) tartalmaz külső audit eszközök számára. A használati részletekért lásd a [Audit Data Export Guide](AuditExport.md) dokumentációt.
- `AuditExport__DataSupplierName`: Az "Data supplier name" űrlapmező alapértelmezett értéke, amely az exportált indexfájlban azonosítja a szervezeteit. Alapértelmezett: üres.
- `AuditExport__DataSupplierLocation`: Az "Data supplier location" űrlapmező alapértelmezett értéke (pl. székhely). Alapértelmezett: üres.
- `AuditExport__Comment`: A "Comment" űrlapmező alapértelmezett értéke, amely szabad szövegként kerül bele az exportált indexfájlba. Alapértelmezett: üres.
- `AuditExport__OutputDirectory`: Katalógus, ahová a generált ZIP fájlok kerülnek tárolásra. A relatív elérési utak az alkalmazás tartalom gyökeréhez viszonyítva kerülnek feloldásra. Alapértelmezett: `exports/audit`.
- `AuditExport__RetentionDays`: Napok száma, amely után a befejezett exportfájlokat a napi takarítás törli. Alapértelmezett: `30`.
- `AuditExport__MaxRangeYears`: Az export időszak kezdő- és végének maximális engedélyezett távolsága. Alapértelmezett: `10`.
- Az űrlapmezők ezekről az alapértelmezett értékekről vannak előre kitöltve, de minden export során módosíthatók.
- Minden export egy kezdő és egy eredmény bejegyzést ír a hozzáférési naplóba (típus: "Audit Data Export"), így a napló szerkesztésiálló, bármilyen DB schema változás nélkül.

### 🔒 Törlési szabályzat beállításai {#deletion-policy-settings}
- `DeletionPolicy__DeletionAllowed`: Meghatározza, hogy az archivált e-mailek manuális törlése engedélyezett-e (true/false). Az alapértelmezett érték `true`. Ha `false` értékre van állítva:
  - Minden archivált e-mail le van zárva (`IsLocked = true`) a rendszerindításkor az adatbázis-megfelelőségi trigger (compliance trigger) segítségével, megakadályozva bármilyen módosítást vagy törlést az adatbázis szintjén.
  - A manuális törlés (egyedi és tömeges) az alkalmazás szintjén blokkolva van, hibaüzenettel együtt.
  - Az oszlop alapértelmezett értékét úgy módosolják, hogy az újonnan importált e-mailek is le vannak zárva.
  - A szabályzat aktuális állapota minden indításkor bejegyzésre kerül az AccessLogs táblába (a Logs oldalon "Deletion Policy" bejegyzésként látható) a módszertani ellenőrizhetőség érdekében.
  - A helyi megőrzési időhöz (retention) kapcsolódó törlés mentesül ettől: azok az e-mailek, amelyek egy konfigurált megőrzési időtartam alá esnek, továbbra is törlődnek (a megőrzési folyamat során a törlés előtt azonnal felengedik a zárolásukat).
- `DeletionPolicy__MaxBulkDeleteEmails`: A szűrőalapú tömeges törlés (*Delete all matches*) felső határa. Az alapértelmezett érték `100000`. Ha egy szűrő több e-maillel érintett, mint a limit, a rendszer üzenettel visszautasítja, és kéri a szűrő szűkítését; a folyamat soha nem töröl le csendben. A megőrzési szabályzat által lezárt e-maileket kihagyják, és jelentik a folyamat állapotában, nem pedig felengedik a zárolásukat. A folyamat újra ellenőrzi ezt a limiti és a `DeletionPolicy__DeletionAllowed`-ot a kezdéskor, így a szabályzat-változás előtt sorba állított folyamat leáll, ahelyett hogy a régi beállításokkal futna le.
- `DeletionPolicy__RequireReason`: Ha `true`, minden manuális e-mail törléshez (egyedi törlés, kiválasztott törlése, minden találat törlése) szükség van egy nem üres, legfeljebb 500 karakter hosszú indoklásra. A levágott (trimmed) indoklás tárolásra kerül a törléshez kapcsolódó hozzáférési naplóbejegyzésben (`AccessLogs.DeletionReason`), megjelenik a Logs oldalon, és visszaküldhető az admin REST API keresztül. Az alapértelmezett érték `false`, amely változatlanul hagyja a meglévő törlési folyamatot.
- **Megváltoztathatatlanság védelem (Immutability protection):** Ha `IsLocked = true`, az adatbázis-megfelelőségi trigger (`prevent_locked_email_changes`) bármilyen módosítást blokkol az e-mail soron — minden oszlop védett, nem csak egy fix mezőlista. Az egyetlen mentesült oszlop `IsLocked` maga (hogy a megőrzési törléshez és a rendszerindítási szabályzat alkalmazásához szükséges feloldás lehetséges marad), valamint `FolderName` (hogy az IMAP szinkronizáció frissíthesse a mappát, ha egy e-mailt a szerver oldalon mozgatnak). A védelem oszlopfüggő nélküli (JSONB-alapú összehasonlítás), és automatikusan lefedi a jövőbeni schéma-bővítéseket.

### 🕐 Időzóna beállítások {#timezone-settings}
- `TimeZone__DisplayTimeZoneId`: Az időzóna, amely az e-mailek időbélyegűinek megjelenítéséhez használatos a felületen. IANA időzóna azonosítókat használ (pl. "Europe/Berlin", "Asia/Tokyo"). Az alapértelmezett érték az "Etc/UCT" a háttatartozó kompatibilitás érdekében. Az e-mailek importálásakor az időbélyegűeket erre az időzónára fogják konvertálni a megjelenítés céljából.

### 🎉 ReleaseNotes Settings (Version Update Splash Screen) {#releasenotes-settings-version-update-splash-screen}
- `ReleaseNotes__AppVersion`: A verzió karakterlánc, amelyet ez az példány jelent. Ezt a GitHub release tagekkel hasonlítjuk össze, hogy eldöntsük, létezik-e újabb kiadás. Ha üres, a changelog a fordított assembly verzióra tér vissza, és a frissítés jelzése kikapcsolt marad.
- `ReleaseNotes__Enabled`: A verziófrissítési splash screen engedélyezése vagy kikapcsolása (true/false). Az alapértelmezett érték `true`. Ha engedélyezve van, az adminisztrátorok egy egyszeri changelog modált fognak látni az alkalmazás frissítése után, amely a jelenlegi verzióhoz a GitHub Releases oldalról lekelt release note-okat mutatja. Minden adminisztrátor el tudja tüntetni a modalt, és ez csak egy új verzió esetén jelenik meg újra. Állítsa `false` értékre a funkció teljes kikapcsolásához, beleértve a frissítés jelzését is.
- `ReleaseNotes__UpdateHintEnabled`: Mutasson-e egy kis toast értesítést a jobb alsó sarokban az adminisztrátorok számára, ha a GitHub egy újabb stabil kiadást tesz közzé, mint a telepített verzió (true/false). Az alapértelmezett érték `true`. A toast linkel az adott kiadáshoz, és verzióonként elrejthető a böngészőben. A draftok és prerelease-ek figyelmen kívül maradnak. `ReleaseNotes__AppVersion` igényléséhez; nélküle nem jelenik meg jelzés.
- `ReleaseNotes__UpdateCheckIntervalHours`: Milyen gyakran frissüljön a GitHub kiadási lista, órában kifejezve. Az alapértelmezett érték `6`. Egy rövidebb intervallum gyorsabban láthatóvá teszi az új kiadást egy folyamatosan futó példány esetén, egy hosszabb pedig csökkenti a GitHub API hívásokat. A minimum `1`.
- `ReleaseNotes__RequestTimeoutSeconds`: Egy GitHub API kérés timeout értéke, másodpercekben kifejezve. Az alapértelmezett érték `10`. Ha lejárt, a changelog és a frissítés jelzése kikapcsolt maradnak az adott kísérletnél, ahelyett, hogy nyitva tartanák a kérést; a következő ellenőrzés megpróbálja újra.

### 🔧 Adatbáz-karbantartási beállítások {#database-maintenance-settings}
- `DatabaseMaintenance__Enabled`: Az automatikus napi adatbázs-karbantartás engedélyezése vagy kikapcsolása (true/false). Az alapértelmezett érték `false`. Ha engedélyezve van, a rendszer automatikusan VACUUM ANALYZE műveleteket futtat az adatbázs teljesítmény optimalizálása és a felesleges adatgyülem (bloat) megelőzése érdekében. További részletekért lásd az [Adatbázs-karbantartási útmutatót](DatabaseMaintenance.md).
- `DatabaseMaintenance__DailyExecutionTime`: Az az időpont a nap folyamán, amikor az adatbázs-karbantartás futnia kell, 24 órás formátumban (HH:mm). Az alapértelmezett érték `02:00`. Válasszon egy olyan időpontot, amikor alacsony a rendszertevékenység.
- `DatabaseMaintenance__TimeoutMinutes`: A karbantartási műveletekhez megengedett maximális időpercben. Az alapértelmezett érték `30`. Növelje ezt az értéket nagyobb adatbázsovonalak esetén.

### 🧬 Melléklet de Duplikáció Beállításai {#attachment-deduplication-settings}
A melléklet de-duplikáció minden egyedi melléklet-payloadot csak egyszer tárol (SHA-256 alapú tartalom-adresszolás), és ez egy **alapvető funkció, amely mindig engedélyezve van** – szándékosan nincs be/ki kapcsoló. Csak az alábbi tömeges/ütemezési paraméterek állíthatók be. A teljes részletért lásd a [Attachment Deduplication Guide](AttachmentDeduplication.md) dokumentációt.

- `AttachmentDeduplication__BatchSize`: Az egyszeri háttérben futó, meglévő adatok migrációja során tranzakciónként migrált meglévő mellékletek száma. Az alapértelmezett érték `200`. A nagyobb értékek gyorsabban migrálnak, de több memóriát/adatbázis-terhelést igényelnek batchenként.
- `AttachmentDeduplication__DelayBetweenBatchesMs`: Opcionális szünet (millisekundyban) a migrációs batchek között a busy rendszereken tapasztalható adatbázis-terhelés korlátozására. Az alapértelmezett érték `0` (nincs szünet).
- `AttachmentDeduplication__StartupDelaySeconds`: Késleltetés (másodpercekben) az alkalmazás indítása után, mielőtt a háttérben futó migráció megkezdődne, hogy a schema migrációnak legyen ideje befejeződni. Az alapértelmezett érték `20`.
- `AttachmentDeduplication__OrphanCleanupIntervalHours`: Az állandóan futó garbage collection intervalluma (órákban), amely eltávolítja azokat a melléklet-payloadokat, amelyeket már egyik e-mail sem hivatkozik. Az alapértelmezett érték `12`. Ez függetlenül fut `DatabaseMaintenance__Enabled` folyamattól.
- `AttachmentDeduplication__CommandTimeoutSeconds`: Adatbázis parancs timeout (másodpercekben) a migrációs batch műveletekhez (INSERT SHA-256 hash-eléssel és UPDATE). Az alapértelmezett érték `300` (5 perc). Növelje ezt az értéket nagyon nagy adatbázok vagy mellékletek esetén, vagy csökkentse, ha gyorsabb hibalehetőséget szeretne detektálni. Ha egy batch még mindig timeoutot kap, a szolgáltatás automatikusan megpróbálkozik a batch méretének felétől.

### 💾 Fiók tárolási beállítások {#account-storage-settings}

A fiók alanyi tárolási megjelenítése mutatja az adatbázis tárolási használatát (összes e-mail mező + csatolások) minden egyes fiók esetében a Dashboard "Account Overview" táblázatban és a MailAccounts "Show All" táblázatban. Egy autark háttérszolgáltatás (`AccountStorageRefreshService`) összeadja a PostgreSQL `pg_column_size` értékeitenkénti oszloponként (minden e-mail mezőjét lefedve az e-mail testének olvasása nélkül), majd elmenti azokat a `AccountStorageCache` táblázatban. Ez a szolgáltatás függetlenül fut a `DatabaseMaintenance__Enabled`-tól.

- `AccountStorage__Enabled`: A tárolási frissítő szolgáltatás engedélyezése vagy letiltása (true/false). Az alapértelmezett érték `true`. Ha engedélyezve van, a szolgáltatás indításkor folytatható háttérfeltöltést (crash-biztos a `AccountStorageBackfillState` segítségével) végez a függő chờó fiókokon, majd ezután napi teljes frissítést. Ha letiltva van, a tárolási értékek csak akkor frissülnek, ha e-maileket szinkronizálnak, importálnak vagy törölnek, de a megjelenített értékek idővel elavulhatnak.
- `AccountStorage__DailyExecutionTime`: A nap folyamán meghatározott időpont (24 órás formátum `HH:mm`) az összes fiók napi teljes frissítéséhez. Az alapértelmezett érték `02:30`. Válasszon egy olyan időpontot, amikor a rendszer aktivitása alacsony.
- `AccountStorage__BackfillDelayMs`: Késleltetés (millisekondumban) a fiókok között az indítási elsődleges háttérfeltöltés során. Az alapértelmezett érték `5000`. Az alacsonyabb értékek felgyorsítják a feltöltést, de növelik az adatbázis terhelését; nagyon nagy archívumok esetén emelje ezt az értéket, hogy elkerülje az adatbázis túlterhelését.
- `AccountStorage__RefreshBatchDelayMs`: Késleltetés (millisekondumban) a fiókok között a napi teljes frissítés során. Az alapértelmezett érték `1000`. Az alacsonyabb értékek felgyorsítják a frissítést, de növelik az adatbázis terhelését; nagyon nagy archívumok esetén emelje ezt az értéket.
- `AccountStorage__CommandTimeoutSeconds`: Adatbázis parancs timeout (másodpercben) a fiók alanyi tárolási számításához (`pg_column_size` egy fiók összes során). Az alapértelmezett érték `300` (5 perc). A számítás minden e-mail sort olvas, beleértve a TOAST adatokat is, ami nagyon nagy archívumok esetén (250k+ e-mail) több mint egy percet is igénybe vehet; a korábbi 30 másodperces Npgsql alapértelmezett érték miatt a frissítés csendben elbukott, és a dashboard elavult értékeket mutatott. Emelje ezt az értéket, ha a számítás még mindig timeoutot idéz az Ön archívumánál.

> 💡 **Megjegyzés**: A tárolási értékek azonnal frissülnek minden e-mail szinkronizálás, importálás vagy megőrzési (retention) törlés után, így a megjelenített értékek a napi frissítés nélkül is naprakész maradnak. A napi frissítés egy biztonsági háló, amely az átmeneti eseteket (pl. közvetlen adatbázis-módosításokat) kezeli.

### 📝 Naplózási beállítások {#logging-settings}
- `Logging__LogLevel__Default`: Az alkalmazás alapértelmezett naplózási szintje. A rendelkezésre álló szintek: `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical`, `None`. Az alapértelmezett érték: `Information`.
- `Logging__LogLevel__Microsoft_AspNetCore`: A naplózási szint az ASP.NET Core framework üzenetekhez. Alapértelmezett: `Warning`.
- `Logging__LogLevel__Microsoft_EntityFrameworkCore_Database_Command`: A naplózási szint az Entity Framework adatbázis parancsokhoz. Alapértelmezett: `Warning`.

### 🛡️ Biztonsági beállítások {#security-settings}
- `AllowedHosts`: A alkalmazás által kiszolgáltatott tárgynevek pontosvesszővel elválasztott listája. Ez segít megelőzni az HTTP Host header támadásokat. Példa: `AllowedHosts=mailarchiver.example.com;www.mailarchiver.example.com`. **Fontos**: Ne használja a `*`-t termelési környezetben, mivel ez kikapcsolja a host header validációt.

#### 🔐 Hitelesítési adatok titkosítása tároláskor {#credential-encryption-at-rest}
A levelezési fiók hitelesítő adatai (IMAP jelszó, M365 client secret és MSA OAuth tokenek) titkosítva tárolhatók az adatbázisban. A titkosítási kulcs a adatbázis **kívül** marad (környezeti változó / Docker secret), így az adatbázis mentése (dump) önmagában sem elég a hitelesítési adatok kiolvasásához.

- `Security__CredentialEncryptionKey`: Base64 kódolt 256 bites (32 byte) kulcs (key encryption key). Generáljon ilyen kulcsot a következő paranccsal:
  ```bash
  openssl rand -base64 32
  ```
  A değeri állítsa be környezeti változóként (ajánlott: `Security__CredentialEncryptionKey` a compose fájlban vagy a konténer környezetében). Az alkalmazás nem támogatja a `_FILE` stílusú Docker secreteket — ha Docker secretet használ, mountolja azt, és töltse be a tartalmát az entrypoint környezeti változójába. Soha ne committeleyin kulcsot a `appsettings.json`-ba. Ha kulcs van konfigurálva, a hitelesítési adatok íráskor titkosítódnak, egy háttérszolgáltatás pedig egyszer leírja a meglévő plain text hitelesítő adatokat.
- `Security__EncryptAccountCredentials`: Az új/frissített hitelesítési értékek titkosításának engedélyezése vagy letiltása (true/false). Alapértelmezett: `true`. Ha nincs kulcs konfigurálva, a hitelesítési adatok plain text formátumban tárolódnak, és a folyamat megindulásakor figyelmeztetés kerül a logokba — a meglévő telepítéseket nem érinti, amíg kulcs nem érkezik meg.
- `Security__CredentialEncryptionBackfill`: A háttérszolgáltatás a folyamat megindulásakor titkosítsa-e a meglévő plain text hitelesítő adatokat (true/false). Alapértelmezett: `true`. Ha nincs konfigurálva kulcs, a művelet semmi nem változtat.
- `Security__CredentialEncryptionKeyPrevious`: Opcionális korábbi kulcs, amelyet csak azzal titkosított értékek dekódolásához használ (kulcscsere esetén). Az új értékeket mindig a `Security__CredentialEncryptionKey` kulccsal titkosítják.

  > ⚠️ **Kulcscsere**: a csere után tartsa konfigurálva a `Security__CredentialEncryptionKeyPrevious`-at **amíg minden hitelesítő adat nem íródik át** (pl. a fiók szerkesztésével vagy egy automatikus OAuth token frissítéssel) — az ódon kulccsal titkosított meglévő értékeket *nem* titkosítják automatikusan az új kulccsal. Amint eltávolítja a korábbi kulcsot, minden olyan hitelesítő adat, amely még azzal titkosítva van, olvashatatlanná válik, és újra be kell adni. Amíg konfigurálva van, olyan biztonságosan kell kezelni, mint a jelenlegi kulcsot.

> ⚠️ **Tartsa biztonságban a kulcsot**: A kulcs nélkül a titkosított hitelesítő adatok nem állíthatók vissza, és újra be kell adni őket. Készítsen mentést róla az adatbázis mentéseivel együtt (de külön is).
>
> 💡 **Meglévő telepítések**: Frissítsen biztonságosan — amíg nincs beállítva `Security__CredentialEncryptionKey`, semmi nem változik. Állítsa be a kulcsot, amikor készen áll; a meglévő plain text hitelesítő adatok olvashatóak maradnak, és a háttérben titkosításra kerülnek.

### 🔐 OIDC Konfiguráció {#oidc-configuration}

Az OpenID Connect hitelesítés részletes beállítási útmutatóért lásd a [OIDC Implementation Guide](OIDC_Implementation.md) dokumentációt.

#### Alapvető OIDC Beállítások {#basic-oidc-settings}
- `OAuth__Enabled`: Az OIDC hitelesítés engedélyezése vagy letiltása (true/false)
- `OAuth__Authority`: Az OpenID Connect authority URL (pl. https://sts.windows.net/{TENANT-ID}/ az Azure AD esetén)
- `OAuth__ClientId`: Az identitásszolgáltató által kiosztott client ID
- `OAuth__ClientSecret`: Az identitásszolgáltató által kiosztott client secret
- `OAuth__DisplayName`: Opcionális megjelenítési név, amely az OIDC bejelentkezési gombon és az automatikus átirányítási oldalon jelenik meg (pl. `PocketID SSO`). Ha elhagyja, az általános "Login with OAuth" felirat kerül használatra.
- `OAuth__ClientScopes__0`: Az első kért scope az identitásszolgáltatótól (openid)
- `OAuth__ClientScopes__1`: A második kért scope az identitásszolgáltatótól (profile)
- `OAuth__ClientScopes__2`: A harmadik kért scope az identitásszolgáltatótól (email)
- `OAuth__ResponseMode`: Az autorizációs kérés opcionális response mode-ja (`query`, `fragment` vagy `form_post`). Az alapértelmezett érték a `form_post`, ami az ASP.NET Core alapértelmezett beállítása. Állítsa `query` értékre olyan szolgáltatók esetén, amelyek nem támogatják a `form_post`-ot, mint például a Synology SSO Server. Lásd: [Provider Compatibility](OIDC_Implementation.md#provider-compatibility).
- `OAuth__AutoApproveUsers`: Az új OIDC felhasználók automatikus jóváhagyása manuális admin jóváhagyás nélkül (true/false). Az alapértelmezett érték `false`.

#### Felhasználói Provisioning Beállítások {#user-provisioning-settings}
- `OAuth__AutoApproveUsers`: Az új OIDC felhasználók automatikus jóváhagyása manuális admin jóváhagyás nélkül (true/false). Az alapértelmezett érték `false`. Ha engedélyezve van, az OIDC szolgáltatóon keresztül hitelesített felhasználók azonnal aktiválódnak, és hozzáférhetnek az alkalmazáshoz. Ha letiltva van (alapértelmezett), az új OIDC felhasználók inaktív állapotban kerülnek létrevetésre, és adminisztrátori manuális aktiválást igényelnek. Részletes információért lásd: [Auto-Approve OIDC Users](OIDC_Implementation.md#auto-approve-oidc-users).
- `OAuth__AdminEmails__0`, `OAuth__AdminEmails__1`, stb.: Az e-mail címek, amelyek automatikusan adminisztrátorként kerülnek provisionálva. Azok a felhasználók, akik ezekkel az e-mail címekkel rendelkeznek, az első OAuth bejelentkezéskor aktív adminisztrátorként kerülnek létrevetésre, megkerülve a normál jóváhagyási folyamatot. Az e-mail címek összehasonlítása nem érzékeny a kis- és nagybetűkre.

#### Jelszó nélküli Bejelentkezési Beállítások {#passwordless-login-settings}
- `OAuth__DisablePasswordLogin`: A felhasználónév/jelszó bejelentkezés letiltása (true/false). Az alapértelmezett érték `false`. Ha engedélyezve van, a jelszó űrlap elrejtésre kerül, **és** a szerver minden jelszó POST kérést elutasít, így csak az OAuth bejelentkezés áll rendelkezésre. Ehhez `OAuth__Enabled=true` szükséges. Ha az OAuth letiltva van, ez a beállítás nem hatásos.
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

5. **Helyezze el a tanúsítvány fájlját** (pl. `localhost.pfx`) a gazdagép `./certs` könyvtárában.

### Környezeti változók magyarázata {#environment-variable-explanations}

- `Kestrel__Endpoints__Http__Url`: HTTP endpoint URL (alapértelmezett: http://0.0.0.0:5000)
- `Kestrel__Endpoints__Https__Url`: HTTPS endpoint URL (alapértelmezett: https://0.0.0.0:5001)
- `Kestrel__Endpoints__Https__Certificate__Path`: A PFX tanúsítvány fájl elérési útja a konténeren belül
- `Kestrel__Endpoints__Https__Certificate__Password`: Jelszó a PFX tanúsítvány fájljához

> 💡 **Megjegyzés**: Ez a konfiguráció opcionális. Ha HTTPS-sel ellátott reverse proxyt használ (ajánlott), akkor a reverse proxy és az alkalmazás közötti kommunikáció HTTP maradhat. Azonban érzékeny környezetben a maximális biztonság érdekében érdemes lehet a Kestrelen is engedélyezni a HTTPS-t az egész kommunikációs útvonal titkosítása érdekében.

## 🔑 Titkok kezelése a termelésben {#secrets-management-for-production}

A biztonságérzékeny adatok, például az adatbázis jelszavai, adminisztrátori hitelesítő adatok és az OAuth client secret-ek közvetlen hardkodálása a `docker-compose.yml` fájlba biztonsági kockázatot jelent, különösen, ha a fájlt a verziókezelőbe (version control) beküldik. A javasolt megközelítés ezeknek az értékeknek a külsőre helyezése egy `.env` fájlba, amelyet a Docker Compose automatikusan betölt.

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

**Fontos**: A Docker Compose automatikusan olvassa a `.env` fájlt ugyanabból a mappából — nem kell manuálisan hivatkoznia rá. A `.env` fájlban definiált összes változó elérhető a `docker-compose.yml` fájlban a `${VARIABLE_NAME}` szintaxis segítségével.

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

- Használjon erős jelszavakat, és değiştirje az alapértelmezett hitelesítő adatokat. A jelszavak legalább 12 karakter hosszúak legyenek, és tartalmazzanak nagybetűket, kisbetűket, számokat és speciális karaktereket. Kerülje a gyakori szavak vagy könnyen megfogható információk használatát.
- Üret környezetben fontos fontoljon meg az HTTPS implementálását reverse proxy segítségével.
- A PostgreSQL adatbázis rendszeres mentése javasolt. A részletes mentési és visszaállítási folyamatokért lásd a [Backup and Restore Guide](BackupRestore.md) dokumentációt.
