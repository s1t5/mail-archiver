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

3. Szerkesztse az adatbázis konfigurációját a `docker-compose.yml` fájlban, és állítson be egy biztonságos jelszót a `POSTGRES_PASSWORD` változóba és a `ConnectionString` beállításba.

4. Amennyiben hitelesítést szeretne használni (amit erősen javasolt), határozzon meg egy `Authentication__Username` és `Authentication__Password`, amelyet a rendszeradminisztrátor felhasználóhoz használ.

5. A `TimeZone__DisplayTimeZoneId` környezeti változót állítsa az Ön által preferált időzónának megfelelően (alapértelmezett: "Etc/UCT"). Bármely IANA időzónévizsgálót használhat (például: "Europe/Berlin", "Asia/Tokyo").

6. Opcionálisan konfigurálhatja a `Logging__LogLevel` környezeti változókat az alkalmazás naplózási részletességének szabályozására. Az elérhető lehetőségekért az alábbi Naplózási Beállítások részhez látogasson el.

7. Konfiguráljon egy a हजót választott reverse proxy-t https protokollal és hitelesítéssel az alkalmazáshoz való biztonságos hozzáférés érdekében.

> ⚠️ **Figyelem**: Maga az alkalmazás nem biztosít titkosított hozzáférést https keresztül! Ezt egy reverse proxy-n keresztül kell beállítani!

8. A konténerek első indítása:
```bash
docker compose up -d
```

9. Konténerek újraindítása:
```bash
docker compose restart
```

10. Az alkalmazás megnyitása

11. Lépjen be a megadott hiteles adatokkal, és adja hozzá az első e-mail fiókját:
   - Navigáljon az "Email Accounts" részhez
   - Kattintson a "New Account" gombra
   - Adja meg a szerver adatait és a hitelesítő adatokat
   - Mentés és archiválás indítása!
   - Amennyiben szeretné, hozzon létre egyéb felhasználókat és rendeljen hozzájuk fiókokat.

## 📚 Környezeti változó magyarázatok {#environment-variable-explanations}

### 🗄️ Adatbázis-kapcsolat {#database-connection}
- `ConnectionStrings__DefaultConnection`: A PostgreSQL adatbázishoz való csatlakozási karakterlánc. Szükség szerint módosítsa a `Host`, `Database`, `Username`, és `Password` értékeket.

### 🔐 Hitelesítési beállítások {#authentication-settings}

