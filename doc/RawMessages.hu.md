# 📧 Original Message Storage {#original-message-storage}

[← Vissza a dokumentáció indexéhez](index.md)

## 📋 Overview {#overview}

Alapértelmezés szerint az archívum az e-mail **解析ített részeit** tárolja: fejléceket, szöveges és HTML törzsszövegeket, valamint csatolmányokat. Egy exportált `.eml` ezekből a mezőkből épül fel újra.

Ez elegendő egy e-mail elolvasásához, de nem jelenti a **fogadott** üzenetet. Az átviteli kódolások (transfer encodings), a MIME határértékek (boundaries) és a fejléc-összehajtások (header folding) eltérhetnek az eredetitől, így az újraépített üzenet már nem igazolja a DKIM aláírását, a spamszűrők pedig másképp értékelik.

Ha az eredeti üzenet tárolása engedélyezve van, az archívum a teljes üzenetet megőrzi úgy, ahogy az megérkezett, a解析ített mezők mellett. A tárolt eredeti üzenet az, amit az archívum bizonyítani tud, hogy ténylegesen kézbesítve érkezett.

| | Csak解析ített mezők | Eredeti üzenet tárolásával |
| --- | --- | --- |
| Fejléc, törzsszöveg, csatolmányok | ✅ | ✅ |
| Byte-exact üzenet | ❌ | ✅ |
| DKIM aláírás igazolható | ❌ | ✅ |
| Forensikai célú használat (bíróság, audit) | korlátozott | ✅ |

## 🎯 Hol érhető el az eredeti üzenet {#where-the-original-is-served}

Tárolás után az eredeti üzenet minden olyan helyen visszatérül, ahol teljes üzenet várható:

