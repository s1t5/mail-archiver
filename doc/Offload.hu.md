# 📤 Date-Windowed Offload {#date-windowed-offload}

[← Vissz a dokumentáció indexre](index.md)

## 📋 Áttekintés {#overview}

Az offload egy archivált leveleket egy meghatározott időintervallum alapján tartalmazó leveleket más postafiókba kapcsolja hozzá, az archivában pedig minden régebbi levelet megőriz. Migrációk esetén használható, amikor az új postafiókban csak a friss leveleket szeretnék megtartani, miközben a teljes előzmény elérhető marad a Mail Archiveren keresztül.

Пénz ötféle módon tér el a [Copy All Emails to Another Mailbox](MailboxMigration.md) funkciótól:

| | Copy All Emails | Offload |
|---|---|---|
| Dátumszűrő | nincs, minden vagy sem | határidő (cutoff), opcionális felső határhoz |
| Ismételhető | nem, minden adatot újra hozzáad | igen, kihagyja azt, ami már a célban van |
| Mappák kizárása | nem | igen, konfigurálható |
| Mappaátnevezés | nem | igen, konfigurálható |
| Előnézet | nem | dry run jelentés mappánként írás nélkül |

Az offload csak hozzáad (append) a célba. Soha nem töröl az archívából, és soha nem érinti a forrás postafiókot.

## 🔁 Az ismételt futtatás biztonságos {#repeating-a-run-is-safe}

Az első hozzáadás előtt a teljes célpostafiókot indexelik, és minden üzenetet ellenőriznek hozzájuk. Így egy ismételt futtatás nem ad hozzá semmit, ami már megérkezett, hanem azt jelzi, hogy az üzenet már jelen van. Ennek három gyakorlati következménye van:

- Egy megszakadt futtatást egyszerűen újraindítással helyre lehet állítani.
- Egy befejezett futtatást ellenőrző futtatásként is meg lehet ismételni. A helyes eredmény az, ha semmi nem kerül hozzáadásra, és minden üzenet már jelen van.
- A célpostafiókban törölt üzenetek visszakerülnek a következő futtatáskor, mert már nem szerepelnek az indexben.

Két szempont dönt el, hogy egy üzenet már jelen van-e, az alábbi sorrendben:

1. **Message-ID**, normalizálva, a tárgy (subject) és a küldési dátum mellett. A dátumnak egy napon belül egyeznie kell; ha bármelyik fél nem rendelkezik használható dátummal, csak a tárgyat hasonlítják össze. Ez teszi el a munka nagy részét. Ahogy a szinkronizálásnál, egy olyan feladó, aki egy `MessageId`-at egy napon belül többször is újrahasznál ugyanahhoz a tárgyhoz, még mindig jelennek számíthat, ebben az esetben az üzenet nem kerül hozzáadva a célpostafiókba.
2. **Egy ujjlenyomat (fingerprint)** a feladó, a címzettek, a tárgy és a küldés ideje alapján két másodpercen belül. Ezt csak akkor használják, ha az archivált sor vagy a célüzenet nem rendelkezik használható Message-ID-val. Az ilyen üzenetek az eredeti Message-ID-jukkal egyáltalán nem állíthatók vissza, így e második szempont nélkül minden egyes futtatásnál duplikálódnának. Két valódi, de különböző Message-ID sosem párosul össze az ujjlenyomat alapján.

A feladat külön jelzi, hány találat érkezett az ujjlenyomat alapján, mivel ez az a szempont, amely csendben elhibázódhat.

## ⚙️ Konfiguráció {#configuration}

Egy új `Offload` szekció, amely alapértelmezett beállításokkal reproduálja a korábbi viselkedést:

```json
"Offload": {
  "MaxConcurrentJobs": 1,
  "PrefetchMaxMessages": 500000,
  "ExcludedSourceFolders": [],
  "FolderRenameMap": {},
  "MarkAsSeen": true
}
```

