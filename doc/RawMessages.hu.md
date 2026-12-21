# 📧 Eredeti üzenet tárolása {#original-message-storage}

[← Vissza a dokumentáció indexéhez](index.md)

## 📋 Áttekintés {#overview}

Alapértelmezés szerint az archiválás megőrözíti az e-mail **bináris解析 részeit**: headed, szöveges és HTML lemezeket, valamint csatolmányokat. Egy exportált `.eml` ezekből a mezőkből épül fel újra.

Ez elegendő az e-mail elolvasásához, de nem jelenti a **megérkezett** üzenetet pontosan. Az átadási kódolások (transfer encodings), a MIME határértékek (boundaries) és a headed összetűlése (header folding) eltérhetnek az eredetitől, így az újraépített üzenet már nem igazolja a DKIM aláírását, a spamszűrők pedig mást értékelik.

Az eredeti üzenet tárolása esetén az archiválás megőrözni tudja a teljes üzenetet a megérkezés pillanatában, a feldolgozott mezők mellett. A tárolt eredeti üzenet az, amit az archiválás bizonyítani tud, hogy ténylegesen megérkezett.

| | Csak feldolgozott mezők | Tárolt eredeti üzenettel |
| --- | --- | --- |
| Headerek, lemez, csatolmányok | ✅ | ✅ |
| Pontos byte-szintű üzenet | ❌ | ✅ |
| DKIM aláírás ellenőrzése | ❌ | ✅ |
| Bűnügyi felhasználás (bíróság, audit) | korlátozott | ✅ |

## 🎯 Hol érhető el az eredeti üzenet {#where-the-original-is-served}

Tárolás után az eredeti üzenet minden olyan helyen visszatérésre kerül, ahol teljes üzenet várható:

