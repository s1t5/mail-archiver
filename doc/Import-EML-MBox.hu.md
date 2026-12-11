# 📥 Importálás Web UI-n (EML / MBox) {#importing-mail-in-the-web-ui-eml-mbox}

[← Vissza a dokumentáció indexéhez](index.md)

## 📋 Áttekintés {#overview}

A [parancssori felület](CLI.md) és a [CSV fiók importálás](Account-Import.md) mellett a Mail Archiver **a webes felületen keresztül** is képes meglévő levelezési archívumok importálására. Két feltöltési űrlap áll rendelkezésre:

| Űrlap | Elfogadott fájl | Eredmény |
|------|---------------|--------|
| **Import MBox** | `.mbox`, `.mbx` | A fájl minden üzenete **egy** általad választott mappába kerül importálásra |
| **Import EML** | `.zip`, amely tartalmaz `.eml` fájlokat | A **ZIP-en belüli mappastruktúra** határozza meg, hogy melyik üzenet melyik mappába kerül |

Mindkét űrlap archiválja az üzeneteket egy meglévő Mail Archiver fiókba, mindkét folyamat **háttérfolyamatként** fut, és mindkettő **automatikusan kihagyja a duplikált elemeket** — azonos fájl kétszer történő importálása nem hoz létre második példányt.

> 💡 **Tipp**: Ha az archívum már fájlként található a szerveren, inkább a [CLI](CLI.md) használatát javasoljuk. Ez elkerüli a böngészős feltöltést, és jobb választás több gigabájtos archívumok esetén.

## 🧭Hozzáférés {#access}

1. Nyisd meg a **Mail Accounts** menüt a főmenüben.
2. Használd a fiókok feletti **Import** legördülő menüt, és válaszd az **Import MBox** vagy az **Import EML** opciót.

