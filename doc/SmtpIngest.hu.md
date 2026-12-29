# 📬 SMTP Ingest {#smtp-ingest}

[← Vissza a dokumentáció indexéhez](index.md)

## 📋 Áttekintés {#overview}

Az SMTP ingest lehetővé teszi, hogy egy upstream mail szerver (Postfix, Mailcow, Exchange, ...) **push**
módon küldjön leveleket a Mail Archiver felé SMTP protokollon keresztül, ahelyett, hogy a Mail Archiver
IMAP protokollon keresztül kérdezgetné le a postaboxokat. Ez egy beépített SMTP listener, amely elfogadja a
üzeneteket, térképezi a boríték alapú címzetteket (envelope recipients) a archiváló fiókokhoz, és az
üzeneteket ugyanazon az útvonalon archiválja, amelyen az IMAP és a Microsoft Graph szinkronizáció is fut.

A listener **soha nem küld levelet**. Nincs kimeneti sorbekezélője (outbound queue) és nincs relay funkciója sem.
A nem megfelelő fiókkal rendelkező üzenetek és a nem értelmezhető üzenetek `250` választ lóval elfogadva törlődnek,
így egy BCC másolat soha nem érkezhet vissza az eredeti feladónak, és nem indíthat el mail loopot.
Csak az ideiglenes adatbázis hiba esetén kapott `451` válasz miatt próbálkozik újra később az upstream szerver.

Az SMTP ingest alapértelmezés szerint **le van tiltva**.

## ⚙️ Konfiguráció {#configuration}

Adja hozzá a szakaszt a `appsettings.json` fájlhoz, vagy állítsa be a környezeti változókat a compose fájljában. Az endpointek listák; ismételje a `Endpoints__N__...` kulcsokat több figyelő socket esetén.

```yaml
services:
  mailarchiver:
    environment:
      SmtpIngest__Enabled: "true"
      SmtpIngest__Endpoints__0__Address: "0.0.0.0"
      SmtpIngest__Endpoints__0__Port: "2525"
    ports:
      - "2525:2525"
```