| Hely | Mi történik |
| --- | --- |
| **Export EML** gomb az e-mail részletezési oldalán | Ha van tárolt eredeti üzenet, azt szolgálja ki; ha nincs, visszálapoz a rekonstruált üzenetre az olyan archivált e-mailek esetén, amelyeknél nem volt eredeti üzenet. |
| **Restore to a mailbox** | Ha van tárolt eredeti üzenet, azt kitermeli; ha nincs, visszálapoz a rekonstruált üzenetre az olyan archivált e-mailek esetén, amelyeknél nem volt eredeti üzenet. |
| `GET /api/v1/emails/{id}/raw` | REST API letöltés, lásd a [REST API guide](API.md#download-original-message) dokumentációt. |
| `get_email_raw` | MCP eszköz, lásd a [MCP guide](MCP.md#get_email_raw) dokumentációt. |

A válasz megőrzi, hogy mely formátumot kaptál meg, így a hívó a byte-ok vizsgálata nélkül is felismerheti a valódi eredetit a rekonstruált üzenettől:

| Jel {Signal} | Jelentés {Meaning} |
| --- | --- |
| `X-Raw-Message-Source: imap` | Pontos másolat az IMAP szerverről (`BODY[]` a kéz delivery szerint). |
| `X-Raw-Message-Source: graph` | Pontos másolat, amit a MIME content Exchange visszaadott. |
| `X-Raw-Message-Source: eml-file` | Pontos másolat, az importált `.eml` fájl tartalma. |
| `X-Raw-Message-Source: smtp` | Pontos másolat az SMTP `DATA` byte-okból, amelyeket a [SMTP ingest](SmtpIngest.md) listener fogadott. |
| `X-Raw-Message-Source: serialized` | Újra felépített, elemzett üzenet. Azonos, kivéve, hogy a sorvégek CRLF-ek (MBox import, IMAP recovery fetch). |
| `X-Raw-Message-Sha256` | A tárolt eredeti üzenet SHA-256 értéke. |
| `X-Raw-Message-Reconstructed: true` | Nincs tárolt eredeti üzenet; az üzenetet újraépítették. Nincs checksum header. |
| `X-Raw-Message-Storage` | A backend, amelyből az eredeti üzenet beolvasásra került (`postgres` vagy `filesystem`). |

A fájlnév is ezt jelzi: `email-{id}-original-...eml` a tárolt eredeti üzenethez, `email-{id}-...eml` a rekonstruált üzenethez.

Amikor a tárolt eredeti üzenet **nem felel meg a checksumnak (checksum failure)**, az export és a restore elutasításra kerül hibavarástól. Ha a rekonstruált üzenetet adná vissza a helyette, az elfedné azt, hogy az archivált másolat módosult, ami pontosan o tal, amit egy archiválásnak soha nem szabad tesznie.

A restore beolvasja a tárolt eredeti üzenetet, és a szolgáltató kliense keresztül adja hozzá, így a mailbox megkapja az eredeti headereket és a MIME szerkezetet. IMAP esetén a kliens az üzenetet újra serializálja, így a vezeték nélküli/hálózati átvitel során a pontos byte-folyamzat nem garantálható. Microsoft 365 esetén az archivált byte-ok változatlanul travels, mivel a Graph elfogadja az üzenetet MIME formátumban. Magát az archivált másolatot soha nem módosítjuk.

## ⚙️ Beállítások {#settings}

Minden beállítás a `RawMessages` szekcióban található, vagy környezeti változóként, a `RawMessages__` prefixgel.

| Beállítás | Alapértelmezett | Leírás |
| --- | --- | --- |
| `RawMessages:Enabled` | `false` | Minden új módon archivált e-mail eredeti üzenetét tárolja. Azon e-mailek, amelyek az bekapcsolás előtt kerültek archiválásba, nem rendelkeznek eredetivel. |
| `RawMessages:MaxMessageSizeMb` | `50` | Ebből nagyobb méretű üzenetek az eredeti változat nélkül kerülnek archiválásba. `0` = nincs korlát. |
| `RawMessages:IncludeGraph` | `true` | Microsoft 365 (Graph) fiókok esetén is tárolja az eredetit. Minden üzenetnél egy további Graph kérést igényel, ami a korlátozási (throttling) kerethez számít. |
| `RawMessages:Storage` | `postgres` | Ahol az üzenetбайtok tárolódnak: `postgres` (az adatbázisban) vagy `filesystem` (gzip fájl az archiválási fájl mellett). Lásd: [Storage backend](#storage-backend). |
| `RawMessages:FileSystem:BasePath` | `RawMessages` | Az az irányítósor, ahová az üzenetfájlokat írják, az alkalmazás tartalomgyökeréhez (content root) viszonyítva. Ezt egy Dockerben csatlakoztatott (mounted) volument mutasson rá. |
| `RawMessages:FileSystem:ShardDepth` | `2` | A két karakterből álló könyvtár-szintek száma, amelyre az e-mail id kiterjed. A `2` 10 000 könyvtárat eredményez, a `0` sík (flat) szerkezetet. Ez alacsonyan tartja az egy könyvtárban lévő fájlok számát a nagy archivumok esetén. |
| `RawMessages:FileSystem:VerifyChecksumOnRead` | `true` | Minden letöltéskor újra számolja ki a fájl SHA-256 értékét, és összeveti az archiváláskor rögzített ellenőrzősummával. Az egyezés hiány esetén a letöltés HTTP 500 hibailles, a módosított байtok szerverelés helyett. |

### Méretezés {#sizing}

A tárolás mérete körülbelül minden e-mail méretének megfelelő bővül, a csatolmányokkal együtt, gzip-komprimálva. A csatolmányokat **nem** végezik duplikációmentesítést (deduplication) a tárolt eredeti üzeneten belül, így egy nagy csatolmányt tartalmazó e-mail kétszer kerül helyet foglalni: egyszer a duplikációmentesített csatolmány-tárolóban, egyszer pedig az eredeti üzeneten belül. A tervezésnél számoljon körülbelül **kétszeres** adatbázismérettel az eredeti változatok nélküli archivumhoz képest.

A beállítás engedélyezése nem tölti vissza az már meglévő e-maileket. Csak az új módon archivált e-mailek kapnak eredeti változatot.

## 💾 Tárolási háttér {#storage-backend}

A `Storage` beállítás határozza meg, hogy a byte-ok hol tárolódnak. A **metadata sor mindig az
adatbázisban marad**, függetlenül attól, hogy melyik háttérrendszer van konfigurálva, és tartalmazza a SHA-256 értéket, a méretet, a rögzítés forrását és (fájlok esetén) a relatív utat. Ez a sor teszi lehetővé a bhith, hogy az archivum igazolja, mit kellene
tartalmaznia egy tárolt üzenetnek.

### postgres (alapértelmezett) {#postgres-default}

A tömörített üzenet a `mail_archiver."RawMessages"` `Content` oszlopában található.
Ez az a viselkedés, ami az archivumnak mindig volt, és nem igényel extra tárhelyet.

Ezt akkor válaszd, ha az adatbázis már a mentési egységed, és egyetlen dolgot szeretnél
menteni és visszaállítani.

### filesystem {#filesystem}

Az üzenet a `{BasePath}/{xx}/{yy}/{id}.eml.gz` helyre kerül escrever, ahol a `xx`/`yy` az e-mail id alapján kerül
kialakításra. Az adatbázis sor csak a metadatokat őrzi.

Ezt akkor válaszd, ha az archivum olyan nagy, hogy az eredeti fájlok dominálnák az adatbázis
méretét, vagy ha az üzenetfájlokat olcsóbb vagy külön tárolóba szeretnéd tenni.

!!! danger "Volume futtatása Dockerben"
    A gyári `BasePath` (`RawMessages`) a `/app/RawMessages` helyre kerül **a konténeren belül**. Bind mount nélkül ez a
    mappát a konténer írható rétegéhez tartozik, így minden újra létrehozott konténer - beleértve a
    `docker compose down && docker compose up -d` parancsot, egy image frissítést vagy egy host
    újraindítását is (ha ideiglenes réteggel rendelkezik) – elviszi minden tárolt eredeti fájlt,
    miközben az adatbázis sorok életben maradnak.

    Mindig mountold a mappát a hostra, ha a filesystem háttérrendszert használod:

    ```yaml
    services:
      mailarchive-app:
        volumes:
          - ./raw-messages:/app/RawMessages
    ```

    A host elérési útját (itt `./raw-messages`) kell mentened. A konténer elérési útnak meg kell
    felelnie a `RawMessages:FileSystem:BasePath`-nek, vagy állítsd a `RawMessages:FileSystem:BasePath` értéket a választott
    mount pontra. Ha mozgatod a mountot, a `BasePath`-at továbbra is erre mutassa: a
    tárolt `StoragePath` értékek relatívak, így továbbra is megfelelően oldódnak fel.

### Háttérrendszer váltása {#switching-backends}

Az olvasás az egyes sorokhoz rögzített tárolási módot követi, nem pedig a konfigurált beállítást.
Miután megváltoztattad a `Storage` értéket, a korábban archivált üzenetek továbbra is letölthetők
abból a helyről, ahová kerültek. A beállítás csak az **új** archivált leveleket érinti.

A már tárolt adatok mozgatásához futtasd a tárolási migrációt. Tekints a
[CLI commands](CLI.md#moving-stored-original-messages) dokumentációra a teljes referenciáért:

```bash
# database -> filesystem
docker compose exec mailarchiver dotnet MailArchiver.dll \
  --migrate-raw-storage --from postgres --to filesystem

# filesystem -> database
docker compose exec mailarchiver dotnet MailArchiver.dll \
  --migrate-raw-storage --from filesystem --to postgres
```

Amit a migráció garantál:

- Minden üzenetet ellenőriznek a rögzített ellenőrzősumma (checksum) alapján a másolás előtt. Egy
  üzenet, amely hibás, a helyén marad, és jelentik: egy sérült eredeti fájl soha nem kerül tovább,
  és az egyetlen fennmaradó példányát sem törlik el.
- A fájlt csak azután törlik el, miután az átmozgatást végző adatbázis tranzakció sikeresen lezárult,
  így egy megszakadt futás nem veszítheti el az egyetlen példányt.
- A folyamat újraindítható. A munka a `StorageType` oszlop alapján történik, így a parancs újra
  indítása ott folytatja, ahol a folyamat megszakadt.
- A kilépési kód `1`, ha bármelyik üzenet hibás volt, különben `0`.

A migráció nem feltétele az archivum működésének. Csak azért szükséges, hogy a meglévő
byte-okat a másik háttérrendszerre mozgassuk.

## 🛟 Mentés és visszaállítás {#backup-and-restore}

=== "postgres backend"
    Nincs plusz teendő. Az eredetiek a részei az adatbázisnak, és a normál
    dump lefedte, lásd: [Backup and Restore](BackupRestore.md).

=== "filesystem backend"
    Mentse el a `BasePath` könyvtárat **együtt** az adatbázis dumpal.

    Az adatbázis visszaállítása a fájlok nélkül olyan sorokat hagy maga után az archívumban,
    amelyek tartalma nem érhető el. Ilyenkor a letöltés HTTP 404 hibát ad vissza ahelyett,
    mintha hibás adatot küldene, az e-mailek pedig továbbra is olvashatóak maradnak a parzolt mezőikből.

## 🗑️ Egy e-mail törlése {#deleting-an-email}

Egy e-mail törlésével az eredeti fájl is eltávolításra kerül: a megőrzési szabályok (retention rules), a manuális egyedi és tömeges törlés, valamint egy teljes e-mail fiók törlése mind ugyanazon művelet részeként törlik el a fájlt. A `postgres` backendnél nincs további teendő, mivel az adatok azon soron belül mozognak, amelyet a cascade már töröl.

A fájl akkor kerül törlésre, **miután** az e-mail sor véglegesítésre került (committed), soha nem előtte. A két lépés nem lehet egyetlen tranzakció, mivel a fájl nem része az adatbázis-tranzakciónak, így az egyiknek a másodiknak kell lennie. Ez a sorrend a biztonságos: egy olyan törlés, amely elbukik vagy visszakerül (rollback), például egy zárolt rekord esetén, érintetlen hagyja az eredetit, a két lépés közötti összeomlás pedig egy sor nélküli fájlt hagy maga után, amelyet az alábbi sweep visszaszerz. A másik sorrend megsemmisítené azon e-mail eredeti fájlát, amely még létezik.

**Az eláruló (orphaned) fájlok összegyűjtésre kerülnek.** Bármit, ami „csúszott át”, beleértve a törlések során hátra laissé fájlokat (még a tisztogás bevezetése előtti törlésekből is), egy periodikus `BasePath` sweep töröl, amely minden fájlt összevet a sorokkal, és törli azokat, amelyekre már semmilyen e-mail nem hivatkozik:

| Beállítás | Alapértelmezett | Jelentés |
| --- | --- | --- |
| `RawMessages__FileSystem__OrphanCleanupEnabled` | `true` | A sweep be- vagy kikapcsolása |
| `RawMessages__FileSystem__OrphanCleanupIntervalHours` | `24` | Milyen gyakran fut le |
| `RawMessages__FileSystem__OrphanCleanupGraceHours` | `24` | Ebbennél fiatalabb fájlok soha nem érintettek |
| `RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds` | `300` | Késleltetés az első futás előtt, hogy a folyamatban lévő tárolási migráció először fejezzön be |

A kegyles időszak (grace period) teszi biztonságossá a sweepet: egy importálás fájlt ír le, mielőtt véglegesítené azt a sort, amely erre hivatkozik, és a pillanatok geleden írt fájlt nem szabad elárulónak tekinteni. A megszakított írás során félreírt `.tmp` fájlok ugyanazon szabály alapján kerülnek összegyűjtésre. A `postgres` backendnél a sweep semmit nem tesz, és még a könyvtárat sem járja végig.

## 🔍 Egy archívum ellenőrzése {#verifying-an-archive}

Az archívum létrehozásakor rögzített ellenőrzőösszeg teszi lehetővé az ellenőrzést.

- **Letöltéskor** (`VerifyChecksumOnRead=true`, az alapértelmezett) a fájl hash-eltetésre kerül és összehasonlításra kerül. Az egyezés hiány esetén a letöltés HTTP 500 hibailleséssel visszakerül.
- **A tároló migráció során** minden üzenetet ellenőriznek a másolás előtt, mindkét irányban.

Mivel a metaadat sor az adatbázisban található, a byte-ok pedig a lemezen, az ellenőrzőösszeg-összehasonlítás az egyetlen módja annak, hogy észrevegyük, ha egy fájlt az alkalmazmáson kívül módosítottak.

## ⚠️ Tudnivalók {#things-to-know}

- **A bekapcsolás nem tölti vissza a múltbeli adatokat.** Csak a kapcsolás után archivált leveleknél lesz elérhető eredeti változat.
- **A hiányzó eredeti üzenetet hibaként logolják.** Amennyiben a mentés elutasításra kerül (a fenti üzenet `MaxMessageSizeMb`, nem használható mentés esetén), vagy a mentés a konfigurált backend felé sikertelen, a log tartalmaz egy hibát az e-mail azonosítóval és a magyarázattal. Az e-mail az archiválásban marad az eredeti változat nélkül; nincs automatikus visszatöltés és nincs újradávolás.
- **A részletek oldala jelzi a hiányzó eredetit.** `RawMessages:Enabled` esetén a részletek oldala egy figyelmeztetést jelenít meg a fejléc felett. Ez megkeresi a tároló backendet, így egy eltűnt fájl a fájlrendszerben szintén jelzett lesz. Az e-mail lista nem tartalmaz soronkénti jelzést; ez túl veelfoglalná a helyet a státuszkolomban.
- **Az újjáépítés nem az eredeti üzenet.** Azoknál az e-maileknél, amelyeknél nincs tárolt eredeti változat, minden letöltési út egy újraépített üzenetet ad vissza, és ezt `X-Raw-Message-Reconstructed: true` segítségével jelzi.
- **A Fájlrendszer két mentési egységet jelent.** Az adatbázis és az üzenet répertoire egyaránt vissza kell állítani, különben a sorok életben maradnak a tartalom nélkül.
- **A `VerifyChecksumOnRead` CPU-t igényel.** Minden nagy üzenet letöltésekor a fájlt dekomprimálják és hash-elnek. Hagyja bekapcsolva, hacsak nem mérhető problémát; ez az egyetlen védelem a lemezről történő néma módosítás ellen.
- **A tárolt eredeti változatot nem deduplikálják.** Egy csatolmány, amely sok e-mailben szerepel, egyszer tárolódik a csatolmány tárolóban, de minden egyes e-mail esetén egyszer a mentésen belül.
- **A törlés a mentett eredetit is eltávolítja.** Ha egy e-mailt retencionalitás vagy kézi törlés miatt törölnek, az magával viszi a mentett eredeti változatot is, fájl és sor szintén. Semmi sem marad meg, amit az archiválás már nem tartalmaz a listában.

## 🔗 See also {#see-also}

- [CLI Commands](CLI.md#moving-stored-original-messages) - a teljes tároló migráció
- [Setup and Parameters](Setup.md) - összes konfigurációs paraméter
- [REST API](API.md#download-original-message) - a `/raw` endpoint
- [MCP Server](MCP.md#get_email_raw) - az `get_email_raw` eszköz
- [Backup and Restore](BackupRestore.md) - mit kell menteni
- [Attachment Deduplication](AttachmentDeduplication.md) - hogyan tárolódnak a csatolmányok