| Kulcs | Alapértelmezett | Cél |
|---|---|---|
| `MaxConcurrentJobs` | `1` | Hány restore vagy offload feladat futhat egyszerre. Az egy érték fenntartja a feladatsoros (serial) viselkedést, amely a feladatmenetnél mindig volt. A célpostafiókonként legfeljebb egy feladat fut le, erre értéktől függetlenül. |
| `PrefetchMaxMessages` | `500000` | Felső határ arra, hogy hány üzenet kerül indexelésre egy célpostafiókból. E felett a duplikáció-ellenőrzés egyetlen mappára szűkül le, és logolja ezt. |
| `ExcludedSourceFolders` | üres | Forrásmappák, amelyek sosem kerülnek offload alá. A megnevezés előtt kerülnek ellenőrzésre, és maguk includes a mappaszerkezetet. |
| `FolderRenameMap` | üres | Átírja a forrásmappa elérési útja első részeit. |
| `MarkAsSeen` | `true` | Hogy a hozzáadott levelek olvashatónak (read) számítanak-e. |

Mindkét mappa-beállítás szándékosan üres. A mappák átírása vagy elvetése kérés nélkül meglephetné azokat, akik már a restore útvonalat használják, ezért egy konfiguráció nélküli futtatás mindent migrál (a spam mappákat is), és a cél mappái mellett egy második speciális mappákat tartalmazó készletet hoz létre.

### Mappa-kizárás és átnevezés {#folder-exclusions-and-renaming}

Exchange-ről Dovecot migráció esetén a két beállítás általában így néz ki:

```json
"ExcludedSourceFolders": ["Junk E-Mail", "Deleted Items"],
"FolderRenameMap": {
  "Sent Items": "Sent",
  "Deleted Items": "Trash",
  "Junk E-Mail": "Junk"
}
```

A megnevezési térkép (rename map) nélkül minden migrált postafiók tartalmazza mind a `Sent`, mind a `Sent Items` mappákat, mivel a Dovecot előre létrehozza a saját speciális használatú (special-use) mappáit.

Négy fontos tudnivalót a alkalmazásukról, mivel mindegyik meglepetést okozhat:

1. **A kizárásokat először ellenőrzik** a forrás név alapján. Ha az átnevezés előbb történne meg, egy `Deleted Items`-re vonatkozó kizárás soha nem aktiválódna, miután az már `Trash`-ká vált.
2. **Az átnevezés a leghosszabb egyező elérési út előtagját írja át**, a szegmens határainál. Ha az `Sent Items` `Sent`-vá válik, az az `Sent Items/2019`-et is `Sent/2019`-vá alakítja, de az `Sent Items Archive`-et érintetlen hagyja.
3. **Az egyezés nem érzékeny a kis- és nagybetűre**, és a `/` és a `\` egyaránt elválasztónak számít.
4. **Két forrásmappa összeolvadhat egyetlen célmappává.** Ha a `Sent Items` és a `Sent` mind `Sent`-ká válik, az rendben van, és nem nyitja meg a célmappát kétszer.

A két futtatás között történő átnevezési térkép módosítása nem duplikál semmit, mivel a duplikáció-ellenőrzés a teljes célpostafiókot lefedi, nem pedig egyetlen feloldott mappát.

## 🖥️ A használat a felületről {#running-it-from-the-interface}

A fiók részletei oldalán a **Offload to Another Mailbox** egy űrlapot nyit meg, amely tartalmazza a célpostafiókot, a cél gyökérmappát, azt, hogy meg kell-e őrizni a mappaszerkezetet, a dátumintervallumot, egy dry run kapcsolót, valamint azt, hogy a hozzáadott leveleket olvashatónak kell-e jelölni. A konfigurált kizárások és a megnevezési térkép csak olvasható formában jelennek meg, így a futtatás sosem váratlan.

A feladat a sorba kerül, fejlődése és mappánkénti jelentése a feladatállás oldalon és a **Jobs** menüpont alatt jelenik meg. A mappánkénti jelentés megnevezi a forrásmappákat, ezért csak annak a felhasználónak és az adminisztrátoroknak látható, aki elindította a feladatot.

A célpostafiók lehet egy letiltott IMAP fiók, például migrációs cél előkészítéséhez, mielőtt élőre kerülne; a futtatás hibát jelez a csatlakozáskor, ha a cél elérhetetlen. A Microsoft 365 fiókok nem lehetnek offload célok; a Graph restore útvonal változatlan marad.

### Ki futtathatja {#who-may-run-it}

Az adminisztrátorok bármely két fiók között végezhetnek offloadot. Egy self-manager **csak neki hozzárendelt fiókok között** futtathatja be, mindkét végén: a forrásnál, mivel a fiókoldal már ilyen körbe van szűkítve, és a célnál is, mivel a céllista ugyanarra a készletre szűkül le, és a kérést újra ellenőrzik ezzel szembe a feladat elindításakor. Egy self-manager, akinek csak egy hozzárendelt fiókja van, így nincs érvényes célja, és erről tájékoztatást kap.

A körbeértékelés (scoping) a `IAccountAccessResolver` függvényéből származik, amely ugyanaz a feloldó (resolver), amelyet a REST API és az MCP szerver is használ, így csak egyetlen definíció létezik arról, hogy ki használhat melyik postafiókot. Maga a döntés a `OffloadTargetEligibility` függvényben él, amelyet mind a céllista, mind a kérelem-ellenőrzés meghív, így a űrlap kínálata és a szerver elfogadása nem térhet el egymástól.

## ⌨️ A használat parancssorból {#running-it-from-the-command-line}

```bash
docker compose exec mailarchive-app dotnet MailArchiver.dll \
  --offload --source-account-id 3 --target-account-id 7 \
  --since 2025-08-01 \
  [--until 2026-08-01] [--target-folder INBOX] \
  [--preserve-folders] [--dry-run] [--no-mark-seen]