| Beállítás | Alapértelmezett | Jelentés |
|---------|---------|---------|
| `SmtpIngest__Enabled` | `false` | Bekapcsolja a figyelőt. |
| `SmtpIngest__Endpoints__N__Address` | `127.0.0.1` | Bind interfész. Használja a `0.0.0.0` beállítást, ha az MTA egy másik konténerben fut. |
| `SmtpIngest__Endpoints__N__Port` | `2525` | Figyelő port. |
| `SmtpIngest__Endpoints__N__ImplicitTls` | `false` | A `false` tanúsítvánnyal **STARTTLS**-t kínál; a `true` az első byte-tól TLS-t vár (SMTPS). |
| `SmtpIngest__Endpoints__N__CertificatePath` | üres | PFX/PKCS#12 tanúsítvány elérési útja. Enélkül a port plain text. |
| `SmtpIngest__Endpoints__N__CertificatePassword` | üres | A PFX fájl jelszava. |
| `SmtpIngest__MaxMessageSizeMb` | `100` | A legnagyobb elfogadott üzenet. A nagyobb üzeneteket az SMTP tranzakció során elutasítják. |
| `SmtpIngest__DefaultFolder` | `INBOX` | A költött e-mail archívum mappájának neve. |
| `SmtpIngest__AcceptUnknownRecipients` | `true` | `true`: elfogadja és eldobja a nem térképezett címzettet `250` esetén. `false`: elutasítja a RCPT lépésnél `550` esetén. |
| `SmtpIngest__RequireAuthentication` | `false` | AUTH igénylés a lent megadott hitelesítési adatokkal. **Minden endpointnél tanúsítvány szükséges**, lásd: [Authentication needs TLS](#authentication-needs-tls). |
| `SmtpIngest__Username` / `SmtpIngest__Password` | üres | Egyetlen hitelesítési adat elfogadása, ha hitelesítés szükséges. |
| `SmtpIngest__DeliveryLogRetentionDays` | `30` | Időpont, amelynél a napi adatbázis karbantartás törli a kéz delivery log sorait. A `0` örökre megőrzi őket. |

TLS esetén csatolja (mount) a tanúsítványt a konténerbe, és mutasson a `CertificatePath` beállítással rá, például: `SmtpIngest__Endpoints__0__CertificatePath: /app/certs/smtp.pfx`.
A tanúsítvány egyszer töltődik be, amikor a figyelő elindul.

## 🧭 Admin oldal {#admin-page}

A rendszergazdák a **SMTP Ingest** gomb segítségével érik el az oldalt a fiókok oldalán (`/SmtpIngest`). Az oldal a következőket mutatja:

- **Status**: hogy a listener fut-e, a konfigurált végpontok, valamint a fogadott, tárolt, duplikált, térképezetlen és sikertelen kézbesítések számlálói, valamint az utolsó fogadási idő és az utolsó listener hiba.
- **Recipient mappings**: az alább leírt szabályok. Itt adhatók hozzá, szerkeszthetők, letilthatók vagy törölhetők őket.
- **Recent deliveries**: az utolsó 100 tranzakció a küldő borítékos címével (envelope sender), a címzettekkel, az eredménnyel, a cél fiókkal és a hiba részleteivel együtt.

Az oldal a listenerre nézve olvasható; annak engedélyezése vagy letiltása konfigurációs változtatást és újraindítást igényel.

## 🗺️ Címzett térképezések {#recipient-mappings}

Egy térképezési szabály egy boríték-címzettet (envelope recipient) egy vagy több archiváló fiókhoz rendel.
A minták nem érzékenyek a kis- és nagybetű különbségére, és normalizált kisbetű formátumban tárolódnak.

| Típus | Mintázat | Mit csinál |
|------|---------|--------------|
| **Deliver to account** | pontos cím (`alice@example.org`) vagy `@domain` | A kiválasztott meglévő fiókba archivál. Egy `@domain` szabály minden adott domén címét ugyanahhoz a fiókhoz küldi. |
| **Auto-provision account** | csak `@domain` | Minden egyes címzett cím esetén újrafelhasználja az adott e-mail címmel rendelkező fiókot, vagy létrehoz egyet (`Provider = IMPORT`), és opcionálisan felhasználói hozzáférést biztosít hozzá. Csak a boríték-címzett váltja ki a létrecreation folyamatot; lásd a fejléc-alapú megoldás 5. lépését a jelöltekhez. |
| **Route by headers** | pontos cím | A üzenet fejlécét (`To`, `Cc`, `Bcc`, `Delivered-To`, `X-Original-To`, `X-Envelope-To`, `Envelope-To`, `X-Rcpt-To`) jelölteként használja, amelyeket újra felold (resolve), és minden eredményes fiókhoz archivál egy példányt. Egy opcionális tartalék fiók fogja megvenni az üzenetet, ha egyik jelölt sem oldódik fel. |

A címzetenkénti feloldási sorrend:

1. A pontos cím szabály győz a `@domain` szabály felett.
2. A letiltott szabályokat figyelmen kívül hagyjuk.
3. Az automatikus provizionálás először a `lower("EmailAddress")` ellenőrz minden szolgáltatónál. Egy meglévő fiókot (például ugyanazon a címen elérhető IMAP fiókot) újrafelhasznál, sosem duplikál. A lekérdezés és a beillesztés sorozat hóazva történik egy PostgreSQL advisory lock segítségével, így két egyidejű kézbesítés egy új címre egyetlen fiókot hoz létre.
4. A több boríték-címzett, amely ugyanahhoz a fiókhoz vezet, de-duplikálódik; az üzenet egyszer kerül archiválásra abban a fiókban.
5. Az automatikus provizionálás csak boríték-címzettekhez hoz létre fiókokat. A **Route by headers** szabály által az üzenet fejlécéből vett jelöltet a feladó adja meg, ezért az **Auto-provision account** szabály már meglévő fiók esetén oda delivers, és sosem hoz létre fiókot egy fejlécben szereplő címhez.


Az automatikusan provizionált fiókok nem rendelkeznek IMAP hitelesítéssel, **Import Only** jelzéssel vannak ellátva, a scheduler és a manuális szinkronizálási műveletek pedig átugrikák őket. Az `LastSync` értékük az Unix epoch-nál marad. Ha egy szabálynak van **Owner**-e, a felhasználó a `UserMailAccount` segítségével kapcsolódik a fiókhoz; tulajdonos nélkül csak adminisztrátorok láthatják az új fiókot, amíg azt a felhasználó-kezelésben hozzá nem rendelik.

## 📬 Mailcow Journaling {#mailcow-journaling}

A Mailcow nem rendelkezik beépített archivoló push funkcióval, ezért a journaling két saját funkciójából épül fel: egy **BCC map** minden üzenetet egy dedikált journal címre másol, egy **transport map** pedig ezt a címet a listener felé továbbítja. A journal doménhez nem kell postafiók; ez csak továbbítási célként szolgál. Az alábbi útmutató egy ellenőrzött tesztelési beállítást követ: mailcow alap IP címről, DNS nélkül és TLS nélkül, journal domén: `archive.mailcow.local`.

### Target scenario {#target-scenario}

A mailcow példány minden üzenete, beérkező és kimenő is, a Mail Archiver saját, dedikált archiváló fiókjába kerül, résegek nélkül:

- Egy journalozott domén minden postafiókja megkapja a saját BCC szabályait (egy beérkező, egy kimenő) a `localpart@archive.mailcow.local` címre.
- A journal doménen a Auto-provision szabály minden különálló journal címet a saját archiváló fiókjává alakít (`Provider = IMPORT`), így az archiválás egy az egyre tükrözi a postafiókok listáját.
- A másolatok "слепой" (blind) típusúak, a listener sosem küld e-mailt, így nincs visszasétált (bounce) másolat és nem indul el e-mail loop; a elérhetetlen archiváló sorosítást (queue retry) jelent, nem pedig adatvesztést.
- Egy üzenet, amely több fiókba érkezik, minden fiókban egyszer kerül tárolásra, a fiókonkénti duplikációt pedig a Message-ID alapján azonosítja a rendszer.

### Prerequisites {#prerequisites}

- Futó Mailcow.
  A `MAILCOW_HOSTNAME`nek nem numerikus FQDN-nek kell lennie, még akkor is, ha nincs DNS rekord: a postfix elutasítja a numerikus `myhostname` formátumot, és nem indul el.
- Mail Archiver `SmtpIngest__Enabled: "true"` támogatással, a listener kötve a `0.0.0.0` címre, a port pedig megosztva (például `2525:2525`). A következő ugrásnak (next hop) elérhetőnek kell lennie a postfix konténerről: a konténeren belüli `127.0.0.1` maga a konténer, ezért a host IP címét kell használni.

### 1. Route the journal domain to the listener {#1-route-the-journal-domain-to-the-listener}

Admin UI: System > Configuration > Routing > Transport Maps, egyetlen bejegyzés a mailcow telepítésenként:

- Destination: `archive.mailcow.local` (egy tetszőleges dummy domén, amelyet egyik postafiók sem használ)
- Next Hop: `[mail-archiver-host]:2525` (a listener hostja és portja, a host szögletes zárójelek között)

### 2. Copy mail to the journal address {#2-copy-mail-to-the-journal-address}

Admin UI: Email > Configuration > Address Rewriting > BCC Maps. Minden journalozni kívánt doménnél legfeljebb egy beérkező és egy kimenő szabály:

- Local Destination: a domén a mailcow-ban, pl. `your-domain.com`
- BCC Type: Recipient-dependent (beérkező e-mail)
- BCC Destination: `journal@archive.mailcow.local`
- Active: enabled
- Másik szabály BCC Type Sender-dependent módban a kimenő e-mailhez

Doménenként csak egy beérkező és egy kimenő szabály létezhet; a meglévő szabályokat módosítsa, ahelyett, hogy egy másodikat adna hozzá. A másolatok "слепой" típusúak, az eredeti címzett nem látja őket.

### 3. One archive account per mailbox (optional) {#3-one-archive-account-per-mailbox-optional}

Egyetlen journal cím minden journal e-mailt egyetlen fiókba tesz. Ahhoz, hogy minden postafiók a saját fiókjába kerüljön a journalozás során, adjon meg minden postafiókhoz egy saját BCC szabályt, ahol a Local Destination a postafiók címe, a BCC Destination pedig `localpart@archive.mailcow.local`. A szabály, amelynek a Local Destination értéke egy konkrét cím, csak akkor elfogadható, ha az a cím postafiók vagy aliasként létezik a mailcow-ban. A 4. lépésben meghatározott domén szabály megmarad.

### 4. Map the journal domain in the archiver {#4-map-the-journal-domain-in-the-archiver}

Az SMTP Ingest oldalon (amely a fiókok oldalról elérhető) hozzon létre szabályt `@archive.mailcow.local` számára, **Auto-provision account** típussal. Így minden különálló journal cím saját fiókot hoz létre (`Provider = IMPORT`).

### 5. Verify {#5-verify}

Küldjön egy e-mailt a domén egyik címére, és küldjön egyet róla, majd ellenőrizze a kézbesítési naplót (delivery log) az SMTP Ingest oldalon, valamint a fiókok oldalán az automatikusan létrehozott fiókoknál. A mailcow stacken belül:

```bash
printf 'From: test1@mailcow.test\nTo: test2@mailcow.test\nSubject: test\n\n' \
  | docker exec -i mailcowdockerized-postfix-mailcow-1 sendmail -t
```

Az SMTP Ingest oldalon található számlálók in-memory típusúak, és egy újraindításkor visszaállnak; magát a kézbesítési naplót az adatbázis tárolja, amely az újraindítás után is megmarad.

### Notes {#notes}

- Ha az archiváló nem elérhető, a Postfix a BCC másolatot a sorosításon (queue) tartja és újra megpróbálja; a normál kézbesítés nem blokolódik.
- A listener `250` választ ad a nem feltáblázott vagy nem értelmezhető másolatokra, így egy journal másolat nem tud visszasétálni az eredeti feladó felé.
- Titkosításhoz használjon STARTTLS végpontot tanúsítvánnyal, és állítsa be a `smtp_tls_security_level = encrypt` értéket a következő ugráshoz, vagy tartsák a portot tűzfal mögött. Az implicit TLS végponthoz wrapper mód szükséges, és ezt egy egyszerű transport bejegyzés nem fedezi.

## 📦 Mit tárolunk {#what-gets-stored}

- Minden cél fiók saját `ArchivedEmail` sort kap ugyanazzal a Message-ID-val, a konfigurált alapértelmezett mappával és a normál duplikációkezeléssel. Egy üzenet, amely két fiókba érkezik, kétszer kerül tárolásra, egyszerenként minden fiókra.
- A duplikáció felismerése fiókonként történik. Ha egy fiókot IMAP protokollon keresztül is szinkronizálnak, és az archív másolat már létezik, a következő IMAP szinkron felismeri a Message-ID-t, és kihagyja az üzenetet.
- Ha az **Original Message Storage** be van kapcsolva, a pontos SMTP `DATA` byteok a forrás `smtp` információkkal együtt kerülnek tárolásra, így a `X-Raw-Message-Source: smtp` azonosítja őket. A csatolmányok részt vesznek a normál csatolmány-deduplikációban.
- A kézbesítési napló minden cél fiókhoz egy sort, valamint nem térképezett és sikertelen üzenetekhez is sorokat rögzít. Egy tárolt e-mailt, amelynek eredeti példányát nem lehetett írni, **Stored** állapotban és részletes szöveggel rögzítjük. A `DeliveryLogRetentionDays`nél idősebb sorokat az adatbázis karbantartás törli.

## 🔒 Biztonsági megjegyzések {#security-notes}

- A listenert `127.0.0.1` címre vagy belső interfészre rögzítse. A listener nem
  tesz elérhetővé távoli IP-engedélyes listát, így a környező hálózat szolgál
  Hozzáférés-szabályozásként.
- Alkalmazson egy tűzfalat az alkalmazás előtt második rétegként: korlátozza a
  hallgatási portot az MTA címére vagy hálózatra host tűzfal, konténer
  hálózati szabály vagy az útvonalon lévő tűzfal szabály révén, hogy ne
  lehessen elérni más hostok számára.
- Használjon tanúsítványt (STARTTLS vagy implicit TLS) funkciót, és engedélyezze
  a `RequireAuthentication`-et, amikor az MTA megbízhatatlan hálózaton keresztül csatlakozik.
  Az autentikáció csak TLS felett működik, lásd: [Authentication needs TLS](#authentication-needs-tls).
- A listener csak leveleket fogad. Soha nem nyit kimenő kapcsolatokat, és soha nem
  küld értesítéseket, visszatérési üzeneteket (bounces) vagy kézbesítési állapotjelentéseket.

### Authentication needs TLS {#authentication-needs-tls}

A `RequireAuthentication` csak olyan végpontokon működik, amelyek rendelkeznek tanúsítvánnyal
(`CertificatePath`). Az SMTP könyvtár csak TLS sessionek esetén kínálja a `AUTH` funkciót,
soha nem plain-text kapcsolatokon. Ha `RequireAuthentication` beállítása történik tanúsítvány nélkül,
akkor egyik kliens sem tud autentikálni, ugyanakkor minden `MAIL FROM` továbbra is
`530 authentication required` hibával kerül elutasításra.
A `530` végleges hiba, ezért az upstream MTA visszatérítési üzenetet küld a journal másolatáról a feladó felé.
Az alkalmazás nem figyelmeztet erre a kombinációra a folyamat megindításakor.

Az autentikáció használatához:

- Állítsa be a `SmtpIngest__Endpoints__N__CertificatePath` (és `CertificatePassword`) paramétereket **minden**
  végpontnál. A `RequireAuthentication` minden végpontra vonatkozik, beleértve azokat is, amelyek
  nem rendelkeznek tanúsítvánnyal.
- Állítsa a `SmtpIngest__ImplicitTls` értéket `true`-ra az implicit TLS esetén, vagy hagyja, hogy az MTA
  STARTTLS-t használjon a végponton.
- Konfigurálja az MTA-t úgy, hogy STARTTLS-t vagy implicit TLS-t használjon a következő ugrásnál (next hop). A plain text módban maradó kapcsolat nem tud autentikálni, és elutasításra kerül.

## 🛠️ Hibaelégítés {#troubleshooting}

- A státusz kártya azt mutatja: **Not listening**, és megjeleníti az utolsó hibát, ha a port már foglalt, vagy a tanúsítvány nem tölthető be. A listener 30 másodpercenként megpróbálja újraindítani; javítsa a konfigurációt, majd indítsa újra, vagy várja meg a következő kísérletet.
- Egy **Unmapped** eredményű üzenet érkezett a listenerhez, de egyik szabály sem vonatkozott rá. Adjon hozzá egy mappinget, vagy kapcsolja ki a `AcceptUnknownRecipients` funkciót, hogy az RCPT időszakban elutasítsa az ismeretlen címzetteket.
- Az MTA `530 authentication required` jelzést küld minden üzenetnél, annak ellenére, hogy a hitelesítő adatai helyesek: az endpoint nem rendelkezik tanúsítvánnyal, így a `AUTH` soha nem kerül felajánlásra. Lásd: [Authentication needs TLS](#authentication-needs-tls).
- Egy **Stored** sor, amelynek részleteletlen leírása az *Archived, but the original message could not be stored*, egy olyan új e-mailt jelent, amelynek az eredeti üzenetét nem sikerült elmenteni (például a lemez megtelt miatt). Magát az e-mailt elárşivelték.
- Egy **Failed** sor a részletezet oszlopban tartalmazza a kiváltási (exception) üzenetet. Egy ideiglenes adatbázis hiba `451` jelzést küld vissza az MTA-nak, amely megtartja az üzenetet a sorban, és újra megpróbálja küldeni.