- `Authentication__Username`: A felhasználónév az admin fiókhoz.
- `Authentication__Password`: A jelszó az admin fiókhoz.
- `Authentication__SessionTimeoutMinutes`: Az automatikus kijelentkezés ideje perces egységben. Ez a nem tartós (non-persistent) bejelentkezési cookie-re vonatkozik; azok a felhasználók, akik a bejelentkezési űrlapon bepipálják a **Remember Me** opciót, helyette egy, amely 7 napig érvényes tartós cookie-t kapnak. See [User Management → Remember Me](UserManagement.md#staying-signed-in-the-remember-me-checkbox).
- `Authentication__CookieName`: Az hitelesítési cookie neve.
- `Authentication__CookieSameSite`: A SameSite attribútum konfigurációja a hitelesítési, a munkamenet (session) és a CSRF védelemhez használt cookie-k számára. Érvényes értékek:
  - `Strict` (alapértelmezett): Maximális biztonság. A cookie-k csak ugyanazon a weboldalon (same-site) történő kérésekkel küldődnek. Ez problémákat okozhat, ha külső linkről navigálunk az alkalmazáshoz (pl. egy másik weboldalról érkező link megtekintése), mivel a meglévő munkamenet nem lesz felismerhető.
  - `Lax`: Javasolt reverse proxy használata esetén. A cookie-k a legfelső szintű navigációk (top-level navigations) és az ugyanazon a weboldalon (same-site) történő kérések során is küldődnek, lehetővé téve a felhasználók számára, hogy külső linkeken keresztül navigáljanak az alkalmazáshoz, miközben megmarad a CSRF védelem a POST kéréseknél.
  - `None`: A cookie-k minden kérésel együtt küldődnek. HTTPS és a `Secure` attribútum szükséges hozzá. Csak akkor használja, ha specifikus webhelyen keresztüli (cross-site) igényei vannak, és érti a biztonsági következményeket.

### 🔌 REST API Beállítások {#rest-api-settings}
Az opcionális, olvasható REST API alapértelmezés szerint **le van kapcsolva**. A teljes referenciához tekintse meg a [REST API guide](API.md) dokumentációt.
- `Api__Enabled`: A read-only REST API fő kapcsolója (alapértelmezett `false`). Ha `false`, minden `/api/*` útvonal `404` választ ad vissza.
- `Api__AllowAttachmentDownloads`: Engedélyezi a csatolmányok byteinek letöltését az API-n keresztül (alapértelmezett `true`). Ha `false`, a csatolmány végpont `403` választ ad vissza.
- `Api__AllowMessageDownloads`: Engedélyezi a teljes üzenetek letöltését az API-n keresztül, mind az újraépített `/eml`, mind az eredeti `/raw` formátumban (alapértelmezett `true`). Ha `false`, mindkét végpont `403` választ ad vissza. Egy teljes üzenet tartalmazza a csatolmányait is, ezért **mind** ez a kapcsoló, **mind** a `Api__AllowAttachmentDownloads` beállítása `true` kell, hogy legyen; bármelyik kikapcsolása mindkét végpontot elérhetetlenné tesz.
- `Api__EnableSwaggerUi`: A Swagger UI megjelenítése a `/apidocs` helyen, valamint az OpenAPI dokumentum a `/apidocs/spec/v1.json` helyen (alapértelmezett `true`). Mindkettő bejelentkezett böngésző-alkalmazást igényel.
- `Api__DefaultPageSize`: Az alapértelmezett oldalszám a listázó végpontokhoz, ha nincs megadva (alapértelmezett `20`).
- `Api__MaxPageSize`: A maximális engedélyezett oldalszám; a nagyobb kéréseket korlátozzuk (alapértelmezett `100`).
- `Api__RateLimitPerMinute`: Fix ablakos kérés-keret (request budget) API-kulcsonként percenként (alapértelmezett `120`).

### 🤖 MCP Server Beállítások {#mcp-server-settings}
Az opcionális MCP (Model Context Protocol) szerver ugyanazt a levél- hozzáférést biztosítja az AI ügynökök számára a Streamable HTTP transzporteren keresztül, mint a REST API. Ez **alapértelmezetten le van disabling**. Minden eszköz csak olvasható, kivéve az opcionális `create_draft` írási eszközt, amelyet `Mcp__AllowDraftCreation` szabályoz, és amely soha nem küld levelet. A teljes útmutatóért lásd az [MCP guide](MCP.md) dokumentációt. Az MCP ugyanazokat az API kulcsokat használja újra, mint a REST API (`ma_...` bearer tokenek), és ugyanazt a felhasználónkénti fiókokhoz kötött hozzáférési korlátozást (scoping).
- `Mcp__Enabled`: A MCP szerver fő kapcsolója (alapértelmezetten `false`). Ha `false`, a `/mcp` végpont `404` értéket ad vissza.
- `Mcp__AllowAttachmentDownloads`: Engedélyezi a `get_attachment` eszköz melléklet-байtainak visszaadását (alapértelmezetten `true`). Ha `false`, az eszköz hibát ad vissza.
- `Mcp__DefaultPageSize`: Az `search_emails` által használt alapértelmezett oldalszín, ha a hívó elhagyja a `pageSize` paramétert (alapértelmezetten `20`).
- `Mcp__MaxResults`: A `search_emails` oldalszínének felső határa; a nagyobb értékek korlátozásra kerülnek (alapértelmezetten `100`).
- `Mcp__MaxAttachmentBytes`: Maximális melléklet méret (байtban), amelyet a `get_attachment` eszköz inline base64 formátumban ad vissza; a nagyobb mellékletek elutasításra kerülnek (alapértelmezetten `10000000` ≈ 10 MB).
- `Mcp__AllowMessageDownloads`: Engedélyezi a `get_email_eml` és a `get_email_raw` eszközök számára a teljes üzenetek visszaadását (alapértelmezetten `true`). Ha `false`, az eszközök hibát adnak vissza. Egy teljes üzenet tartalmazza a mellékleteit is, ezért **mindhaloz** ennek a kapcsolónak és a `Mcp__AllowAttachmentDownloads`-nek is `true` állapotban kell lennie; bármelyik egyik kikapcsolása mindkét eszközt le shuts.
- `Mcp__MaxMessageBytes`: Maximális üzenet méret (байtban), amelyet a `get_email_eml` és a `get_email_raw` eszközök inline adnak vissza; a nagyobb üzenetek elutasításra kerülnek (alapértelmezetten `10000000` ≈ 10 MB).
- `Mcp__AllowDraftCreation`: A `create_draft` írási eszköz fő kapcsolója (alapértelmezetten `false`). Ha `false`, az eszköz hibát ad vissza. A tervezetek (drafts) a élő levélzárat tervezetek mappájába kerülnek, és semmi sem kerül elküldésre.
- `Mcp__MaxDraftBytes`: A `create_draft` által elfogadott tervezett levéltest felső határa (alapértelmezetten `10000000` ≈ 10 MB); a nagyobb levéltestek elutasításra kerülnek.
- `Mcp__RateLimitPerMinute`: Fix ablakos (fixed-window) kérések költségvetése API kulcsonként, percenként (alapértelmezetten `120`).

### 📨 MailSync Beállítások {#mailsync-settings}
- `MailSync__IntervalMinutes`: Az e-mailek szinkronizálása közötti perces intervallum. Ez a globális alapértelmezett; minden fiók egyenként felülírhatja azt a Létrehozás/Szerkesztés oldalon (hagyja üresen a megadott alapértelmezett használatához).
- `MailSync__FullSyncIntervalHours`: Opcionális globális alapértelmezett az automatikus teljes újraszinkronizálásokhoz, órában kifejezve. Ha nincs beállítva (az alapértelmezett), nem fut automatikus teljes szinkronizálás, hacsak a Létrehozás/Szerkesztés oldalon nincs megadva egy fiókonkénti `FullSyncIntervalHours` érték. A fiókonkénti értékek felülírják ezt a globális alapértelmezettet.
- `MailSync__TimeoutMinutes`: Fiókonkénti szinkron leállási idő (timeout) perces egységben. Egy szinkron, amely túl hosszú ideig fut, a következő üzenet határonál megáll, megőrzi a checkpointjeit, és a következő futtatáskor folytatja; a feladatot `Timed Out` jelzi, és a `LastSync` nem halad előre. Csak időzített szinkronokra vonatkozik; a felületről indított szinkron (manuális szinkron vagy teljes újraszinkronizálás) timeout nélkül fut. A `0` (alapértelmezett) vagy bármely nem pozitív érték azt jelenti, hogy nincs timeout. Frissítés előtt ellenőrizze az értéket, ha nagy postafiókokat szinkronizál. Lásd: [Synchronization.md](Synchronization.md#-stopping-a-sync-early).
- `MailSync__ConnectionTimeoutSeconds`: Az IMAP kapcsolatok számára megadott kapcsolat-timeout másodpercekben.
- `MailSync__CommandTimeoutSeconds`: Az IMAP parancsok számára megadott parancs-timeout másodpercekben.
- `MailSync__AlwaysForceFullSync`: Azzal, hogy mindig kényszerített teljes szinkronization történjen-e (true/false).
- `MailSync__IgnoreSelfSignedCert`: Azzal, hogy figyeljen-e el az önmagában aláírt tanúsítványokat (true/false).
- `MailSync__MaxConcurrentSyncs`: Hány fiók szinkronizálása futhat egyszerre. Alapértelmezett: `1` (soros, visszafelejthető kompatibilitású). Az időzítő akkor tölti vissza a helyeket, amint azok felszabadulnak, nem pedig egy egész batch megvárására, így egy lassú postafiók már nem tartja vissza a többit. Növelheti a több fiók egyidejű szinkronizálásához — vegye figyelembe a szolgáltató sebességkorlátozásait és a helyi erőforrás-használatot. Lásd: [Synchronization.md](Synchronization.md#-how-accounts-are-scheduled).
- `MailSync__InterAccountDelaySeconds`: Opcionális, másodperces késleltetés (stagger delay), amely minden fiók szinkronfeladat végén alkalmazásra kerül. Alapértelmezett: `0` (nincs késleltetés). Hasznos a hirtelen kezdési csúcsok elkerülésére, amikor `MaxConcurrentSyncs > 1`.
- `MailSync__MaxIssuesPerKind`: Hány darab minden típusú problémát emlékszik meg a szinkronfeladat a fiók oldalon. A sikertelen mappák, a hiányzó mappák és a sikertelen üzenetek külön költségvetésűek, így egy típusú probléma tömegléte nem tünteti el a többit; a keret oltre mutató bármi csak számlálásra kerül a megőrzés helyett. Alapértelmezett: `20`. A `0` kikapcsolja a részleteket, és csak a számlálókat hagyja meg. Lásd: [Synchronization.md](Synchronization.md#-observing-the-sync).
- `MailSync__GlobalExcludedFolders__<n>`: Mappák, amelyek a **minden** fiók számára kizárva vannak a szinkronizálásból, a fiókonkénti kizárt mappák lista mellett. Alapértelmezettként üres, így a meglévő beállítások nem változnak. A két lista **kiegészíti** egymást — egy mappa akkor kerül kihagyásra, ha bármelyik listával egyezik — és mindkettő ugyanazokat a szabályokat használja: pontos egyezés a teljes útvonalon, pontos egyezés a mappa nevén, útvonal-suffix egyezés (így a `Drafts` is egyezik a `INBOX/Drafts` és `INBOX.Drafts` értékekkel), és minden, ami a mappa alatt található, ha a `MailSync__ExcludeSubfolders` be van kapcsolva. Az egyezés nem érzékeny a kis- és nagybetűkre. Hasznos, ha sok postafiókot importál ugyanazon a szerveren, ahol a másik lehetőség minden fiókban azonos kizárási listát vezetni lenne. Alapértelmezettként nincs kizárt mappa; hogy mely nevek érdemeklőek a listázáshoz, az a szervertől és annak nyelvétől függ. Példa egy postafiók-fafelakra, amely tartalmaz kalendárium- és kontaktus-mappákat is:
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
- `MailSync__ExcludeSubfolders`: Azzal, hogy egy kizárási bejegyzés a megnevezett mappa alatti mappákat is lefedje-e. Ez egyaránt a fiókonkénti listára és a telepítés-szintű listára is vonatkozik, valamint mindkét szolgáltatóra. Alapértelmezett: `false`, ami a beállítás létezése előtti viselkedést követi: egy `Deleted Items` bejegyzés csak azt a mappát érinti, és egy fa faár nélkül marad az archívumból azáltal, hogy a gyökerét és minden alatta lévő mappát megnevezzük. Állítsa `true` értékre, ha egy bejegyzés a törzs alatt lévő fát is lefedjen — egy `Deleted Items` bejegyzés ekkor a `Deleted Items/2024` és az ág többi részét is kíváncsi kívül hagyni az archívumból. A szabály az útvonal-szeparátorra rögzít się, így egész mappákat vesz, és soha nem egy név részét: a `Archive` lefedélyezi a `Archive` és a `Archive/Team` elemeket, de egy `Team Archive Review` nevű postafiókot érintetlenül hagy. A `.` is számlál szeparátorként, ugyanúgy, ahogy az útvonal-suffix szabály kezeli.

### 📧 📧 Eredeti üzenetek tárolási beállításai {#original-message-storage-settings}

Alapértelmezetten az archiváló csak az e-mail parsált részeit őrzi meg, így egy exportált `.eml` egy rekonstrukció: a transzfer kódolások, a MIME határok és a header összetévés (header folding) eltérhetnek a megkapott üzenettől, a DKIM aláírások pedig már nem igazolhatók. `RawMessages:Enabled` esetén az eredeti teljes üzenet is tárolásra kerül.

| Paraméter | Alapértelmezett | Cél |
|-----------|---------|---------|
| `RawMessages__Enabled` | `false` | Minden újonnan archivált e-mail eredeti változatának tárolása. |
| `RawMessages__Storage` | `postgres` | Ahely, ahol a byte-ok tárolódnak: `postgres` vagy `filesystem`. |
| `RawMessages__MaxMessageSizeMb` | `50` | A nagyobb üzenetek az eredetije nélkül kerülnek archiválásra. `0` = nincs korlát. |
| `RawMessages__IncludeGraph` | `true` | Microsoft 365 (Graph) fiókok esetén is tárolja az eredeti változatokat. |
| `RawMessages__FileSystem__BasePath` | `RawMessages` | Az üzenetfájlok könyvtára. Dockerben mountolt volumenre kell mutatnia. |
| `RawMessages__FileSystem__ShardDepth` | `2` | A szint, amelyen az e-mail id el van osztva a könyvtárstruktúrában. |
| `RawMessages__FileSystem__VerifyChecksumOnRead` | `true` | A SHA-256 ellen vérifier minden letöltéskor. |
| `RawMessages__FileSystem__OrphanCleanupEnabled` | `true` | Azokat az üzenetfájlokat távolítja el, amelyekhez már nincs hivatkozás. |
| `RawMessages__FileSystem__OrphanCleanupIntervalHours` | `24` | Milyen gyakran fut ez a tisztító folyamat. |
| `RawMessages__FileSystem__OrphanCleanupGraceHours` | `24` | Ezzel a kort aluli fájlok soha nem kerülnek eltávolításra. |
| `RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds` | `300` | Indítás utáni első tisztítás előtti késleltetés, hogy az olyan importálás, amely még írás folyamatában van, ne kerüljön eljáratra. |
| `RawMessages__IntegrityCheck__Enabled` | `false` | Időzített integritási futtatás minden tárolt eredeti fájl felett. |
| `RawMessages__IntegrityCheck__IntervalHours` | `168` | Milyen gyakran fut egy teljes futtatás. |
| `RawMessages__IntegrityCheck__BatchSize` | `200` | Cs 통한 (batch) alapú ellenőrzött üzenetek; a ellenőrzési pont (checkpoint) batchenként halad előre. |
| `RawMessages__IntegrityCheck__StartupDelaySeconds` | `300` | Indítás utáni első futtatás előtti késleltetés. |

A `RawMessages__IntegrityCheck__Enabled` segítségével egy háttérfolyamat minden tárolt eredeti fájl hash-eltételt készít, és összeveti azt az archiváláskor rögzített ellenőrzőértékkel (checksum) mindkét tároló háttérben. A folyamat batchalázott és újraindítás-biztos: a kurzor és a számlálók egyetlen állapotsorban élnek, így az újraindítás ott folytatódik, ahol az előző futás megállt, a befejezett futás pedig `IntervalHours` után újra elindul. Az eltérő értékek, a hiányzó fájlok és az olyan eredetifájlok, amelyeket nem lehet olvasni vagy dekomprimálni, hiba szinten kerülnek logolásra az e-mail id-vel együtt. A sikertelen futás öt perccel később kísérlődik meg újra a checkpoint-től.

!!! warning "A fájlrendszer háttérben egy mountolt volumen szükséges"
    `RawMessages__Storage=filesystem` esetén az üzenetfájlok aຖານ (database) kívül élnek.
    Bind mount nélkül a konténer írható rétegében fognak lenni, és a következő konténer újrakreáláláskor elvesznek, míg az adatbázis sorai megmaradnak. A könyvtárat az adatbázis dump-jával együtt biztonságos mentésként kezelje.

Lásd a **[Original Message Storage](RawMessages.md)** rész a teljes leíráshoz: hogy a tárolt eredeti fájl hol érhető el, a tárolási háttér, hogestán hogyan mozogathatóak a meglévő üzenetek a két rendszer között a `--migrate-raw-storage` segítségével, és mit kell menteni.

### 📈 Monitoring Beállítások {#monitoring-settings}

| Paraméter | Alapértelmezett | Cél |
|-----------|---------|---------|
| `Health__SyncStaleMinutes` | `0` | Ezen időpontnál場合の régebbi, engedélyezett fiókok `/api/v1/health` jelentést `Degraded`. A `0` kikapcsolja az ellenőrzést. |
| `Metrics__Enabled` | `false` | A Prometheus metrikák végpontjának és annak frissítési ciklusának engedélyezése. |
| `Metrics__RefreshMinutes` | `5` | Mennyire gyakran épüljön újra a metrikák pillanatképe. Az 1 alatti értékeket 1-re emeljük. |

Az egészségügyi (health) és metrika végpontokhoz admin API kulcs és `Api__Enabled=true` szükséges. A konténer saját liveness ellenőrzése hitelesítés nélküli, és nincs szüksége konfigurációra. Az elérési pontokért, a metrika nevekért, a Prometheus konfigurációért és a Docker health checkért lásd a **[Health and Metrics](Monitoring.md)** részt.

### 📤 BatchRestore Beállítások {#batchrestore-settings}
- `BatchRestore__AsyncThreshold`: Az e-mailek száma, amely aktiválja az aszinkron feldolgozást.
- `BatchRestore__MaxSyncEmails`: Az e-mailek maximális száma szinkron feldolgozáshoz.
- `BatchRestore__MaxAsyncEmails`: Az e-mailek maximális száma aszinkron feldolgozáshoz.
- `BatchRestore__SessionTimeoutMinutes`: A batch restore munkamenet lejárati ideje perces egységben.
- `BatchRestore__DefaultBatchSize`: Az e-mail műveletek alapértelmezett batch mérete.

### 🏢 Tenant Management beállítások {#tenant-management-settings}
- `TenantManagement__MaxSelectedMailboxes`: A single Tenant Management művelet során hozzáadható postafiókok maximális száma. Az alapértelmezett érték `1000`. Növelje ezt nagyon nagy tenant esetén, vagy csökkentse a véletlen tömeges importok megelőzése érdekében. Ha a limite vượtül, a művelet elutasításra kerül egy validációs hibával, és semmilyen fiók nem kerül létre. Részletekért lásd a [M365 Tenant Import Guide](M365TenantImport.md) dokumentációt.

### 🐄 Mailcow beállítások {#mailcow-settings}
- `Mailcow__MaxSelectedMailboxes`: A Mailcow egyetlen aktiválási futtatása során létrehozható postafiókok maximális száma. Az alapértelmezett érték `1000`. Csökkentse ezt a véletlen tömeges létrehozás megelőzéséhez, vagy növelje a nagy példányokhoz. Ha a limite túllépésre kerül, nem készülnek létre fiókok. További részletekért lásd a [Mailcow Instances](Mailcow.md) részt.
- A Mailcow integráció emellett megköveteli a `Security__CredentialEncryptionKey` használatát (lásd a [Security Settings](#-security-settings) részt). Egy példány csatlakoztatása és a postafiókok aktiválása is elutasításra kerül, amíg a hitelesítési adatok titkosítása nincs engedélyezve, így az API kulcs és a generált alkalmazás-jelszavak soha nem tárolhatók szöveges formátumban.
- Kibходя (outbound) hozzáférés szükséges a Mailcow HTTPS API-hoz és az IMAP hosthoz TLS felett (általában a `993` porton).

### 📦 BatchOperation Beállítások {#batchoperation-settings}
- `BatchOperation__BatchSize`: Az e-mail műveletek batch mérete.
- `BatchOperation__PauseBetweenEmailsMs`: Az egyes e-mailek közötti szünet millisekundokban.
- `BatchOperation__PauseBetweenBatchesMs`: A batchok közötti szünet millisekundokban.

### 📤 Offload Beállítások {#offload-settings}
A [date-windowed offload](Offload.md) beállításai. Az alapértelmezett értékek visszaállítják az alkalmazás korábbi viselkedését, így az olyan telepítések, amelyek nem konfigurálják ezt a szakaszt, nem érintettek.
- `Offload__MaxConcurrentJobs`: Hány visszaállítási (restore) vagy offload feladat futhat egyszerre. Az alapértelmezett érték `1`, ami megőrzi a feladatsor (job queue) által eddig alkalmazott szigorúan szériális feldolgozást. Ebben az értéktől függetlenül legfeljebb egy feladat futhat céllevélbOxonként.
- `Offload__PrefetchMaxMessages`: A felső határ arra vonatkozóan, hogy hány üzenet indexelhető egy céllevélbOxból a duplikáció detektálása érdekében. Az alapértelmezett érték `500000`. E felett a ellenőrzés egyetlen mappára szűkül le, és logolja, hogy a lefedettség csökkent.
- `Offload__ExcludedSourceFolders__0`, `__1`, ...: Forrásmappák, amelyeket soha nem offloadolunk; a nevek átnevezése előtt kerülnek megkeresésre, és tartalmazzák a mappaszerkezet almappáit is. Alapértelmezés szerint üres.
- `Offload__FolderRenameMap__<SourceFolder>`: Egy forrásmappa elérési útja első részeit írja át, például: `Offload__FolderRenameMap__Sent Items=Sent`. Alapértelmezés szerint üres.
- `Offload__MarkAsSeen`: A hozzáadott levelek jelölése olvashatónak-e. Az alapértelmezett érték `true`, ami megegyezik a meglévő visszaállítási (restore) viselkedéssel.

Mindkét mappa-beállítás szándékosan üres: a mappák átírása vagy törlése kérés nélkül meglepetés lenne mindenki számára, aki már használja a visszaállítási folyamatot. Így a konfiguráció nélküli futtatás mindent migrál, a spam mappákat is beleértve, és létrehoz egy második speciális mappák készletet a célmappák mellett.

### 📊 Sávszélesség-követési beállítások {#bandwidth-tracking-settings}
- `BandwidthTracking__Enabled`: Engedélyezés vagy kikapcsolás az IMAP sebességi korlátozások kezeléséhez szükséges sávszélesség-követésnél (true/false). Az alapértelmezett érték `false`. Ha engedélyezve van, a rendszer számonkori sávszélesség-használatot figyel, és megállíthatja a szinkronizációt, ha elérjük a szolgáltatói limiteket. Részletes információért lásd a [Rate Limit Handling](RateLimitHandling.md) részt.
- `BandwidthTracking__DailyLimitMb`: Napi letöltési limit megabyte-ban számlánként. Az alapértelmezett érték `25000` (25 GB). A sávszélesség-korlátozással rendelkező szolgáltatóknál állítsa ezt a sebességi korlathoz hívelen (például `2500` a ~2500 MB napi limittel rendelkező szolgáltatóknál). A rendszer szinkronizálást állít meg, ha ez a limit elérhetővé válik.
- `BandwidthTracking__WarningThresholdPercent`: A napi limit százaléka, amelynél figyelmeztető üzenetek kerülnek a logokba. Az alapértelmezett érték `80`. Amikor a sávszélesség-használat eléri ezt a százalékot, figyelmeztetések kerülnek a logokba, hogy segítsenek a közelgő limitek nyomon követésében.
- `BandwidthTracking__PauseHoursOnLimit`: Az órák száma, amíg a szinkronizáció szünetel, ha a napi limit elérhető. Az alapértelmezett érték `24`. Ezen időszak után a limit flag automatikusan törlésre kerül, és a szinkronizálás folytatódik.
- `BandwidthTracking__TrackUploadBytes`: Ez megadja, hogy a feltöltési sávszélességet is kell-e követni (true/false). Az alapértelmezett érték `false`. A legtöbb IMAP szolgáltató csak a letöltéseket korlátozza, így ez általában nem szükséges.

### 🎯 Kiválasztási beállítások {#selection-settings}
- `Selection__MaxSelectableEmails`: Az e-mailek maximális száma, amely egyszerre kiválasztható.

### 👁️ Beállítások megtekintése (Adatvédelem és Megjelenítés) {#view-settings-privacy-display}
- `View__DefaultToPlainText`: Vezérli az e-mail alapértelmezett megtekintési módját az adatvédelem és a nyomon követés megelőzésére (true/false). Az alapértelmezett érték `false`.
  - `true` beállítással: Az e-mailek alapértelmezés szerint szöveges (plain-text) módban nyílnak meg, megakadályozva a nyomon követési pixel, külső képek és web-beaconok automatikus betöltését. Ez ajánlott az adatvédelmi és a nyomon követési concerns-szel kapcsolatban igényes felhasználóknak.
  - `false` beállítással: Az e-mailek alapértelmezés szerint HTML módban nyílnak meg, megjelenítve a formázott e-mailt képekkel és stílusokkal.
  - A felhasználók az e-mail részletei oldalon egy gomb segítségével váltogathatnak a HTML és a plain-text nézetek között (csak akkor látható, ha mindkét formátum elérhető).
  - A "Full View" link figyelembe veszi a jelenleg kiválasztott megtekintési módot.

- `View__BlockExternalResources`: Megblokkolja a külső erőforrásokat (távoli képek, külső CSS, külső szkriptek, webes betűtípusok stb.) a HTML e-mail nézetekben a nyomon követés megelőzésére és a magánélet javítása érdekében (true/false). Az alapértelmezett érték `false`.
  - `true` beállítással: A külső erőforrásokat kiszűrik, amikor HTML e-maileket jelenítünk meg. Csak az inline tartalmak és a data URI-k (beleértve a `cid:` hivatkozáson keresztületi inline csatolmányokat) jelennek meg.
  - `false` beállítással: A HTML e-mailek az összes eredeti külső erőforrásukkal együtt jelennek meg.
  - **Fontos**: Ez a beállítás csak az e-mail **megjelenítésére** hatályos. A archivált e-maileket az adatbázisban változatlanul tároljuk, az összes eredeti tartalommal együtt.
  - A blokkolt erőforrások közé tartozik:
    - Távoli képek (nyomon követési pixel, külső szervereken tárolt képek)
    - Külső CSS stíluslapok
    - Külső betűtípusok @font-face használatával
    - Külső CSS importálások @import segítségével
    - Külső háttérképek
  - Engedélyezett erőforrások:
    - Data: URI formátumban beágyazott inline képek
    - cid: URI hivatkozással hivatkozott inline csatolmányok
    - Inline CSS stílusok és stílus tagek
  - Ez a beállítás függetlenül működik a `DefaultToPlainText` beállítástól, és további adatvédelmi réteget biztosít a HTML e-mailek megtekintésekor.

### 📊 Dashboard Beállítások {#dashboard-settings}

- `Dashboard__ShowDirectionSplits`: Meghatározza, hogy a számláló kártyák tartalmazzák-e a beérkező és kimenő részeket, illetve hogy a fiókkártya tartalmazza-e a különböző domainok számát. Az alapértő érték `true`. Ha `false` értékre állítjuk, a számok nem számoltak, hanem kiszámoltak és elrejtettek: a számlálók egyszerű számot adnak meg, és a csatolások számlálója leáll a levélhez való kapcsolódásról, ami az egyetlen lekérdezés, amit ezek a részek tesznek.
- `Dashboard__SelectablePeriods`: Meghatározza, hogy a dashboard diagramok kínálnak-e fel felbontást, időszakot és nyilasokat a mozgatáshoz. Az alapértő érték `true`. Ha `false` értékre állítjuk, a diagramok az utolsó tizenkét hónapot havi bontásban és az egész archívum küldőit mutatják, a diagram végpontja úgy válaszol, mintha nem is létezne, és a legrégebbi küldési dátumot nem keresik fel.
- `Dashboard__CacheSeconds`: Mennyi ideig tartják a kiszámolt dashboard statisztikákat (összesítések a beérkező és kimenő bontással, fiókonkénti számok, diagram sorozatok, legnépszerűbb küldők, legutóbbi e-mailek, adatbázis mérete) a szerver memóriában tárolt gyorsítótárában (in-memory cache). Az alapértő érték `60` másodpercig. Ha `0` értékre állítjuk, kikapcsolódik a gyorsítótárazás, és a statisztikák mindig újra számolódnak. A felbontás és időszak szerinti egyes diagramválasztás külön tárolódik a gyorsítótárazásban, így egy dashboard, amely váltogat a választások között, minden választáshoz egyetlen bejegyzést tárol. A magasabb értékek csökkentik az adatbázis terhelését nagyobb környezetekben, de cserébe elavultabb számokat eredményezhetnek. A szinkronizálási állapot jelzéseket, a tárolási értékeket és a legutóbbi e-mailek listát mindig élőben veszik fel, és ezek nem érintettek ettől a gyorsítótárból.
- `Dashboard__RefreshIntervalMinutes`: Milyen gyakran számolja újra a `DashboardStatsRefreshService` háttérszolgáltatás a költséges dashboard összesítéseket (összesített számok a beérkező és kimenő bontással, fiókonkénti számok, a fiók domainjeinek száma, az alapértelmezett diagram sorozat a legnépszerűbb küldőkkel, adatbázis mérete) a `DashboardStatsCache` adatbázis táblába. Több millió e-mailt tartalmazó telepítéseknél a dashboard ezeket a készített értékeket olvassa ki a teljes archívum összesítése helyett a lekérdezési útvonalon, ami a ~10 másodperces első betöltést millisekondokra csökkenti. A diagram végpont a megadott választásra (év szerinti hónapok, beérkező küldők, az aktuális időszak) ugyanabból az egyesből válaszol, így visszatéréskor az első megjelenítés száma látható; minden egyéb választás a lekérdéskor számolódik ki, és a fent említett in-memory gyorsítótárban tárolódik. Az alapértő érték `15` perc. Ha `0` értékre állítjuk, kikapcsolódik a háttérfrissítés; ilyenkor a dashboard újra élőben számolja a statisztikákat (a fenti in-memory gyorsítótár továbbra is alkalmazódik). A megjelenített értékek akár a konfigurált intervallummal háttor elmaradhatnak a tényleges archív állapot mögött. Egy sor, amelyet a jelenlegiíínél eltérő `ShowDirectionSplits` vagy `SelectablePeriods` értékekkel számoltunk ki, nem használható; a dashboard élőben számol, amíg meg nem történik a következő frissítés.

### 🔄 Feladat Beállítások {#jobs-settings}
- `Jobs__RefreshSeconds`: Mennyire gyakran tölti újra magát a háttérfeladatok oldal, amíg egy böngészőfül nyitva tartja azt. Az alapértelmezett érték `30` másodperc. A `0` érték beállítása kikapcsolja az automatikus újratöltést, így kézzel frissíthető az oldal. Minden újratöltés az összes nyolc forrásból építi újra az oldalt, ezért sok fiókkal rendelkező telepítések esetén a hosszabb intervallum csökkenti a terhelést, amelyet az oldalon nyitott minden egyes fül megszámít.

### 🗃️ Npgsql beállítások {#npgsql-settings}
- `Npgsql__CommandTimeout`: Az adatbázis-parancsok időtúllatása másodpercekben.

### 📥 Feltöltési beállítások {#upload-settings}
- `Upload__MaxFileSizeGB`: A feltöltések maximum fájlmérete GB-ban.
- `Upload__KeepAliveTimeoutHours`: A feltöltések élettartamának lejárati ideje órában.
- `Upload__RequestHeadersTimeoutHours`: A kéréstovábbítás (request headers) timeout értéke órában.

### 📂 Helyi importálási beállítások {#local-import-settings}
- `LocalImport__AllowedPaths__0`, `LocalImport__AllowedPaths__1`, stb.: A helyi könyvtárak fehérlistája, amelyből a CLI importálási parancsok (`--import-mbox`, `--import-eml`) olvasási jogosultsággal rendelkeznek. Minden egyes bejegyzés egy elérési út a konténeren belül. Az importálási fájlokat valamelyik ilyen könyvtárba kell csatolnia a Docker volume-ok segítségével. Alapértelmezett: `/data/import` (automatikusan `/app/uploads`-re állítva, ha nincs megadva).
  - Amikor a `docker exec` eszközt használja az importálási parancs futtatásához, a `--file` paraméteren keresztül megadott fájl elérési útnak ezen engedélyezett utak egyikén belül kell lennie.
  - Ez a biztonsági intézkedés megakadályozza a tetszőleges fájlrendszer-hozzáférést a CLI parancsok révén.
  - Különböző importforrásokhoz több út is konfigurálható.
  - Lásd a [CLI parancsok](CLI.md) részletes használati útmutatót.

### 📬 SMTP Ingest Beállítások {#smtp-ingest-settings}
Az opcionális SMTP listener fogadja az upstream MTA által küldött leveleket, és azokat a hozzárendelt fiókokba archiválja. Alapértelmezés szerint le van engedélyezve, és soha nem küld leveleket. A hozzárendelési szabályokért, a Mailcow journaling folyamatért és a TLS-ről olvasd el az [SMTP Ingest guide](SmtpIngest.md) dokumentációt.
- `SmtpIngest__Enabled`: Bekapcsolja a listenert (alapértelmezett `false`).
- `SmtpIngest__Endpoints__0__Address`, `SmtpIngest__Endpoints__0__Port`, stb.: Figyelő socketek. Ismételd a blokkot több végpont esetén. Alapértelmezett cím `127.0.0.1`, alapértelmezett port `2525`.
- `SmtpIngest__Endpoints__0__ImplicitTls`: `true` az első byte-tól TLS-t vár (SMTPS); `false` tanúsítvánnyal STARTTLS-t kínál (alapértelmezett `false`).
- `SmtpIngest__Endpoints__0__CertificatePath`, `SmtpIngest__Endpoints__0__CertificatePassword`: PFX/PKCS#12 tanúsítvány és annak jelszava. Tanúsítvány nélkül a port plain text.
- `SmtpIngest__MaxMessageSizeMb`: A legnagyobb elfogadott üzenet MB-ben (alapértelmezett `100`).
- `SmtpIngest__DefaultFolder`: Az archivált e-mailnél tárolandó mappa neve (alapértelmezett `INBOX`).
- `SmtpIngest__AcceptUnknownRecipients`: `true` elfogad egy nem hozzárendelt címzettet, és a DATA után `250` válaszszal eldobja az üzenetet; `false` RCPT szinten utasítja el `550` hibaussal (alapértelmezett `true`).
- `SmtpIngest__RequireAuthentication`, `SmtpIngest__Username`, `SmtpIngest__Password`: AUTH igénylés egyetlen konfigurált hitelesítő adóval (alapértelmezett `false`). Minden végpontnak szüksége van tanúsítványra (`CertificatePath`): `AUTH` csak TLS felett érhető el, és tanúsítvány nélkül minden üzenet `530` hibaussal elutasításra kerül. Lásd: [Authentication needs TLS](SmtpIngest.md#authentication-needs-tls).
- `SmtpIngest__DeliveryLogRetentionDays`: Napokban megadott korlár, amelynél az átadási napló (delivery log) sorait az adatbázis karbantartás törli (alapértelmezett `30`, `0` megőrzi őket).

### 📄 📄 CSV import beállítások {#csv-import-settings}
- `CsvImport__MaxRows`: Egyetlen tömeges import során feldolgozott CSV sorok (postafiókok) maximális száma. Az alapértelmezett érték `5000`. Növelje ezt az értéket nagy telepítések esetén; csökkentse a hatást egyetlen import futtatása után a megadott adatbázsterhelésre.
- `CsvImport__MaxFileSizeBytes`: A feltöltött CSV fájl maximális engedélyezett mérete (байtban). Az alapértelmezett érték `10000000` (10 MB). Szükség esetén állítsa ezt az értéket az upload limitekhez igazodva.
- A CSV útján kereszteni tömeges IMAP fiók importálás részletes használati útmutatóért tekintse meg a [Account Import Guide](Account-Import.md) dokumentációt.

### 📤 Audit Export beállítások {#audit-export-settings}
A könyvszámadat exportálási oldal beállításai (csak admin számára, a Logs oldalról elérhető). Az export egy ZIP csomagot generál a meglévő archivából, amely táblázatos tömegadatokat (INDEX.XML + CSV táblák + DTD) tartalmaz a külső audit eszközök számára. A használati részletekért lásd a [Audit Data Export Guide](AuditExport.md) dokumentációt.
- `AuditExport__DataSupplierName`: A "Data supplier name" űrlapmez défaut értéke, amely az exportált indexfájlban azonosítja az organizációját. Alapértelmezett: üres.
- `AuditExport__DataSupplierLocation`: A "Data supplier location" űrlapmez défaut értéke (pl. székhely). Alapértelmezett: üres.
- `AuditExport__Comment`: A "Comment" űrlapmez défaut értéke, amely szabad szövegként szerepel az exportált indexfájlban. Alapértelmezett: üres.
- `AuditExport__OutputDirectory`: A generált ZIP fájlok tárolására szolgáló könyvtár. A relatív útvonalakat az app content root gyökérteljes terhadap oldják fel. Alapértelmezett: `exports/audit`.
- `AuditExport__RetentionDays`: A napok száma, amely után a befejezett export fájlokat a napi tisztítás törli. Alapértelmezett: `30`.
- `AuditExport__MaxRangeYears`: A megengedett maximum különbség az export időszak kezdete és vége között. Alapértelmezett: `10`.
- A űrlapmezeket ezek a défaut értékek töltik meg előre, de az exportonként szerelést módosíthatók.
- Minden export egy kezdő és egy eredmény bejegyzést ír az access logba (típus: "Audit Data Export"), így a történet revision-biztos az adatbázis-féle schéma változás nélkül is.

### 🔒 Törlési szabályzat beállításai {#deletion-policy-settings}

- `DeletionPolicy__DeletionAllowed`: Ez határozza meg, hogy engedélyezett-e a archivált e-mailek manuális törlése (true/false). Az alapértelmezett érték `true`. Ha `false` értékre van állítva:
  - Az összes archivált e-mail le van zárva (`IsLocked = true`) az induláskor aຖານාபதி (database) compliance trigger segítségével, megakadályozva a módosítást vagy törlést aຖານාபதி szinten.
  - A manuális törlés (egyesével és tömegesen) blokkolva van az alkalmazás szintjén, egy hibaüzenettel együtt.
  - Az oszlop alapértelmezett értékét úgy állítják át, hogy az újból importált e-mailek is le legyenek zárva.
  - A jelenlegi szabályzat állapota minden indításkor a logolásra kerül az AccessLogs táblába (a Logs oldalon a "Deletion Policy" bejegyzésekként látható) az auditálhatóság érdekében.
  - A helyi tárolási időhöz (retention) kapcsolódó törlés mentesül: a konfigurált tárolási időhöz tartozó e-maileket továbbra is törlik (a törlési folyamat során a törlés előtt azonnal feloldják őket).
- `DeletionPolicy__MaxBulkDeleteEmails`: A szűrőalapú tömeges törlés felső határa (*Delete all matches*). Az alapértelmezett érték `100000`. Ha egy szűrő több e-maillel megegyezik, mint a megengedett, a rendszer üzenetkel kéri a szűrő szűkítését; a folyamat soha nem törli le a listát néma módon. A tárolási szabályzat által lezárt e-maileket kihagyja és a folyamat állapotában jelzi, nem pedig feloldja őket. A folyamat újra ellenőríti ezt a határt és a `DeletionPolicy__DeletionAllowed` értékét az induláskor, így egy szabályzatváltozás előtt sorba állított folyamat leáll, ahelyett, hogy a régi beállítással futna le.
- `DeletionPolicy__RequireReason`: Amikor `true`, minden manuális e-mail törlés (egyetlen törlés, kiválasztott törlése, minden egyező törlése) legfeljebb 500 karakter hosszú, nem üres indoklás megadását igénylik. A lekezelhető indoklás tárolásra kerül a törléshez tartozó hozzáférési log bejegyzésben (`AccessLogs.DeletionReason`), ami a Logs oldalon látható, és visszatér az admin REST API keresztül. Az alapértelmezett érték `false`, amely változatlanul kezeli a meglévő törlési folyamatot.
- **Változatlanság védelem (Immutability protection):** Amikor `IsLocked = true`, aຖານාபதி compliance trigger (`prevent_locked_email_changes`) blokkol MIND ANYEN módosítást az e-mail soron — minden oszlop védve van, nem csak egy meghatározott mezőlista. Az egyetlen mentesült oszlopok a `IsLocked` maga (hogy a tárolási törléshez és az indulási szabályzat alkalmazáshoz szükséges feloldás lehetséges maradjon), valamint a `FolderName` (hogy az IMAP szinkronizálás frissíthesse a mappát, ha egy e-mail a szerver oldalon mozog). A védelem oszlopfüggenséget nem vall (JSONB alapú összehasonlítás), és automatikusan lefedi a későbbi schéma bővítéseket is.

### 🕐 Időzóna beállítások {#timezone-settings}
- `TimeZone__DisplayTimeZoneId`: Az időzóna, amely az e-mailek időbélyegének megjelenítéséhez használatos a felületen. IANA időzóna azonosítókat használ (pl. "Europe/Berlin", "Asia/Tokyo"). Az alapértelmezett érték a "Etc/UCT" a háttatörténeti kompatibilitás érdekében. Az e-mailek importálásakor az időbélyegeket erre az időzónára konvertáljuk a megjelenítés érdekében.

### 🎉 ReleaseNotes Settings (Version Update Splash Screen) {#releasenotes-settings-version-update-splash-screen}
- `ReleaseNotes__AppVersion`: A verzió karakterlánc, amelyet ez az példány jelent. Ezt a GitHub release tagekkel hasonlítjuk össze, hogy eldöntsük, létezik-e újabb kiadás. Ha üres, a changelog a fordított assembly verzióra tér vissza, és a update hint kikapcsolt marad.
- `ReleaseNotes__Enabled`: A verziófrissítési splash screen engedélyezése vagy kikapcsolása (true/false). Az alapértelmezett érték `true`. Ha engedélyezve van, az adminisztrátorok egy egyszeri changelog modalt fognak látni az alkalmazás frissítése után, amely a GitHub Releases oldalról lekelt verzióhoz tartozó release note-okat mutatja. Minden adminisztrátor el tudja tüntetni a modalt, és ez csak egy új verzió esetén jelenik meg újra. Állítsa `false` értékre a funkció teljes kikapcsolásához, beleértve az update hintet is.
- `ReleaseNotes__UpdateHintEnabled`: Mutasson-e egy kis toast értesítést a jobb alsó sarokban az adminisztrátorok számára, ha a GitHub újabb stabil kiadást tesz közzé, mint a telepített verzió (true/false). Az alapértelmezett érték `true`. A toast linkel az adott kiadáshoz, és a böngészőben verzióonként egyszer tüntethető el. A draft és prerelease kiadások figyelmen kívül maradnak. `ReleaseNotes__AppVersion` igénylés; nélküle nem jelenik meg értesítés.
- `ReleaseNotes__UpdateCheckIntervalHours`: Milyen gyakran frissüljön a GitHub kiadási lista, órában megadva. Az alapértelmezett érték `6`. A rövidebb intervallum gyorsabban láthatóvá teszi az új kiadást egy folyamatosan futó példány esetén, a hosszabb pedig csökkenti a GitHub API hívások számát. A minimum `1`.
- `ReleaseNotes__RequestTimeoutSeconds`: Egy GitHub API kérés timeout értéke, másodpercekben. Az alapértelmezett érték `10`. Ha lejárt, a changelog és az update hint kikapcsolt maradnak az adott megkísérlésnél, ahelyett hogy nyitva tartanák a kérést; a következő ellenőrzés megpróbálkozik újra.

### 🔧 Adatbázis karbantartási beállítások {#database-maintenance-settings}
- `DatabaseMaintenance__Enabled`: Az automatikus napi adatbázis karbantartás engedélyezése vagy kikapcsolása (true/false). Az alapértelmezett érték `false`. Ha engedélyezve van, a rendszer automatikusan futtat VACUUM ANALYZE műveleteket az adatbázis teljesítményének optimalizálása és a felesleges adatok (bloat) megelőzése érdekében. További részletekért lásd a [Database Maintenance Guide](DatabaseMaintenance.md) dokumentációt.
- `DatabaseMaintenance__DailyExecutionTime`: Az az időpont a nap folyamán, amikor az adatbázis karbantartásnak futnia kell, 24 órás formátumban (HH:mm). Az alapértelmezett érték `02:00`. Válasszon egy olyan időpontot, amikor a rendszer aktivitása alacsony.
- `DatabaseMaintenance__TimeoutMinutes`: A karbantartási műveletekhez megengedett maximális idő perces értékben. Az alapértelmezett érték `30`. Növelje ezt az értéket nagyobb adatbázázok esetén.

### 🧬 Melléklet de Duplikáció Beállításai {#attachment-deduplication-settings}
A melléklet de-duplikáció minden egyedi melléklet-payloadot csak egyszer tárol (SHA-256 alapú tartalom-adresszolás), és ez egy **alapvető funkció, amely mindig engedélyezve van** – szándékosan nincs be/ki kapcsoló. Csak az alábbi tömeges/ütemezési paraméterek állíthatók be. A teljes részletért lásd a [Attachment Deduplication Guide](AttachmentDeduplication.md) dokumentációt.

- `AttachmentDeduplication__BatchSize`: Az egyszeri háttérben futó, már meglévő adatok migrációja során tranzakciónként migrált meglévő mellékletek száma. Az alapértelmezett érték `200`. A nagyobb értékek gyorsabban migrálnak, de több memóriát/adatbázis-terhelést igényelnek batchenként.
- `AttachmentDeduplication__DelayBetweenBatchesMs`: Opcionális szünet (millisekundyban) a migrációs batchek között a busy rendszereken tapasztalható adatbázis-terhelés korlátozására. Az alapértelmezett érték `0` (nincs szünet).
- `AttachmentDeduplication__StartupDelaySeconds`: Késleltetés (másodpercekben) az alkalmazás indítása után, mielőtt a háttérben futó migráció megkezdődne, hogy a schéma-migrációnak legyen ideje befejeződni. Az alapértelmezett érték `20`.
- `AttachmentDeduplication__OrphanCleanupIntervalHours`: Az állandóan futó garbage collection intervalluma (órákban), amely eltávolítja azokat a melléklet-payloadokat, amelyekre már egyetlen e-mail sem hivatkozik. Az alapértelmezett érték `12`. Ez függetlenül fut `DatabaseMaintenance__Enabled` folyamattól.
- `AttachmentDeduplication__CommandTimeoutSeconds`: Adatbázis parancs timeout (másodpercekben) a migrációs batch műveleteknél (INSERT SHA-256 hasholással és UPDATE). Az alapértelmezett érték `300` (5 perc). Növelje ezt az értéket nagyon nagy adatbázok vagy mellékletek esetén, vagy csökkentse, ha gyorsabb hibalehetőséget szeretne elérni. Ha egy batch még mindig timeoutot idéz elő, a szolgáltatás automatikusan megpróbálkozik a batch méretének felétesítésével.

### 💾 Fiók tárolási beállítások {#account-storage-settings}

A fiókonkénti tárolás megjelenítése mutatja az adatbázis tárolási felhasználását (minden e-mail mez + csatolások) az Adاتboard "Account Overview" táblázatban és a MailAccounts "Show All" táblázatban. Egy autark háttérszolgáltatás (`AccountStorageRefreshService`) kiszámítja az értékeket az oszloponkénti PostgreSQL `pg_column_size` összeadásaával (minden e-mail mezét lefedve anélkül, hogy az e-mail törzsét kellene beolvasnia), és elmenti őket a `AccountStorageCache` táblázatba. Ez a szolgáltatás függetlenül fut a `DatabaseMaintenance__Enabled`-tól.

- `AccountStorage__Enabled`: A tárolás frissítő szolgáltatásos engedélyezése vagy kikapcsolása (true/false). Az alapértelmezett érték `true`. Ha engedélyezve van, a szolgáltatás indításkor folytatható feltöltést (backfill) végez a függő chờó fiókokra (hibatűrő a `AccountStorageBackfillState` révén), majd ezután napi teljes frissítést. Ha kikapcsolva van, a tárolási értékek csak akkor frissülnek, ha e-mailek szinkronizálódnak, importálódnak vagy törlődnek, de a megjelenített értékek idővel elavulhatnak.
- `AccountStorage__DailyExecutionTime`: A nap folyamán meghatározott időpont (24 órás formátum `HH:mm`) az összes fiók napi teljes frissítéséhez. Az alapértelmezett érték `02:30`. Válasszon egy olyan időpontot, amikor a rendszer aktivitása alacsony.
- `AccountStorage__BackfillDelayMs`: Késleltetés (millisekundumban) a fiókok között az indítási kezdeti feltöltés során. Az alapértelmezett érték `5000`. Az alacsonyabb értékek felgyorsítják a feltöltést, de növelik az adatbázis terhelését; nagyon nagy archívumok esetén emelje ezt az értéket az adatbázis túlterhelésének elkerülése érdekében.
- `AccountStorage__RefreshBatchDelayMs`: Késleltetés (millisekundumban) a fiókok között a napi teljes frissítés során. Az alapértelmezett érték `1000`. Az alacsonyabb értékek felgyorsítják a frissítést, de növelik az adatbázis terhelését; nagyon nagy archívumok esetén emelje ezt az értéket.
- `AccountStorage__CommandTimeoutSeconds`: Adatbázis parancs timeout (másodpercben) a fiókonkénti tárolás kiszámításához (`pg_column_size` egy fiók összes során). Az alapértelmezett érték `300` (5 perc). A kiszámítás minden e-mail sort beolvas, beleértve a TOAST adatokat is, ami nagyon nagy archívumok esetén (250k+ e-mail) jóval egy perc felett is eltarthat; a korábbi 30 másodperces Npgsql alapértelmezett értéke miatt a frissítés néma módon elbukott, és az adatlap elavult értékeket mutatott. Emelje ezt az értéket, ha a kiszámítás még mindig timeoutot idéz az Ön archívumánál.

> 💡 **Megjegyzés**: A tárolási értékek azonnal frissülnek minden e-mail szinkronizálás, importálás vagy megőrzési (retention) törlés után, így a megjelenített értékek a napi frissítés nélkül is naprakész maradnak. A napi frissítés egy biztonsági háló, amely kiszúrja az átmeneti eseteket (pl. közvetlen adatbázis-módosításokat).

### 📝 Naplózási beállítások {#logging-settings}
- `Logging__LogLevel__Default`: Az alkalmazás alapértelmezett naplózási szintje. A rendelkezésre álló szintek: `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical`, `None`. Az alapértelmezett érték: `Information`.
- `Logging__LogLevel__Microsoft_AspNetCore`: A naplózási szint az ASP.NET Core framework üzenetekhez. Alapértelmezett: `Warning`.
- `Logging__LogLevel__Microsoft_EntityFrameworkCore_Database_Command`: A naplózási szint az Entity Framework adatbázis parancsokhoz. Alapértelmezett: `Warning`.

### 🛡️ Biztonsági beállítások {#security-settings}
- `AllowedHosts`: A host nevek pontos félütközővel tagolt listája, amelyeket az alkalmazásnak megengedett kiszolgálni. Ez segít megelőzni az HTTP Host header támadásokat. Példa: `AllowedHosts=mailarchiver.example.com;www.mailarchiver.example.com`. **Fontos**: Ne használjon `*`-t termelési környezetben, mivel ez kikapcsolja a host header validációt.

#### 🔐 Hitelesítő adatok titkosítása tároláskor {#credential-encryption-at-rest}
A levél számlák hitelesítő adatai (IMAP jelszó, M365 client secret és MSA OAuth tokenek) az adatbázisban titkosítva tárolhatók. A titkosítási kulcs az adatbázis **kívül** marad (környezeti változó / Docker secret), így az adatbázis mentés (dump) önmagában sem elég a hitelesítő adatok leolvasásához.

- `Security__CredentialEncryptionKey`: Base64 kódolt 256 bites (32 byte) kulcs (key encryption key). Generáljon ilyen kulcsot a következő paranccsal:
  ```bash
  openssl rand -base64 32
  ```
  A değeri beállítása környezeti változóként történik (ajánlott: `Security__CredentialEncryptionKey` a compose fájlban vagy a konténer környezetben). Az alkalmazás nem támogatja a `_FILE` stílusú Docker secreteket — ha Docker secret-et használ, csengessen bele (mount), és töltse be a tartalmát a környezeti változóba az entrypoint során. Soha ne tárolja a kulcsot a `appsettings.json`-ban. Amikor egy kulcs konfigurálva van, a hitelesítő adatokat íráskor titkosítják, és egy háttérszolgáltatás egyszer titkosítja a meglévő plain text hitelesítő adatokat is.
- `Security__EncryptAccountCredentials`: Az új/frissített hitelesítő értékek titkosításának engedélyezése vagy tiltása (true/false). Az alapértelmezett érték `true`. Ha nincs konfigurálva kulcs, a hitelesítő adatok plain text formátumban tárolódnak, és a folyamat megindításakor figyelmeztetés kerül a logokban — a meglévő telepítések nem érintettek, amíg meg nem adjon egy kulcsot.
- `Security__CredentialEncryptionBackfill`: Arról, hogy a háttérszolgáltatnak a folyamat megindításakor titkosítania kell-e a meglévő plain text hitelesítő adatokat (true/false). Az alapértelmezett érték `true`. Konfigurált kulcs nélkül semmit nem tesz.
- `Security__CredentialEncryptionKeyPrevious`: Opcionális korábbi kulcs, amely csak azzal titkosított értékek feltöréséhez (dekrétálásához) használható (kulcscsere esetén). Az új értékek mindig a `Security__CredentialEncryptionKey` kulccsal kerülnek titkosításra.

  > ⚠️ **Kulcscsere (Key rotation)**: a csere után tartsa konfigurálva a `Security__CredentialEncryptionKeyPrevious`-at **amíg minden hitelesítő adat újravрéseltésre nem került** (például a fiók szerkesztésével vagy egy automatikus OAuth token frissítésével) — az óregi kulccsal titkosított meglévő értékek *nem* kerülnek automatikusan új titkosítás alá az új kulccsal. Amikor eltávolítja a korábbi kulcsot, minden olyan hitelesítő adat, amely még ezzel a kulccsal van titkosítva, olvashatatlanná válik, és újra be kell adni. Amíg konfigurálva van, olyan biztonságosan kell kezelni, mint a jelenlegi kulcsot.

> ⚠️ **Tartsa biztonságban a kulcsot**: A kulcs hiányában a titkosított hitelesítő adatok nem állíthatók vissza, és újra kell őket adni. Tartsa meg a kulcsot a adatbázis mentéseivel együtt (de külön is) biztonságos mentésként.
>
> 💡 **Meglévő telepítések**: Frissítsen biztonságosan — amíg nincs beállítva `Security__CredentialEncryptionKey`, semmi sem változik. Konfigurálja a kulcsot, amikor készen áll; a meglévő plain text hitelesítő adatok olvashatóak maradnak, és a háttérben titkosításra kerülnek.

### 🔐 OIDC Konfiguráció {#oidc-configuration}

Az OpenID Connect hitelesítés részletes beállítási útmutatóért lásd a [OIDC Implementation Guide](OIDC_Implementation.md) dokumentációt.

#### Alapvető OIDC Beállítások {#basic-oidc-settings}
- `OAuth__Enabled`: Az OIDC hitelesítés engedélyezése vagy letiltása (true/false)
- `OAuth__Authority`: Az OpenID Connect authority URL (pl. https://sts.windows.net/{TENANT-ID}/ az Azure AD esetén)
- `OAuth__ClientId`: Az identitásszolgáltató által kiosztott client ID
- `OAuth__ClientSecret`: Az identitásszolgáltató által kiosztott client secret
- `OAuth__DisplayName`: Opcionális megjelenítési név, amely az OIDC bejelentkezési gombon és az automatikus átirányítási oldalon látható (pl. `PocketID SSO`). Ha elhagyják, az általános "Login with OAuth" felirat kerül alkalmazásra.
- `OAuth__ClientScopes__0`: Az első kért scope az identitásszolgáltatótól (openid)
- `OAuth__ClientScopes__1`: A második kért scope az identitásszolgáltatótól (profile)
- `OAuth__ClientScopes__2`: A harmadik kért scope az identitásszolgáltatótól (email)
- `OAuth__ResponseMode`: Az engedélyezési kérés opcionális response mode (`query`, `fragment` vagy `form_post`). Az alapértelmezett érték `form_post`, az ASP.NET Core alapértelmezett beállítása. Állítsa `query` értékre olyan szolgáltatók esetén, amelyek nem támogatják a `form_post`-ot, mint például a Synology SSO Server. Lásd: [Provider Compatibility](OIDC_Implementation.md#provider-compatibility).
- `OAuth__AutoApproveUsers`: Az új OIDC felhasználók automatikus jóváhagyása manuális adminisztrátori jóváhagyás nélkül (true/false). Az alapértelmezett érték `false`.

#### Felhasználói Provisioning Beállítások {#user-provisioning-settings}
- `OAuth__AutoApproveUsers`: Az új OIDC felhasználók automatikus jóváhagyása manuális adminisztrátori jóváhagyás nélkül (true/false). Az alapértelmezett érték `false`. Ha engedélyezve van, az OIDC szolgáltatón keresztül hitelesített felhasználók azonnal aktiválódnak, és hozzáférhetnek az alkalmazáshoz. Ha letiltva van (alapértelmezett), az új OIDC felhasználók inaktív állapotban kerülnek létrevetésre, és adminisztrátori manuális aktiválást igényelnek. Részletes információért lásd a [Auto-Approve OIDC Users](OIDC_Implementation.md#auto-approve-oidc-users) részt.
- `OAuth__AdminEmails__0`, `OAuth__AdminEmails__1`, stb.: E-mail címek, amelyek automatikusan adminisztrátorként kerülnek létrevetésre (provisioning). Azok a felhasználók, akik ezekkel az e-mail címekkel rendelkeznek, az első OAuth bejelentkezéskor aktív adminisztrátorként kerülnek létrevetésre, megkerülve a normál jóváhagyási folyamatot. Az e-mail címek összehasonlítása nem érzékeny a kis- és nagybetűkre.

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

## 🔑 Titkos adatkezelés term production környezetbe {#secrets-management-for-production}

A szenzitív adatok, például az adatbázis jelszavak, admin hitelesítési adatok és OAuth client secret értékek közvetlen hardkodálása a `docker-compose.yml` fájlba biztonsági kockázat, különösen, ha a fájlt a verziókezelőbe (version control) feltöltik. A javasolt megközelítés ezek az értékek externalizálása egy `.env` fájlba, amelyet a Docker Compose automatikusan betölt.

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

**Fontos**: A Docker Compose automatikusan olvassa be a `.env` fájlt ugyanabból a mappából — nem kell manuálisan hivatkozni rá. A `.env`-ben definiált összes változó elérhető a `docker-compose.yml`-ben a `${VARIABLE_NAME}` szintaxis használatával.

### 🐳 Adaptált `docker-compose.yml` {#adapted-docker-composeyml}

A telepítési lépésekből származó `docker-compose.yml`-at úgy kell módosítani, hogy a hardkodolt titkos adatok helyett helyőrzőket (placeholders) használjon:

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

### 📋 `.env.example` Sablon adminisztrátoroknak {#envexample-template-for-administrators}

Hozzon létre egy `.env.example` fájlt a tárhelyében (repository), amely sablonként szolgál más adminisztrátorok számára. Ez a fájl tartalmaz helyőrző értékeket és dokumentációt, de **nem tartalmaz valódi titkos adatokat**:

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

- **Használjon `.env.example`-ot sablonként**
- **Állítson be szigorú fájlengedélyeket** — Oltsa meg a hozzáférést a `.env` fájlhoz:
  ```bash
  chmod 600 .env
  ```
- **Használjon erős jelszavakat** — Generáljon hosszú, véletlenszerű jelszavakat (legalább 16 karakter), betűk, számok és speciális karakterek keverékével.
- **Korlátozza a `.env` fájl elérését** — Csak a Docker Compose-t futtató felhasználónak should legyen olvasási engedélye a `.env` fájlhoz.

## 🔒 Biztonsági megjegyzések {#security-notes}

- Használjon erős jelszavakat, és değiştirje a gyári hitelesítő adatokat. A jelszavak legalább 12 karakter hosszúak legyenek, és tartalmazzanak nagybetűket, kisbetűket, számokat és speciális karaktereket. Kerülje a gyakori szavak vagy könnyen kitalálható információk használatát.
- Üret környékben fontolná meg az HTTPS implementálását reverse proxy segítségével
- A PostgreSQL adatbázis rendszeres mentése javasolt. A részletes mentési és visszaállítási folyamatokért lásd a [Backup and Restore Guide](BackupRestore.md) dokumentációt.
