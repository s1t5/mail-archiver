# 📤 Date-Windowed Offload {#date-windowed-offload}

[← Vissz a dokumentáció indexhez](index.md)

## 📋 Áttekintés {#overview}

Az offload egy olyan folyamat, amely a learchivált, a lezárási időpontnál (cutoff) újabb leveleket más postafiókba írja bele, a learchiváltak közül pedig mindent meg hagyja az eredetiben. Migrációk esetén használható, amikor az új postafiókban csak a friss leveleket szeretnék tárolni, miközben a teljes előzmény elérhető marad a Mail Archiveren keresztül.

Öt módon tér el a [Copy All Emails to Another Mailbox](MailboxMigration.md) funkciótól:

| | Copy All Emails | Offload |
|---|---|---|
| Dátumszűrő | nincs, minden vagy sem | lezárási időpont, opcionális felső határhoz |
| Ismételhető | nem, mindent újra hozzáad | igen, kihagyja, ami már a célban van |
| Mappák kizárása | nem | igen, konfigurálható |
| Mappák átnevezése | nem | igen, konfigurálható |
| Előnézet | nem | dry run jelentés mappánként írás nélkül |

Az offload csak és kizárólag hozzáad (append) a célhoz. Soha nem töröl az archívából, és soha nem érinti a forrás postafiókot.

## 🔁 Az ismételt futtatás biztonságos {#repeating-a-run-is-safe}

Az első hozzáadás előtt a teljes célpostafiókot indexelik, és minden üzenetet ellenőriznek hozzájuk képest. Így egy ismételt futtatás nem ad hozzá semmit, ami már megérkezett, hanem azt jelzi, hogy az üzenet már jelen van. Ennek három gyakorlati következménye van:

- Egy megszakadt futtatást egyszerűen újra elindítva helyre lehet állítani.
- A befejezett futtatást ismételhetjük ellenőrző futtatásként. A helyes eredmény az, ha nem történik semmilyen hozzáadás, és minden üzenet már jelen van.
- A célpostafiókban törölt üzenetek a következő futtatás során visszakerülnek, mert már nem szerepelnek az indexben.

Két szempont dönt el, hogy egy üzenet már jelen van-e, az alábbi sorrendben:

1. **Message-ID**, normalizálva, a tárgy (subject) és a küldés dátuma együtt. A dátumnak egy napon belül egyeznie kell; ha bármelyik fél nem rendelkezik használható dátummal, csak a tárgyat hasonlítják össze. Ez teszi el a munka nagy részét. Ahogy a szinkronizálásnál, egy olyan feladó, aki egy `MessageId`-at gyakrabban használ újra ugyanahhoz a tárgyhoz, mint naponta egyszer, még mindig jelennek számíthatók, ebben az esetben az üzenet nem kerül hozzáadásra a célpostafiókba.
2. **Egy ujjlenyomat (fingerprint)** a feladó, a címzettek, a tárgy és a küldés időpontja alapján két másodpercen belül. Ez az olyan üzeneteket fedezi le, amelyeknél a tárolt Message-ID hiányzik vagy hibás. Az ilyen üzenetek az eredeti Message-ID-jukkal egyáltalán nem állíthatók vissza, így e második szempont nélkül minden egyes futtatás során duplikálódnának.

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
| `MaxConcurrentJobs` | `1` | Hány restore vagy offload feladat futhat egyszerre. Az egy érték megtartja a feladatsoros (serial) viselkedést, ami a feladatsorozó (job queue) eddig mindig rendelkezett. Legfeljebb egy feladat fut minden célpostafiókban, erre értéktől függetlenül. |
| `PrefetchMaxMessages` | `500000` | Felső határ arra, hogy hány üzenet kerül indexelésre egy célpostafiókból. E felett a duplikáció-ellenőrzés egyetlen mappára szűkül, és logolja ezt. |
| `ExcludedSourceFolders` | üres | Forrásmappák, amik soha nem kerülnek offload alá. A megnevezés előtt kerül ellenőrzésre, és magában foglalja a mappaszerkezetet is. |
| `FolderRenameMap` | üres | Átnévezné a forrásmappa elérési útja első részeit. |
| `MarkAsSeen` | `true` | Hogy a hozzáadott levelek olvashatónak (read) számítanak-e. |