| Hely | Mi történik |
| --- | --- |
| **Export EML** gomb az e-mail részleteな oldalán | Ha van tárolt eredeti üzenet, azt szolgálja ki, különben visszamenőleg az rekonstrukciót használja az olyan archivált e-maileknél, amelyeknél nincs eredeti üzenet. |
| **Restore to a mailbox** | Ha van tárolt eredeti üzenet, azt illeszti hozzá, különben visszamenőleg a rekonstrukciót használja az olyan archivált e-maileknél, amelyeknél nincs eredeti üzenet. |
| `GET /api/v1/emails/{id}/raw` | REST API letöltés, lásd a [REST API guide](API.md#download-original-message) dokumentációt. |
| `get_email_raw` | MCP eszköz, lásd a [MCP guide](MCP.md#get_email_raw) dokumentációt. |

A válasz jelzi, milyen formát kaptál meg, így a hívó a byte-ok vizsgálata nélkül is megkülönbítheti az igazi eredetit a rekonstruált üzenettől:

| Jel (Signal) | Jelentés |
| --- | --- |
| `X-Raw-Message-Source: imap` | Pontos másolat az IMAP szerverről (`BODY[]` úgy, ahogy megérkezett). |
| `X-Raw-Message-Source: graph` | Pontos másolat, a MIME tartalom, amit az Exchange visszaküldött. |
| `X-Raw-Message-Source: eml-file` | Pontos másolat, az importált `.eml` fájl tartalma. |
| `X-Raw-Message-Source: smtp` | Pontos másolat az SMTP `DATA` byte-okból, amelyeket a [SMTP ingest](SmtpIngest.md) futó tartomány fogadott fel. |
| `X-Raw-Message-Source: serialized` | Parsolt üzenet, amelyből újra kiírták. Azonos, kivéve, hogy a sorvégek CRLF-ek (MBox import, IMAP recovery fetch). |
| `X-Raw-Message-Sha256` | A tárolt eredeti üzenet SHA-256 értéke. |
| `X-Raw-Message-Reconstructed: true` | Nincs tárolt eredeti üzenet; az üzenetet újraépítették. Nincs ellenőrző összeg (checksum) fejléc. |
| `X-Raw-Message-Storage` | Backend, amiből az eredeti üzenetet beolvasta (`postgres` vagy `filesystem`). |

A fájlnév is jelzi ezt: `email-{id}-original-...eml` a tárolt eredeti üzenethez, `email-{id}-...eml` a rekonstrukcióhoz.

Ha a tárolt eredeti üzeset **nem felel meg az ellenőrző összegnek (checksum failure)**, az exportálást és a visszaállítást hibaüzenettel visszautasítják. Ha a rekonstruált üzenetet adnák vissza helyette, az elfedné azt, hogy a leltári másolat módosult, ami pontosan olyan, amit egy archiválásnak soha nem szabad tennie.

A visszaállítás beolvassa a tárolt eredeti üzenetet, majd a szolgáltató kliense keresztül illeszti hozzá, így a posta látça (mailbox) megkapja az eredeti fejléceket és a MIME struktúrát. IMAP esetén a kliens az üzenetet újra serializálja, így a hálózat feletti pontos byte-folyamat nem garantált. Microsoft 365 esetén az archivált byte-ok változatlanul travels, mivel a Graph elfogadja az üzenetet MIME formátumban. Magát a leltári másolatot soha nem módosítjuk.

## ⚙️ Beállítások {#settings}

Minden beállítás a `RawMessages` szekcióban vagy környezeti változóként található meg a `RawMessages__` előtaggal.

| Beállítás | Alapértelmezett | Leírás |
| --- | --- | --- |
| `RawMessages:Enabled` | `false` | Minden új archivált e-mail eredeti üzenetét tárolja. Azon e-maileknek, amelyek az bekapcsolás előtt kerültek archiválásra, nincs eredeti üzenetük. |
| `RawMessages:MaxMessageSizeMb` | `50` | Az ennél nagyobb üzenetek az eredeti üzenet nélkül kerülnek archiválásra. `0` = nincs limit. |
| `RawMessages:IncludeGraph` | `true` | Microsoft 365 (Graph) fiókok esetén is tárolja az eredetit. Ez minden üzenetnél egy további Graph kérést igényel, amely a korlátozási (throttling) keretbe számít. |
| `RawMessages:Storage` | `postgres` | Ahely, ahol az üzenet byte-jai tárolásra kerülnek: `postgres` (az adatbázisban) vagy `filesystem` (gzip fájl az archiv mellett). Lásd: [Storage backend](#storage-backend). |
| `RawMessages:FileSystem:BasePath` | `RawMessages` | Az az elérési út, ahová az üzenetfájlokat írják, a alkalmazás tartalom gyökerehez (content root) viszonyítva. Ezt egy Dockerben csatlakoztatott (mounted) volumentől irányítsa. |
| `RawMessages:FileSystem:ShardDepth` | `2` | A két karakterből álló mappaszintek száma, amelyre az e-mail id el van osztva. A `2` 10 000 mappát ad, a `0` pedig sík szerkezettel rendelkezik. Ez alacsony marad a mappánkénti fájlszámot a nagy archivok esetén. |
| `RawMessages:FileSystem:VerifyChecksumOnRead` | `true` | Minden letöltéskor újrakalkulálja a fájl SHA-256 értékét, és összehasonlítja az archiváláskor rögzített ellenőrző összeggel (checksum). Az egyezés hiánya HTTP 500-as hibával szakítja meg a letöltést a módosított byte-ok szerverről történő továbbítása helyett. |

### Méretezés {#sizing}

A tárolás mérete körülbelül az egyes levelek méretének demultiplikálva (gy压缩 - gzip) megfelelő mérete mellett nő, a csatolásokkal együtt. A csatolások **nem** kerülnek deduplikálásra a tárolt eredeti üzeneten belül, így egy nagy csatolással rendelkező e-mail kétszer költséget visel egy csatolásért: egyszer a deduplikált csatolás-tárolóban, egyszer pedig az eredeti üzeneten belül. A tervezésnél körülbelül a **kétszeresének** kell számítani az olyan archiv adatbázis méretének, amely nem tartalmaz eredeti üzeneteket.

A beállítás engedélyezése nem tölti vissza a meglévő leveleket. Csak az új, archivált e-mailekhez készül el az eredeti üzenet.

## 💾 Tárolási háttér {#storage-backend}

A `Storage` beállítás határozza meg, hogy a bytek hol élnek. A **metadata sor mindig az
adatbázisban marad**, függetlenül attól, hogy mely háttér van konfigurálva, és tartalmazza a SHA-256 értéket, a méрtet, a felvételi forrást és (fájlok esetén) a relatív utat. Ez a sor teszi lehetővé a bhith, hogy a tárolt üzenet tartalma igazolható legyen.

### postgres (alapértelmezett) {#postgres-default}

A tömörített üzenet a `mail_archiver."RawMessages"` `Content` oszlopában található.
Ez az a viselkedés, amely az archiválásról mindig is ismert, és nem igényel extra tárhelyet.

Ezt akkor válaszd, ha az adatbázis már a mentési egységed, és egyetlen dolgot akarsz menteni és visszaállítani.

### filesystem {#filesystem}

Az üzenet a `{BasePath}/{xx}/{yy}/{id}.eml.gz` helyre kerül, ahol a `xx`/`yy` az e-mail azonosítóból származik.
Az adatbázis sor csak a metadatokat őrzi.

Ezt akkor válaszd, ha az archiválás elég nagy ahhoz, hogy az eredeti fájlok dominálják az adatbázis méretét, vagy ha a üzenetfájlokat olcsóbb vagy külön tárolóra szeretnéd helyezni.

!!! danger "Volume mountolása Dockerben"
    A gyelmezetes `BasePath` (`RawMessages`) a konténer **belsejében** a `/app/RawMessages` helyre oldódik ki.
    A bind mount nélkül ez a directory a konténer írható rétegéhez tartozik, így minden újrakreált konténer - beleértve a `docker compose down && docker compose
    up -d` parancsot, egy kép frissítést, vagy egy host újraindítást egy ideiglenes réteggel - elviszi magával minden tárolt eredeti fájlt, miközben az adatbázis sorok megmaradnak.

    Mindig mountold a directory-t a hostra, ha a filesystem háttért를 használod:

    ```yaml
    services:
      mailarchive-app:
        volumes:
          - ./raw-messages:/app/RawMessages
    ```

    A host útvonalat (itt `./raw-messages`) kell mentened. A konténer útvonalnak meg kell egyeznie a `RawMessages:FileSystem:BasePath` értékkel, vagy állítsd a `RawMessages:FileSystem:BasePath` értéket a választott
    mount pontra. Ha mozgatod a mountot, ügyelj rá, hogy a `BasePath` továbbra is erre mutasson: a tárolt `StoragePath` értékek relatívak, így továbbra is oldódni fognak ki.

### Háttér mód váltása {#switching-backends}

Az olvasási műveletek a minden egyes sorban rögzített tárolás szerint működnek, nem pedig a konfigurált beállítás szerint. Miután megváltoztattad a `Storage` értéket, a korábban archivált üzenetek továbbra is letölthetőek maradnak onnan, ahol vannak. A beállítás csak az **új** archivált levelekre vonatkozik.

A már tárolt adatok mozgatásához futtasd a tárolási migrációt. Nézd meg a
[CLI parancsokat](CLI.md#moving-stored-original-messages) a teljes referenciához:

```bash
# database -> filesystem
docker compose exec mailarchiver dotnet MailArchiver.dll \
  --migrate-raw-storage --from postgres --to filesystem

# filesystem -> database
docker compose exec mailarchiver dotnet MailArchiver.dll \
  --migrate-raw-storage --from filesystem --to postgres
```

Amit a migráció garantál:

- Minden üzenetet ellenőriznek a rögzített ellenőrzősumмен (checksum) a másolás előtt. Egy üzenet, amely hibás, a helyén marad és jelentésre kerül: egy sérült eredeti fájl soha nem lesz továbbított, és az egyetlen fennmaradó példánya sem kerül törlésre.
- A fájl csak akkor kerül törlésre, miután a mozgatást elvégző adatbázis tranzakció lefutott (commit), így egy megszakadt futás nem okozhat elvesztést aetlen példány esetén.
- A folyamat megszüntethető és folytatható. A munka a `StorageType` oszlop alapján történik, így a parancs újraindítása a még feldolgozatlan elekkel folytatja.
- A kilépési kód `1`, ha bármely üzenet elhasadt, különben `0`.

A migráció nem szükséges a bhith működéséhez. Csak akkor szükséges, ha a meglévő byte-okat a másik háttérbe kell mozgatni.

## 🛟 Mentés és visszaállítás {#backup-and-restore}

=== "postgres backend"
    Nincs extra teendő. Az eredetiek az adatbázis részét képezik, és a normál
    mentés (dump) részét képezik, lásd: [Backup and Restore](BackupRestore.md).

=== "filesystem backend"
    Mentse el a `BasePath` könyvtárat **egy साथ** az adatbázis mentésével.

    Az adatbázis visszaállítása a fájlok nélkül olyan sorokat hagy az archivumban,
    amelyek tartalma nem érhető el. A letöltés ilyenkor HTTP 404 hibát ad vissza a helyes
    helyett adott hibás tartalom helyett, az e-mailek pedig maguk továbbra is olvashatók
    a parsoolt (elemzett) mezőikből.

## 🗑️ Egy e-mail törlése {#deleting-an-email}

Egy e-mail törlésével az eredeti fájl is eltávolításra kerül: a megőrzési szabályok, a manuális egyedi vagy tömeges törlés, valamint egy teljes e-mail fiók törlése egyేgy folyamat részeként távolítja el a fájlt. A `postgres` backend használatával nincs további teendő, mivel a bájtok azon soron belül mozognak, amelyet a cascade már törölt.

A fájl az e-mail sor **commit** után kerül törlésre, soha előtte. A két lépés nem lehet egyetlen tranzakció, mivel a fájl nem része az adatbázis-tranzakciónak, ezért az egyiküknek a másodiknak kell lennie. Ez a sorrend a biztonságos: egy olyan törlés, amely elbukik vagy rollbackt vált ki (például egy zárolt rekord miatt), az eredetit érintetlenül hagyja, a két lépés közötti összeomlás pedig egy sor nélküli fájlt hagy maga után, amelyet az alábbi sweep visszaszerz. Az ellenkező sorrend egy olyan e-mail eredetijét zerstörtaná, amely még létezik.

**Az árva fájlok összegyűjtésre kerülnek.** Bármi, ami „lecsúszott”, beleértve a korábbi tisztázási folyamatok előtt létrehozott törlésekből maradt fájlokat is, eltávolításra kerül a `BasePath` periodikus sweepje által, amely minden fájlt összevet a sorokkal, és törli azokat, amelyekre már semmilyen e-mail nem hivatkozik:

| Beállítás | Alapértelmezett | Jelentés |
| --- | --- | --- |
| `RawMessages__FileSystem__OrphanCleanupEnabled` | `true` | Engedi vagy kikapcsolja a sweep funkciót |
| `RawMessages__FileSystem__OrphanCleanupIntervalHours` | `24` | Milyen gyakran fut le |
| `RawMessages__FileSystem__OrphanCleanupGraceHours` | `24` | Ebbennél fiatalabb fájlok soha nem érintettek |
| `RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds` | `300` | Késleltetés az első futás előtt, hogy a folyamatban lévő tárolási migráció először befejeződjön |

A kegyles időszak (grace period) teszi biztonságossá a sweepet: egy importálás fájlt ír le, mielőtt commitálná a rá mutató sort, és egy pillanatok geleden írt fájlt nem szabad árvaságként azonosítani. A megszakolt írás során félreírt `.tmp` fájlok is ugyanazon szabály alapján kerülnek összegyűjtésre. A `postgres` backend esetén a sweep semmit nem tesz, és még a directory-t sem járja végig.

## 🔍 Egy archivum ellenőrzése {#verifying-an-archive}

Az archiváláskor rögzített ellenőrzősum (checksum) teszi lehetővé az ellenőrzést.

- **Letöltéskor** (`VerifyChecksumOnRead=true`, az alapértelmezett) a fájlt hash-eltük és összevetjük. A nem egyezés HTTP 500 hibaillesztéssel elutasítja a letöltést.
- **A tároló migráció során** minden üzenetet ellenőrizünk a másolás előtt, mindkét irányban.
- **Ütemezve** (`RawMessages:IntegrityCheck:Enabled`, alapértelmezés szerint kikapcsolva) egy háttérfolyamat végigjárja az egész archivumot: minden tárolt eredeti üzenetet hash-elnek és összevetnek az archiváláskor rögzített ellenőrzősummal mindkét backend felől. A folyamat batch-alapú és újraindítás után is biztonságos: az üzenet-id-kursor és a folyamatban lévő pass számlálói egyetlen állapotsorban élnek, így az alkalmazás újraindításakor pontosan ott folytatódik, ahol az előző futás megállt, a befejezett pass pedig `IntegrityCheck:IntervalHours` után elölről kezdi. Minden eltérést, minden hiányzó fájlt és minden olyan eredeti üzenetet, amely nem olvasható vagy nem dekomprimálható, hibaszintű (error level) naplólogolás tartalmaz az e-mail id-vel és a hiba okával.

| Beállítás | Alapértelmezett | Jelentés |
| --- | --- | --- |
| `RawMessages__IntegrityCheck__Enabled` | `false` | Az ütemezett áttekintés be- vagy kikapcsolása |
| `RawMessages__IntegrityCheck__IntervalHours` | `168` | Milyen gyakran futjon le egy teljes pass |
| `RawMessages__IntegrityCheck__BatchSize` | `200` | Batch başına ellenőrzött sorok; a checkpoint batch-enként halad előre |
| `RawMessages__IntegrityCheck__StartupDelaySeconds` | `300` | Késleltetés az első pass előtt, hogy először befejeződjön az indítás |

Mivel a metaadat-sor az adatbázisban található, a byte-ok pedig a lemezön, az ellenőrzősum-összehasonlítás az egyetlen módja annak, hogy észrevegyük, ha egy fájlt az alkalmazmason kívül módosítottak.

## ⚠️ Tudniandóak {#things-to-know}

- **Az engedélyezés nem tölti vissza a régi adatokat.** Csak a váltás után archivált leveleknél lesz elérhető az eredeti változat.
- **A hiányzó eredeti üzenetet hiba esetén logolják.** Ha a rögzítés elutasításra kerül (a fenti üzenet `MaxMessageSizeMb`, nincs használható rögzítés), vagy a konfigurált backendre történő írás sikertelen, a log tartalmaz egy hibát az e-mail azonosítóval és a hiba okával együtt. Az e-mail az archivumban marad az eredeti változat nélkül; nincs automatikus visszatöltés és nincs újradáta.
- **A részletlap jelzi a hiányzó eredetit.** `RawMessages:Enabled` esetén a részletlap a fejléc felett egy figyelmeztetést jelenít meg. Kérdezi a tároló backendet, így egy eltűnt fájlrendszeri fájl is jelzésként jelenik meg. Az e-mail listában nincs soronkénti jelzés; ez túl sok helyet foglalna a státuszkoszlopban.
- **A rekonstruált üzenet nem az eredeti üzenet.** Azoknál az e-maileknél, amelyeknél nincs tárolt eredeti változat, minden letöltési útvonal egy újból felépített üzenetet ad vissza, és ezt `X-Raw-Message-Reconstructed: true` keresztül tájékoztatja a felhasználót.
- **A fájlrendszer két mentési egységet jelent.** Az adatbázis és az üzenet-mappát együtt kell visszaállítani, külön otherwise a sorok fennmaradnak a tartalom nélkül.
- **A `VerifyChecksumOnRead` CPU-t emészt.** Minden nagy üzenet letöltésekor dekompresszió és hashelés történik. Ne kapcsolja ki, hacan még nem mérhető problémát; ez az egyetlen védelem a lemezről történő néma módosítások ellen.
- **A tárolt eredeti változatot nem de-duplikálják.** Egy melléklet, amely sok e-mailben szerepel, egyszer kerül tárolásra a melléklet-tárolóban, de minden egyes e-mail esetében egyszer szerepel az eredeti üzeneten belül.
- **A törlés az eredetit is eltávolítja.** Az archiválás szabályai vagy kézi törlés esetén törölt e-mail minden tárolt eredetit is magával visz, fájl és sor szinten is. Semmi sem marad meg, amit az archivum már nem sorol fel.

## 🔗 Lásd tovább {#see-also}

- [CLI Commands](CLI.md#moving-stored-original-messages) - a teljes tárolási migráció
- [Setup and Parameters](Setup.md) - összes konfigurációs paraméter
- [REST API](API.md#download-original-message) - a `/raw` endpoint
- [MCP Server](MCP.md#get_email_raw) - a `get_email_raw` eszköz
- [Backup and Restore](BackupRestore.md) - mit kell menteni
- [Attachment Deduplication](AttachmentDeduplication.md) - hogyan tárolódnak a csatolmányok