```

| Argumentum | Jelentése |
|---|---|
| `--source-account-id` | A fiók, amelyről az archivált leveleket olvasni kell. Kötelező. |
| `--target-account-id` | Az IMAP fiók, amelybe hozzáadjuk a leveleket. Kötelező, és meg kell különböznie a forrástól. |
| `--since` | Az inclusiv alsó határ a küldési dátumhoz, `YYYY-MM-DD`. Kötelező. |
| `--until` | Opcionális inclusiv felső határ. |
| `--target-folder` | Gyökérmappa a célpostafiókban. Alapértelmezetten `INBOX`. |
| `--preserve-folders` | A forrás mappaszerkezetének újra létrehozása a gyökér alatt. |
| `--dry-run` | Jelzi, mi történne, de semmit nem ad hozzá. |
| `--no-mark-seen` | Hozzáadás a Seen flag nélkül. |

Kilépési kódok:

| Kód | Jelentése |
|---|---|
| `0` | Minden adat hozzáadódott vagy már jelen volt. |
| `1` | Legalább egy üzenet elhibázott, vagy maga a futtatás hibázott el. |
| `2` | Rossz hívás: rossz vagy hiányzó argumentumok, ismeretlen fiók, a cél nem IMAP, a forrás megegyezik a céllal. |

Egy hívás egy postafiókot kezel, ami lehetővé teszi, hogy egy CSV fájlból (forrás, cél és határidő oszlopokkal) automatizáljuk számos postafiók kezelését.

> **Több folyamat egyszerre.** A "egy feladat minden célhoz" szabály csak egyetlen folyamaton belül érvényes, így két egyszerre futó parancssori hívás ugyanarra a célpostafiókra vonatkozóan mindkettő lefoglalhatja a saját duplikáció-indexét, mielőtt a másik elkezdené az írást, és mindkettő ugyanazokat a leveleket adhatja hozzá. A munkát úgy kell felosztani, hogy minden egyszerre futó hívás különböző célt érjen el, ami a normális eset, ha egy CSV sorában minden egyes esetben más postafiók szerepel.

## 🗓️ Hogyan értelmeződik a határidő (cutoff) {#how-the-cutoff-is-interpreted}

- A szűrő a **küldési dátumon** van, nem pedig azon, hogy mikor archiválták az üzenetet. Az archiválás idejét jelző időbélyeg (timestamp) az archiválási futtatás ideje, és nem jelent semmit a határidő (cutoff) szempontjából.
- Egy relatív ablak, például "az elmúlt tizenkét hónap", **fix dátumra kerül megoldásra a feladat létrehozásakor**. Egy feladat hosszú ideig futhat és később meg is ismétlődhet, és minden alkalommal ugyanazokat a leveleket kellene kiválasztnia; egy tárolt relatív ablak eltolódna az idővel.
- A határidőket a **konfigurált megjelenítési időzónában** értelmezik, ugyanabban, amelyiket a keresőképernyő is mutat, az alsó határ pedig az adott nap 00:00-tól kezdődően inclusiv van. A felső határ magában foglalja az egész napját. A relatív ablakok ("az elmúlt N hónap") szintén ebben a megjelenítési időzónában kerülnek megoldásra, összhangban azzal, ahogyan a `SentDate` tárolódik.

### Ismert korlátozás {#known-limitation}

- Amikor a duplikáció-index eléri a `Offload:PrefetchMaxMessages` értéket, a körve csökkentésre kerül, és ezt logolják, ahelyett, hogy egyetlen mappával próbálkoznának újra. A `restrictToFolder` visszahivatkozást (fallback), amelyet az indexépítő kínál, jelenleg nem használja az offload útvonal; a határ növelése a támogatott megoldás.

## 📋 Migráció, lépésről lépésre {#a-migration-end-to-end}

1. Hozzák létre a célpostafiókokat. Több egyszerre a [Account Import](Account-Import.md) dokumentációban található CSV tömegimport segítségével.
2. Konfigurálják a `Offload:ExcludedSourceFolders` és `Offload:FolderRenameMap` beállításokat. Mindkettő alapértelmezetten üres, így az elhagyásuk a spam mappákat is migráltatja, és duplikált speciális mappákat hoz létre.
3. Ellenőrizzék, hogy minden forráspostafiók teljes körűen archivált-e, mielőtt elindítják az offloadot.
4. **Mindenet dry run módban teszteljenek.** Ellenőrizzék a számokat és a megoldott célmappaneveket, mielőtt bármit írnának.
5. Valódi futtatás. Kezdje a `MaxConcurrentJobs` értékkel 2-vel, és csak azután emelje növelve, miután megfigyelték, hogyan bán a cél szerver; a Dovecot korlátozza az egyszerre elérhető kapcsolatok számát felhasználónként és IP-címenként.
6. Ismételjék meg a futtatást a ellenőrzés érdekében. A várt eredmény: semmi nem kerül hozzáadásra, minden üzenet már jelen van.
7. Tiltson le a forrásfiókokat.

A sebességt a `BatchOperation:PauseBetweenEmailsMs` korlátozza, amely alapértelmezetten 50 ms, így legfeljebb másodpercenként húsz hozzáadást tesz lehetővé a szerver válaszidejének figyelembevétele előtt.

## 🔍 Mit jelentenek a számlálók {#what-the-counters-mean}

| Számláló | Jelentése |
|---|---|
| Appended | A célba írt adatok. Dry run esetén az, ami meg lett volna írva. |
| Already present | A célpostafiók már tartalmazta az adatot valamelyik szempont alapján. |
| of those by fingerprint | Hányat ismertek fel az ujjlenyomat alapján a Message-ID helyett. |
| Excluded folder | Kihagyva, mert a forrásmappa kizárásra került. |
| Failed | Nem sikerült hozzáadni. |

Figyelmeztetés jelenik meg, ha a duplikáció-index nem fedte le a teljes célpostafiókot, ami akkor fordul elő, ha a érték meghaladja a `PrefetchMaxMessages`-et, vagy ha egy mappát nem lehet elolvasni. Ebben az állapotban egy ismételt futtatás hozzáadhat olyan leveleket is, amelyek már jelen vannak azokban a részekben, amelyeket nem indexeltek.

## ⚠️ Megjegyzések és korlátok {#notes-and-limits}

- A visszaállított levelek mostantól az **eredeti kézbesítési idejüket** viszik IMAP belső dátumként, amit a üzenet `Received` lánca alapján határoznak meg, és ha ez nem lehetséges, a küldési dátumra térnek vissza. Korábban az archiválás idejét nőzték, ami megszakította a szerver oldali érkezési idő szerinti rendezést és minden korábbi, életkor alapú szabályt a célpostafiókban.
- Mivel az ismételt futtatás kihagyja azt, ami már jelen van, egy hibás belső dátum nem javítható újraindítással: az üzeneteket felismeri és kihagyja őket. Ezt a gyártás előtti futtatás előtt pontosítsák le, vagy töröljék az érintett üzeneteket a célpostafiókban, és futtassák újra a folyamatot.
- A Microsoft 365 nem támogatott offload célként.
- A duplikáció-érzékelés csak azt ismerheti fel, amit a célpostafiókban lát. Az olyan levelek, amelyek más úton értek el a célhoz, csak akkor kerülnek lefedésre, ha a két szempont véletlenül egyezik velük.