Mindkét mappa beállítás szándékosan üresen érkezik. A mappák átírása vagy eldobása kérés nélkül meglephetné azokat, akik már a restore útvonalat használják, ezért egy konfiguráció nélküli futtatás mindent migrál (a spam mappákat is), és a cél mappái mellett egy második speciális mappákat tartalmazó készletet hoz létre.

### Mappa kizárás és átnevezés {#folder-exclusions-and-renaming}

Exchange-ről Dovecot migráció esetén a két beállítás általában így néz ki:

```json
"ExcludedSourceFolders": ["Junk E-Mail", "Deleted Items"],
"FolderRenameMap": {
  "Sent Items": "Sent",
  "Deleted Items": "Trash",
  "Junk E-Mail": "Junk"
}
```

A megnevezési térkép (rename map) nélkül minden migrált postafiók tartalmazza a `Sent` és a `Sent Items` mappákat is, mivel a Dovecot előre létrehozza a saját speciális használatú (special-use) mappáit.

Négy dolog érdemes tudni arról, hogyan alkalmazzák ezeket, mivel mindegyik meglepetést okozhat:

1. **A kizárásokat először ellenőrzik** a forrás név alapján. Ha az átnevezés előbb történt volna meg, akkor egy `Deleted Items`-re vonatkozó kizárás soha nem aktiválódna, miután az már `Trash`-ká vált.
2. **Az átnevezés a leghosszabb egyező elérési út előtagját írja át**, a szegmens határainál. Ha a `Sent Items` `Sent`-vá válik, az a `Sent Items/2019`-et is `Sent/2019`-vá alakítja, de a `Sent Items Archive`-et érintetlen hagyja.
3. **Az egyezés nem érzékeny a kis- és nagybetűre**, és a `/` és a `\` egyaránt elválasztónak számít.
4. **Két forrásmappa összeolvadhat egyetlen célmappává.** Ha a `Sent Items` és a `Sent` mind `Sent`-ká válik, az rendben van, és nem nyitja meg a célmappát kétszer.

A két futtatás között történő átnevezési térkép módosítása nem duplikál semmit, mert a duplikáció-ellenőrzés a teljes célpostafiókot lefedi, nem pedig egyetlen feloldott mappát.

## 🖥️ Futtatás a felületről {#running-it-from-the-interface}

A fiók részletei oldalon a **Offload to Another Mailbox** egy űrlapot nyit meg a célpostafiókkal, a cél gyökérmappával, azzal, hogy meg kell-e őrizni a mappaszerkezetet, a dátumablakkal, egy dry run kapcsolóval, és azzal, hogy a hozzáadott leveleket olvashatónak kell-e jelölni. A konfigurált kizárások és az átnevezési térkép csak olvasható formában jelennek meg, így a futtatás sosem okoz meglepetést.

A feladat a sorba kerül, fejlődése és mappánkénti jelentése a feladatállás oldalon és a **Jobs** menüpont alatt jelenik meg. A mappánkénti jelentés megnevezi a forrásmappákat, ezért csak annak a felhasználónak és az adminisztrátoroknak látható, aki elindította a feladatot.

A célpostafiók lehet egy letiltott IMAP fiók is, például migrációs cél létrehozásához, mielőtt élőre kerülne; a futtatás hangosan hibásodik, ha nem érhető el a cél. A Microsoft 365 fiókok nem lehetnek offload célok; a Graph restore útvonal változatlan marad.

### Ki futtathatja {#who-may-run-it}

Az adminisztrátorok bármilyen két fiók között futtathatnak offload-ot. Egy self-manager **csak neki hozzárendelt fiókok között** futtathatja, mindkét végén: a forrásnál, mivel a fiókoldal már így szűkített a körét, és a célnál is, mivel a céllista ugyanarra a készletre szűkül, és a kérést újra ellenőrzik ezzel szembe a feladat elindításakor. Egyetlen hozzárendelt fiókkal rendelkező self-manager tehát nem talál jogosult célpostafiókot, és erről tájékoztatást kap.

A körbeértékelés (scoping) a `IAccountAccessResolver`-ből származik, ami ugyanaz a feloldó (resolver), amelyet a REST API és az MCP szerver is használ, így létezik egyetlen definíció arról, hogy ki melyik postafiókot használhatja. Maga a döntés a `OffloadTargetEligibility`-ban él, amelyet a céllista és a kérésellenőrzés is meghív, így a űrlap kínálata és a szerver elfogadása nem térhet el egymástól.

## ⌨️ Futtatás parancssorból {#running-it-from-the-command-line}

```bash
docker compose exec mailarchive-app dotnet MailArchiver.dll \
  --offload --source-account-id 3 --target-account-id 7 \
  --since 2025-08-01 \
  [--until 2026-08-01] [--target-folder INBOX] \
  [--preserve-folders] [--dry-run] [--no-mark-seen]
