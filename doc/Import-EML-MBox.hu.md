# 📥 Mail importálás a Web UI-ben (EML / MBox) {#importing-mail-in-the-web-ui-eml-mbox}

[← Vissza a dokumentáció indexéhez](index.md)

## 📋 Áttekintés {#overview}

A [parancssori felület](CLI.md) és a [CSV fiók importálás](Account-Import.md) mellett a Mail Archiver egy meglévő levelezési archívumot is képes **a webes felületen keresztül** importálni. Két feltöltési űrlap áll rendelkezésre:

| Űrlap | Elfogadott fájl | Eredmény |
|------|---------------|--------|
| **Import MBox** | `.mbox`, `.mbx` | A fájl minden üzenete **egy** általad választott mappába kerül importálásra |
| **Import EML** | `.zip`, amely `.eml` fájlokat tartalmaz | A **ZIP-en belüli mappaszerkezet** határozza meg, hogy melyik üzenet melyik mappába kerül |

Mindkét űrlap archiválja az üzeneteket egy meglévő Mail Archiver fiókba, mindkét folyamat **háttérfolyamatként** fut, és mindkét űrlap **automatikusan kihagyja a duplikált elemeket** — ugyanazon fájl kétszer történő importálása nem hoz létre második példányt.

> 💡 **Tipp**: Ha az archívumod már a szerveren fájlként található, a [CLI](CLI.md) használatát javasoljuk. Ez elkerüli a böngészős feltöltést, és jobb választás több gigabájtos archívumok esetén.

## 🧭Hozzáférés {#access}

1. Nyisd meg a **Mail Accounts** menüpontot a főmenüben.
2. Használd a fiókok feletti **Import** legördülő menüt, és válaszd az **Import MBox** vagy az **Import EML** opciót.

Az űrlapok elérhetők a **szolgáltatók (adminok)** (minden fiókhoz) és a **saját kezelők (self managers)** (az ő munkájukhoz hozzá assigned fiókokhoz) számára; lásd a [User Management](UserManagement.md#-user-account-permissions) részt. Csak a **felaktivált (enabled)** fiókok jelennek meg import célként — a deaktivált fiókot nem lehet kiválasztani.

## 📨 Import MBox {#import-mbox}

Az MBox a legtöbb e-mail kliens által használt formátum a exportált mappákhoz, valamint az `mbox` stílusú biztonsági mentésekhez.

| Mező | Jelentése |
|-------|---------|
| **MBox File** | A feltöltendő `.mbox` / `.mbx` fájl |
| **Target Account** | A Mail Archiver fiók, amely接收 az üzeneteket |
| **Target Folder** | A mappa, amelybe az üzenetek kerülnek importálásra. Válassz egyet a fiók meglévő mappái közül, vagy írj be egy új nevet — az még nem létező mappát az import során **automatikusan létrehozzuk**. Alapértelmezett értéke: `INBOX`. |

A fájlban lévő összes üzenet ebbe az egyetlen célmappába kerül importálásra. Maga az MBox fájl nem tartalmaz mappainformációt, így az eredeti postafiók szerkezete nem állítható vissza — ha erre szükséged van, használd az EML/ZIP módszert.

## 🗂️ Import EML {#import-eml}

Az EML importálás egy olyan **ZIP archívumot** vár, amelynek tartalma `.eml` fájlokból áll.

- A ZIP **gyökérkönyvtárában** lévő `.eml` fájlok `INBOX`-be kerülnek importálásra.
- A **alközömbben** lévő `.eml` fájlok egy olyan mappába kerülnek importálásra, amelynek **ugyan az neve** van, mint az alközömbnek.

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

- **Fájlméret korlát** — `Upload__MaxFileSizeGB` segítségével konfigurálható (alapértelmezett: **10 GB**). Az űrlap a fájlválasztó mellett mutatja a jelenlegi korlátot.
- **Háttérfeldolgozás** — a feltöltés feladásként kerül a sorba; nem kell nyitva tartanod a böngészőt.
- **Duplikáció kezelése** — az archívumban már meglévő üzenetek kihagyásra kerülnek, és külön számolják őket. A duplikációt a `Message-ID` fejléc, a tárgy (subject) és a küldés dátuma (egy napon belül) alapján azonosítjuk.
- **Hibás bemenet** — az olvashatatlan fájlok egyenként kihagyásra kerülnek, és a státuszoldalon jelennek meg a törlés helyett, ahelyett, hogy az egész importot leállítanák.
- **Haladás** — közvetlenül a feladat státuszoldalára jutsz, amely mutatja a feladat azonosítóját (job ID), a fájl nevét, a fájl méretét, a státuszt, a feldolgozott/összes üzenet számát és a futó számlálókat. Ugyan ez a feladat megjelenik a [Jobs](BackgroundJobs.md) oldalon is.
- **Mégsemelés** — egy futó import törölhető a státuszoldalról. Az addigi importált üzenetek az archívumban maradnak.
- **Audit trail** — az import bekerül az [access log](Logs.md)-be, és utána frissül a fiókonkénti tárhelyhasználat (lásd a [Per-Account Storage](AccountStorage.md) részt).

### Feladat státuszok {#job-statuses}

`Queued` → `Running` → `Completed` / `Failed` / `Cancelled`

A befejező feladat megjelenti, hány üzenet került importálásra, hányhiba történt és hányat hagytak ki duplikáció miatt — például:
*"1420 importált, 3 hiba, 87 duplikáció"*. A sikeres import esetén a feltöltött fájlt törli a szerverről; a hibás elemeket a feladat élettartama alatt megtartjuk, hogy lásd, mi került elutasításra.

## ⚠️ Amire figyelni kell {#things-to-watch-out-for}

- **Rossz fájltípus** — a feltöltés elutasításra kerül, hacsak a kiterjesztés nem az `.mbox`, `.eml` vagy `.zip` egyiké. Az EML űrlap válogatott mezője csak `.zip`-öt fogad el, az MBox űrlapé pedig csak `.mbox`-ot és `.mbx`-et.
- **"0 imported, N duplicates"** — ez nem hiba. Az üzenetek már az archívumban vannak, leginkább egy korábbi import vagy ugyanazon forrásból történő szinkronizálás miatt.
- **Nagyon nagy archívumok** — az MBox fájlt üzenetenként olvassa, így egy több gigabájtos fájl lassú, még háttérben is. Figyeld a haladást a státuszoldalon, ahelyett, hogy újra feltöltenél.
- **Szabad diskhely** — a feltöltött fájlt ideiglenesen el kell tárolni a szerveren, erre pedig hely kell az archívum adatbázisa mellett.
- **Speciális karaktereket tartalmazó mappanevek** — a mappaneveket a ZIP elérési útjai vagy a te megadásaid alapján veszi fel; az import után ellenőrizd a fiók mappalistáját, ha szokatlan karaktereket használtál.

## 🔗 Kapcsolódó dokumentáció {#related-documentation}

- [CLI commands](CLI.md) — importálás csatlakoztatott könyvtárból
- [Account Import (CSV)](Account-Import.md) — egyszerre számos fiók hozzáadása
- [Background Jobs](BackgroundJobs.md) — importfeladatok figyelése és törlése
- [Exporting a Mail Account](Export-Account.md) — az ellenkező irány
- [Setup and Parameters](Setup.md) — `Upload__*` beállítások