Az űrlapok **adminisztrátorok** (minden fiókhoz) és **önkezelő felhasználók** (azkozt a saját fiókjaikhoz) számára elérhetőek; lásd a [User Management](UserManagement.md#-user-account-permissions) részt. Csak a **felaktivált** fiókok jelennek meg import célként — a deaktivált fiókot nem lehet kiválasztani.

## 📨 Import MBox {#import-mbox}

Az MBox a legtöbb e-mail kliens által használt formátum a letöltött mappákhoz, valamint a `mbox` stílusú mentések esetén.

| Mező | Jelentése |
|-------|---------|
| **MBox File** | A feltöltendő `.mbox` / `.mbx` fájl |
| **Target Account** | A Mail Archiver fiók, amely接收 az üzeneteket |
| **Target Folder** | A mappa, amelybe az üzenetek kerülnek. Válassz egyet a fiók meglévő mappalistajából, vagy írj be egy új nevet — az még nem létező mappát az import során **automatikusan létrehozzuk**. Alapértelmezett értéke: `INBOX`. |

A fájlban található összes üzenet ebbe az egyetlen célmappába kerül importálásra. Maga az MBox fájl nem tartalmaz mappainformációt, így az eredeti postafiók struktúrája nem állítható vissza — ha erre szükséged van, használd az EML/ZIP módszert.

## 🗂️ Import EML {#import-eml}

Az EML importálás egy olyan **ZIP archívumot** vár, amelynek tartalma `.eml` fájlokból áll.

- A ZIP **gyökérkönyvtárában** lévő `.eml` fájlok `INBOX`-be kerülnek importálásra.
- Egy **alkomppártban** lévő `.eml` fájlok egy olyan mappába kerülnek importálásra, amelynek **ugyan a neve** van, mint az almamappának.

Tehát egy ZIP, amely így néz ki:

```
mailbox.zip
├── 2024-invoice.eml            → INBOX
├── Archive/
│   └── old-message.eml         → Archive
└── Projects/
    └── 2026/
        └── kickoff.eml         → Projects/2026
```

visszaállítja a mappaszerkezetet az üzenetekkel együtt. Az egyes `.eml` fájlok feltölthetők, ha először ZIP-be csomagolod őket (`zip emails.zip *.eml`).

## ⚙️ Közös működés {#shared-behaviour}

Mindkét űrlap ugyanúgy viselkedik, miután megnyomtad a **Start Import** gombot:

- **Fájlméret korlát** — `Upload__MaxFileSizeGB` segítségével konfigurálható (alapértelmezett: **10 GB**). Az űrlap a fájlválasztó mellett mutatja az aktuális korlátot.
- **Háttérfeldolgozás** — a feltöltés feladásként kerül sor a sorba; nem kell nyitva tartanod a böngészőt.
- **Duplikáció kezelése** — az már az archívumban szereplő üzenetek kihagyásra kerülnek, és külön számolják őket. A duplikált elemeket az `Message-ID` fejléc, a tárgy (subject) és a küldés dátuma (egy napon belül) alapján azonosítjuk. Ha egyik üzenetnek (az érkezőnek vagy az archiváltnak) nincs használható `Message-ID`, az importáló a feladó, a címzettek, a tárgy és a küldés időpontja alapján is összevetíti őket két másodpercen belül. Két valódi, de különböző Message-ID mindig két külön e-mailnek számít.
- **Hibás bemenet** — az olvashatatlan fájlok egyenként kihagyásra kerülnek, és a státuszoldalon jelennek meg, ahelyett, hogy az egész importálást leállítanák.
- **Haladás** — közvetlenül a feladat státuszoldalára jutsz, amely mutatja a feladat ID-ját, a fájl nevét, a fájl méretét, a státuszt, a feldolgozott/összes üzenet számát és a futó számlálókat. Ugyanez a feladat megjelenik a [Jobs](BackgroundJobs.md) oldalon is.
- **Mégsemelés** — egy folyamatban lévő import törölhető a státuszoldalról. Az addigi importált üzenetek az archívumban maradnak.
- **Audit trail** — az importálási folyamat bekerül az [access log](Logs.md)-be, és utána frissül a fiókonkénti tárhelyhasználat (lásd: [Per-Account Storage](AccountStorage.md)).

### Feladat státuszok {#job-statuses}

`Queued` → `Running` → `Completed` / `Failed` / `Cancelled`

A befejezett feladat megjelenti, hány üzenet került importálásra, hányhiba történt, és hányat hagytak ki duplikáció miatt — például:
*"1420 importált, 3 hiba, 87 duplikált"*. A sikeres importálás után a feltöltött fájlt töröljük a szerverről; a sikertelen bejegyzéseket a feladat élettartama alatt megtartjuk, hogy lásd, mi volt elutasítva.

## ⚠️ Amire figyelni kell {#things-to-watch-out-for}

- **Rossz fájltípus** — a feltöltés elutasításra kerül, hacsak a kiterjesztés nem az `.mbox`, `.eml` vagy `.zip` egyiké. Az EML űrlap válogatósának csak a `.zip`-os fájlokat fogadja el, az MBox űrlapét pedig csak a `.mbox` és `.mbx` típusokat.
- **"0 importált, N duplikált"** — ez nem hiba. Az üzenetek már az archívumban vannak, leginkább egy korábbi import vagy ugyanazon forrás szinkronizálása miatt.
- **Nagyon nagy archívumok** — az MBox fájlt üzenetenként olvassa, így egy több gigabájtos fájl hosszú ideig eltarthat, még háttérben is. Figyeld a haladást a státuszoldalon, ahelyett, hogy újra feltöltenél.
- **Szabad disktérlet** — a feltöltött fájlt ideiglenesen el kell tárolni a szerveren, erre pedig hely kell az archívumadatbázis mellett.
- **Speciális karaktereket tartalmazó mappanevek** — a mappanevek a ZIP elérési útjaiból vagy a megadásokból származnak; az import után ellenőrizd a fiók mappalistáját, ha szokatlan karaktereket használtál.

## 🔗 Kapcsolódó dokumentáció {#related-documentation}

- [CLI commands](CLI.md) — importálás csatlakoztatott könyvtárból
- [Account Import (CSV)](Account-Import.md) — egyszerre számos fiók hozzáadása
- [Background Jobs](BackgroundJobs.md) — importálási feladatok figyelése és törlése
- [Exporting a Mail Account](Export-Account.md) — az ellenkező irány
- [Setup and Parameters](Setup.md) — `Upload__*` beállítások