```

| Argumentum | Jelentés |
|---|---|
| `--source-account-id` | Fiók, amelyről az archív leveleket kell olvasni. Kötelező. |
| `--target-account-id` | IMAP fiók, ahová hozzá kell adni. Kötelező, és meg kell különböznie a forrástól. |
| `--since` | Az inclusiv alsó határ a küldés dátumánál, `YYYY-MM-DD`. Kötelező. |
| `--until` | Opcionális inclusiv felső határ. |
| `--target-folder` | Gyökérmappa a célpostafiókban. Alapértelmezetten `INBOX`. |
| `--preserve-folders` | A forrás mappaszerkezetének újra létrehozása a gyökér alatt. |
| `--dry-run` | Jelenti, mi történne meg, de semmit nem ír hozzá. |
| `--no-mark-seen` | Hozzáadás a Seen flag nélkül. |

Kilépési kódok:

| Kód | Jelentés |
|---|---|
| `0` | Minden hozzáadódott vagy már jelen volt. |
| `1` | Legalább egy üzenet elbukott, vagy maga a futtatás hibásodott el. |
| `2` | Rossz hívás: rossz vagy hiányzó argumentumok, ismeretlen fiók, a cél nem IMAP, a forrás megegyezik a céllal. |

Egy hívás egy postafiókot kezel, ami lehetővé teszi, hogy egy CSV fájlból (forrás, cél és lezárási időpont alapján) automatizálható legyen számos postafiók kezelése.

> **Több folyamat egyidejű futtatása.** A "egy feladat minden célpostafiókhoz" szabály csak egyetlen folyamaton belül érvényes, így két egyszerre futó parancssori hívás ugyanarra a *cél* postafiókra történő művelet mindkét esetben lefoglalhatja a saját duplikáció-indexét, mielőtt a másik elkezdené az írást, és mindkettő ugyanazt az e-mailt adhatja hozzá. Ossza fel a munkát úgy, hogy minden egyszerre futó hívás különböző célt érjen el, ami a normális eset, ha egy CSV sorában minden egyes sor egy különböző postafiókot jelöl.

## 🗓️ Hogyan értelmeződik a lezárási időpont (cutoff) {#how-the-cutoff-is-interpreted}

- A szűrő a **küldés dátumán** van, nem pedig azon, hogy mikor archiválták az üzenetet. Az archiválás időbélyeg (archived-at timestamp) az archiválási futtatás ideje, és nem jelent semmit a lezárási időpont szempontjából.
- Egy relatív ablak, mint például "az utolsó tizenkét hónap", **fix dátumra kerül megoldásra, amikor a feladat létrehozása történik**. Egy feladat hosszú ideig futhat, majd később ismétlődhet, és minden alkalommal ugyanazokat az e-maileket kellene kiválasztnia; egy tárolt relatív ablak eltolódna az időben.
- A lezárási időpontokat a **konfigurált megjelenítési időzónában** értelmezik, ugyanabban, amit a keresőfelület mutat, az alsó határ pedig az adott nap 00:00-tól kezdődően inclusiv van. A felső határ az egész napját magában foglalja. A relatív ablakok ("az utolsó N hónap") szintén ebben a megjelenítési időzónában kerülnek megoldásra, összhangban azzal, ahogyan a `SentDate` tárolódik.

### Ismert korlátozás {#known-limitation}

- Amikor a duplikáció-index eléri a `Offload:PrefetchMaxMessages` értéket, a körét csökkentik és logolják, ahelyett, hogy egyetlen mappával próbálkoznának újra. A `restrictToFolder` visszahivatkozást, amelyet az indexépítő kínál, jelenleg nem használja az offload útvonal; a limit növelése a támogatott megoldás.

## 📋 Migráció, lépésről lépésre {#a-migration-end-to-end}

1. Hozzák létre a célpostafiókokat. Több egyszerre az [Account Import](Account-Import.md) oldalon található CSV tömegimport segítségével.
2. Konfigurálja a `Offload:ExcludedSourceFolders` és `Offload:FolderRenameMap` beállításokat. Mindkettő alapértelmezetten üres, így ennek kihagyása a spam mappákat is migrálja, és duplikált speciális mappákat hoz létre.
3. Ellenőrizze, hogy minden forráspostafiók teljes körűen archivált-e, mielőtt elindítja az offload-ot.
4. **Tesztelje mindent dry run módban.** Ellenőrizze a számokat és a megoldott célmappaneveket, mielőtt bármit leírna.
5. Valódi futtatás. Kezdje 2-es értékkel a `MaxConcurrentJobs`-nél, és csak azután emelje, ha látja, hogyan bán a cél szerver a terheléssel; a Dovecot korlátozza az egyszerre elérhető kapcsolatokat felhasználónként és IP-címenként.
6. Ismételje meg a futtatást a ellenőrzés érdekében. Olyan eredményt várjon, hogy semmi nem került hozzáadásra, és minden már jelen volt.
7. Tiltson le a forrásfiókokat.

A sebességt a `BatchOperation:PauseBetweenEmailsMs` korlátozza, amely alapértelmezetten 50 ms, így legfeljebb másodpercenként tíz hozzáadást (append) tesz lehetővé, mielőtt a szerver válaszidejét (latency) számolni kellene.

## 🔍 Mit jelentenek a számlálók {#what-the-counters-mean}

| Számláló | Jelentés |
|---|---|
| Appended | A célba írt üzenetek száma. Dry run esetén az, ami meg lett volna írva. |
| Already present | A célban már meglévő üzenetek száma, bármelyik szempont alapján. |
| of those by fingerprint | Hányat ismertek fel az ujjlenyomat alapján a Message-ID helyett. |
| Excluded folder | Azok, amiket kihagyott, mert a forrásmappa kizárásra került. |
| Failed | Azok, amelyek nem íródhattak hozzá. |

Figyelmeztetés jelenik meg, ha a duplikáció-index nem fedte le a teljes célpostafiókot, ami akkor fordul elő, ha a érték meghaladja a `PrefetchMaxMessages`-et, vagy ha egy mappát nem lehet elolvasni. Ebben az állapotban egy ismételt futtatás hozzáadhat olyan leveleket, amelyek már jelen vannak azokban a részekben, amik nem kerültek indexelésre.

## ⚠️ Megjegyzések és korlátok {#notes-and-limits}

- A visszaállított levelek mostantól az **eredeti kézbesítési idejüket** viszik IMAP belső dátumként, amit a üzenet `Received` lánca alapján vesznek fel, és ha ez nem áll rendelkezésre, a küldés dátumára térnek vissza. Korábban az archiválás időpontját noртоák, ami megszakította a szerver oldali érkezési sorrendet és minden korábbi alapú szabályt a célpostafiókban.
- Mivel az ismételt futtatás kihagyja, ami már jelen van, egy hibás belső dátum nem javítható újra futtatással: az üzeneteket felismeri és kihagyja. Ezt a helyesre kell állítani a tényleges futtatás előtt, vagy törölje az érintett üzeneteket a célban, és futtassa újra.
- A Microsoft 365 nem támogatott offload célként.
- A duplikáció-érzékelés csak azt ismerheti fel, amit a célpostafiókban lát. Azokat az e-maileket, amelyek más úton értek el a célhoz, csak akkor fogja elkapni, ha a két szempont véletlenül egyezik meg velük.
