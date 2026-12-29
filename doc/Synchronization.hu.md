# 🔄 Mail Synchronization (Quick vs. Full Sync) {#mail-synchronization-quick-vs-full-sync}

[← Back to Documentation Index](index.md)

## 📋 Overview {#overview}

A Mail Archiver minden engedélyezett postafiókot automatikusan, háttérben szinkronizál a `MailSyncBackgroundService` segítségével. A szolgáltatás futtat egy rövid lekérdezési ciklust (60 másodpercenként), meghatározza, mely fiókok esedzesek, majd szinkronizálja azokat – egyetlen ciklus alatt akár `MailSync:MaxConcurrentSyncs` fiókot párhuzamosan – mielőtt minden egyes fiókot újra ütemezne a saját szinkronizationi intervalluma szerint. Az intervallumok globálisan, a `appsettings.json` segítségével konfigurálhatók, és fiók szinten felülírhatók a Create/Edit oldalon.

Két különféle szinkronizációs mód létezik:

| Mode | Triggered by | Scope |
|------|--------------|-------|
| **Quick Sync** (incremental) | Minden szinkronizációs ciklus (fiókonkénti intervallum) | Csak az utolsó sikeres szinkronizálás óta megjelent/változott üzenetek |
| **Full Sync** (resync) | Új fiók, manuális gomb, `AlwaysForceFullSync`, vagy fiók alatti / globális Full Sync intervallum | Minden üzenet minden nem kizárt mappában |

Mindkét módot biztonságos ismételt futtatni – a Mail Archiver felismeri a duplikációkat, és kihagyja azokat az üzeneteket, amelyek már archiválva vannak. Egy üzenet akkor számít duplikáltnak, ha a `MessageId` már az archívumban található, a tárgy (subject) és a küldés dátuma pedig egy napon belül megegyezik; ha bármelyik dátum ismeretlen, csak a tárgyat hasonlítja össze. A M365 szinkronizálás és az EML/MBOX import esetén egy üzenet akkor is duplikáltnak minősül, ha a feladó, a címzettek, a tárgy és a küldés időpontja két másodpercen belül megegyezik, de csak akkor, ha a beérkező üzenetnek vagy az archivált másolatnak nincs használható `MessageId`. Két valódi, de különböző `MessageId` mindig két különböző e-mail; a fingerprint (ujjlenyomat) ilyenkor már nem párosítja össze őket.

Az egynapos keretrendszer szándékos, mivel a régebbi sorok időzóna-eltéréssel tárolhatók. A hátrány az, hogy egy olyan feladó, aki egy változatlan tárgyhoz tartozó `MessageId`-et **gyakrabban használ újra, mint naponta egyszer** (például néhány óránként küldött emlékeztetőt), még mindig tévesen duplikáltnak tűnhet: az utóbbi üzenet ilyenkor kihagyódik az archiválásból, és ha a delete-after-archiving funkció be van kapcsolva, törlődik a szerverről anélkül, hogy valaha is archiválva lett volna. A teljes egy napnál vagy annál nagyobb különbséggel küldött e-maileket mindig külön archiváljuk.

---

## 🔁 A szinkronization ciklus áttekintése {#the-sync-cycle-at-a-glance}

```mermaid
%%{init: {"flowchart": {"rankSpacing": 22, "nodeSpacing": 30, "padding": 6}}}%%
flowchart TD
    A[Background tick picks the most<br/>overdue accounts, up to MaxConcurrentSyncs] --> B{LastSync is<br/>the Unix epoch?}
    B -->|Yes| C[Full Sync<br/>every message]
    B -->|No| D[Quick Sync<br/>LastSync minus 12 h]
    C --> E[Walk the folders]
    D --> E
    E -->|missing| F[Missing folder<br/>does not hold LastSync back]
    E -->|fails| G[Failed folder<br/>holds LastSync back]
    E -->|readable| H[Archive new messages,<br/>skip duplicates,<br/>advance the checkpoint]
    F --> I{Any failed message<br/>or failed folder?}
    G --> I
    H --> I
    I -->|Yes| J[LastSync stays put<br/>next cycle re-reads the window]
    I -->|No| K[LastSync = now<br/>checkpoints dropped]
    J --> L[Retention passes]
    K --> L
```

Az utolsó döntés az, amely számít. `LastSync` csak akkor halad tovább, ha a futás
sikeresen lezárult **és** nem voltak elhasznált üzenetek, **és** nem voltak elhasznált mappák. Ezért egy
olvashatatlan mappával rendelkező postafiók folyamatosan újra olvasta ugyanazt az ablakot
helyett, hogy csendben tovább lépne rajta — és ezért egy korán lezárt futás (timeout, lemondás, rate limit)
helyett egy újraolvasást igényel, nem pedig levélvesztést.

---

## ⚡ Gyors szinkronizálás (Inkrementális szinkronizálás) {#quick-sync-incremental-sync}

A gyors szinkronizálás a normál működési mód, amely a beállított intervallumban fut automatikusan. A globális alapértelmezett érték `MailSync:IntervalMinutes` perc (alapértelmezett 15); minden egyes fiók felülírhatja ezt a saját `SyncIntervalMinutes` értékével, amelyet a Create/Edit oldalon lehet beállítani (hagyja üresen a globális alapértelmezett érték használatához).

### Hogyan működik {#how-it-works}

1. Minden engedélyezett fiók esetében (kivéve a `IMPORT` szolgáltatói fiókokat) a szolgáltatás beolvassa a fiók `LastSync` időbélyegét.
2. Egy dátumszűrő készül a `LastSync` alapján:
   - **IMAP**: `SearchQuery.DeliveredAfter(LastSync − 12 hours)`
   - **M365 (Graph)**: `receivedDateTime ge (LastSync − 12 hours)`
3. A 12 órás átfedés szándékos. Ez azoknak az üzeneteknek segít elérni, amelyeket a szolgáltató az előző szinkronizálás elindítása után továbbított, de valamivel korábbi szerver-időbélyeggel, valamint kezeli a levelezőszerver és a Mail Archiver hoszt közötti kisebb időeltéréseket is. A duplikációkat a duplikáció-ellenőrzés szűri ki, így az átfedés sosem hoz létre duplikált bejegyzéseket.
4. Minden nem kizárt mappával kapcsolatban a szűrt üzenetlista darabokban lekérhető és archiválható. A már meglévő üzeneteket kihagyjuk.
5. **Sikeres befezést** követően (nincs elhasadt üzenet, nincs egészében elhasadt mappa, nem érتék el a rate-limit), a `LastSync` értéket `DateTime.UtcNow`-ra állítja, és a következő ciklus onnan indul.
6. Ha **bármely üzenet feldolgozása elhibásult**, vagy **egyetlen mappa sem szinkronizálható** (lásd: [Folders That Fail as a Whole](#-folders-that-fail-as-a-whole)), a `LastSync` értéket **nem** frissíti, így a következő ciklus újra megpróbálja ugyanazt az időintervallumot.
7. Ha a fiók **rate-limit** korlátozás alá került (lásd: [Rate Limit Handling](RateLimitHandling.md)), a `LastSync` értéket is érintetlenül hagyja, és a szinkronizálás mappánkénti ellenőrzőpontról (checkpoint) folytatódik, amint a napi kvóta újraáll.

### Mikor látja {#when-you-see-it}

- Automatikusan, néhány percenként, minden engedélyezett fiók esetében.
- Egy új fiók első szinkronizálása befejeződését követően (az első ciklus Full Sync, lásd alább).
- Nincs szükség felhasználói műveletre.

## 🗄️ Teljes szinkronizálás (Resync) {#full-sync-resync}

A Teljes szinkronizálás figyelmen kívül hagyja a dátumszűrőt, és a szerverről minden egyes nem kizárt mappában található **minden** üzenetet letölti, az időponttól függetlenül.

### Mi váltja ki a Teljes szinkronizálást {#what-triggers-a-full-sync}

A Teljes szinkronizálás akkor triggered, ha egy fiók `LastSync` értékét a Unix epoch-ra (`1970-01-01T00:00:00Z`) állítják. Ez négy helyzetben fordul elő:

1. **Új fiók** – Minden új létrehozott IMAP vagy M365 fiók `LastSync = 1970-01-01` értékkel indul. Ez nedenle az adott fiók első ütemezett szinkronization ciklusa automatikusan Teljes szinkronizálás, amely elvégzi az elsődleges archív importot.
2. **Manuális "Full Resync" gomb** – A *Account Details* oldalon a **Full Resync** gomb (`MailAccounts/Resync`) a `LastSync` értéket az epoch-ra állítja, és azonnal elindítja a szinkronizálást a kérés előterében.
3. **`MailSync:AlwaysForceFullSync = true`** – Ha ez a konfigurációs flag engedélyezve van, a háttérszolgilis minden egyes engedélyezett fiók `LastSync` értékét az epoch-ra állítja **minden szinkronizálási ciklus elején**. Ez gyakorlatilag minden ciklust Teljes szinkronizálássá alakít. Ez csak hibaelégítés céljából szolgál, és a probléma megoldása után vissza kell kapcsolni, mivel drasztikusan növeli a terhelést a mail szerveren és a Mail Archiver instancián is.
4. **Fiókonkénti vagy globális Teljes szinkronizálási intervallum** – Ha egy fiókhoz `FullSyncIntervalHours` érték van beállítva (Create/Edit oldal), vagy a globális alapértelmezett `MailSync:FullSyncIntervalHours` konfigurálva van a `appsettings.json`-ben, a háttérszolgilis automatikusan elindít egy Teljes szinkronizálást, miután az intervallum eltelt az облі fiók utolsó teljes szinkronizálása (`LastFullSync`) óta. A fiókonkénti érték elsőbbséget élvez; ha egyik sem van beállítva, nem fut automatikus teljes szinkronizálás, és csak a manuális resync gomb (és a fent említett `AlwaysForceFullSync`) marad aktív. Miután a teljes szinkronizálás befejeződött, a `LastFullSync` értéket `DateTime.UtcNow`-ra frissítjük, így a következő teljes szinkronizálás attól a pontonról kerül ütemezésre.

### Viselkedés a Teljes szinkronizálás alatt {#behavior-during-a-full-sync}

- Nincs `DeliveredAfter` / `receivedDateTime ge …` szűrő alkalmazva. A szervertől úgy kérik, hogy visszaadja a mappában található összes üzenetet.
- Ha a szerver kevesebb eredményt ad vissza, mint amennyit a mappa valójában tartalmaz (néhány IMAP szerver korlátozza az `SEARCH` eredményeket), a Mail Archiver érzékeli a különbséget, és a szinkronizálás a szekvencia szám alapján történő összes `UniqueId` lekérésére vált át, így semmilyen üzenet nem tűnik el csendben.
- Az már az archívumban lévő üzenetek duplikátaként jelennek meg, és kihagyódnak – a meglévő archív másolatot **nem** írják felül. Ha egy duplikátát egy korábban eltérő mappanév alatt találnak, a tárolt `FolderName` mező frissül, hogy tüközze a jelenlegi helyet.
- Nagyméretű postafiókok esetén a Teljes szinkronizálás több óráig vagy akár napokig is eltarthat. Ha a sávszélesség-követés engedélyezve van, a szinkronizálás rendesen szünetel a napi kvótánál, és a következő napon a mappánkénti ellenőrzőpontokról (checkpoints) folytatódik (lásd: [Rate Limit Handling](RateLimitHandling.md)).
- A `LastSync` értéket csak akkor frissítjük `DateTime.UtcNow`-ra, ha a Teljes szinkronizálás sikeresen befejeződik hibás üzenetek és hibás mappák nélkül, pontosan úgy, mint egy Quick Sync.

### Mikor használjunk manuális Teljes szinkronizálást {#when-to-use-a-manual-full-sync}

Használja a **Full Resync** gombot, ha:

- Megváltoztatta a fiók **kizárt mappák** (excluded folders) listáját, és szeretné megerősíteni, hogy az archívum egyezik a jelenlegi kiválasztással.
- Gyərdolná, hogy az archívumból hiányoznak üzenetek (pl. szerverátültetés, szolgáltatókimaradás vagy óra-eltérés miatt).
- Átmigrálták a postafiókot egy másik backendre, és ellenőrizni szeretné a teljes kapsamosságot.
- Újra észlelni szeretné azokat az üzeneteket, amelyeket a szerveren mappák között mozogattak el.
- A mappák, amelyek korábban nem voltak láthatóak a Mail Archiver számára, újra láthatóvá váltak — pl. az Outlook.com mappák, amelyeket harmadik féltől származó klienseken keresztül hoztak létre, és amelyek az IMAP mappa-listázásból szűrődtek ki, amíg át nem neveztek őket a webes felületen keresztül (lásd: [Personal Microsoft Account Setup → Troubleshooting](MSA_Outlook_Setup.md#-troubleshooting)). Teljes szinkronizálásra van szükség, mert egy Quick Sync nem töltne vissza az으로bb üzeneteket ezekben a mappákban.

**Ne** használja a Teljes szinkronizálást:

- Állandó műveletként – felesleges terhelést okoz a szolgáltatónak és a Mail Archiver instanciának is.
- Az üzenet-testek vagy metaadatok "frissítésére" – a duplikátákat kihagyjuk, így a meglévő archív másolatokat a Teljes szinkronizálás nem frissíti. Ahhoz, hogy egy archivált üzenetet kicseréljen, először törölnie kell azt az archívumból, majd el kell indítania egy (Quick vagy Full) szinkronizálást.
- Állandóan a `AlwaysForceFullSync=true` segítségével – hagyja ezt kikapcsolva a terméküzemben (production). Ez egy diagnosztikai kapcsoló, nem pedig működési mód.

## 🆚 Gyors szinkronizálás vs. Teljes szinkronizálás áttekintése {#quick-sync-vs-full-sync-at-a-glance}

| Aspekt | Gyors szinkronizálás | Teljes szinkronizálás |
|--------|-----------|-----------|
| Dátum szűrő | `LastSync − 12 h`-tól mostanáig | Nincs (összes üzenet) |
| Tipikus volumen | Néhány új üzenet | Teljes postafiók |
| Időtartam | Másodpercek | Percek | Minutenál hosszabb (a postafiók méretétől és a szolgáltató korlátaiattól függően) |
| Sávszélesség igény | Alacsony | Magas |
| `LastSync` frissítve sikeres esetben | Igen | Igen |
| `LastSync` frissítve hibás / rate-limit esetén | Nem (próbálkozik a következő ciklusban) | Nem (folytatja a naplózott pontból) |
| Duplikáció kezelése | Már archivált üzenetek kihagyása | Már archivált üzenetek kihagyása |
| Indító | Időzítő (számlásonkénti intervallum) | Új fiók, manuális gomb, `AlwaysForceFullSync`, vagy Teljes szinkronizálás intervallum |
| Ajánlott | Napi működéshez | Kezdő importáláshoz és alkalmi ellenőrzéshez |

## ⚙️ Konfiguráció {#configuration}

A szinkronizációs viselkedést a `appsettings.json` `MailSync` szekciója szabályozza (vagy a Dockerben a `MailSync__*` környezeti változók). A teljes paraméterlistát a [Setup.md](Setup.md) dokumentációban találja.

| Beállítás | Alapértelmezett | Leírás |
|---------|---------|-------------|
| `MailSync:IntervalMinutes` | `15` | Globális alapértelmezett az accountonkénti szinkronizációs intervallumhoz, perces egységben. Minden account felülbírálhatja ezt a Létrehozás/Szerkesztés oldalon (hagyja üresen a fenti alapértelmezett használatához). |
| `MailSync:FullSyncIntervalHours` | _unset_ | Opcionális globális alapértelmezett az automatikus teljes újraszinkronizálásokhoz, órában kifejezve. Ha nincs beállítva (az alapértelmezett), nem fut automatikus teljes szinkronizálás, hacsak nem állít meg egy accountonkénti `FullSyncIntervalHours` értéket. Az accountonkénti értékek felülbírálják ezt. |
| `MailSync:TimeoutMinutes` | `0` (none) | Accountonkénti szinkronizációs timeout. Egy olyan szinkron, amely tovább fut, mint amennyi szabad, a következő üzenet határon áll le, és a következő futtatáskor folytatja. A `0` (az alapértelmezett, vagy bármilyen nem pozitív érték) azt jelenti, hogy nincs timeout. See [Stopping a Sync Early](#-stopping-a-sync-early). |
| `MailSync:ConnectionTimeoutSeconds` | `300` | IMAP kapcsolat timeout. |
| `MailSync:CommandTimeoutSeconds` | `600` | IMAP parancs timeout. |
| `MailSync:AlwaysForceFullSync` | `false` | Ha `true`, minden ciklus egy Full Sync minden account számára. **Csak diagnosztikai célú – ne használja terméküzemben.** |
| `MailSync:IgnoreSelfSignedCert` | `false` | Magánkézzel aláírt TLS tanúsítványok elfogadása (nem megbízható root, hiányos lánc) és a hostname eltérések elfogadása az IMAP kapcsolatoknál — pl. Proton Bridge, amelynek a tanúsítványa `127.0.0.1` számára készült. Az egyéb lánc problémák, például az lejárt tanúsítványok, továbbra is elutasításra kerülnek. |
| `MailSync:MaxConcurrentSyncs` | `1` | Hány account szinkronizálás futhat egyszerre. A slotok újratöltődnek, amint felszabadulnak, lásd: [How accounts are scheduled](#-how-accounts-are-scheduled). A `1` soros szinkronizálást biztosít; növelje a párhuzamosítás érdekében — ügyeljen a szolgáltató sebességkorlátaira és a helyi erőforrás-használatra. |
| `MailSync:InterAccountDelaySeconds` | `0` | Opcionális, másodperces késleltetés (stagger delay), amely minden account szinkronizációs feladat végén alkalmazásra kerül. Hasznos a hirtelen kezdések (burst-starts) elkerülésére, amikor `MaxConcurrentSyncs > 1`. A `0` kikapcsolja. |
| `MailSync:MaxIssuesPerKind` | `20` | Hány típusú probléma marad meg egy szinkronizálási feladatnál az account oldalon — a sikertelen mappák, a hiányzó mappák és a sikertelen üzenetek külön költségvetésűek. Minden ezen túliejętőt csak számlál, nem tárol. A `0` kikapcsolja a részletezést, és csak a számlálókat hagyja meg. |
| `MailSync:GlobalExcludedFolders` | _empty_ | Mely mappák kerülnek kizárva az összes account szinkronizálásából, kiegészítve az egyes accountok saját listájához. Lásd: [Excluded Folders](#-excluded-folders) lentebb. |
| `MailSync:ExcludeSubfolders` | `false` | Ha egy kizárási bejegyzés a megnevezett mappa alatti mappákat is lefedi mindkét listában. Lásd: [Excluded Folders](#-excluded-folders) lentebb. |

> 💡 Mind a normál szinkronizációs intervallum, mind a teljes szinkronizálási (full-sync) intervallum felülírható accountonként a **Create/Edit Mail Account** oldalon. Hagyja üresen az accountonkénti mezőket, hogy a fenti globális alapértelmezett értékekre térjen vissza. Az account teljes eltávolításához a schedulerből, tiltsányozza le azt (kapcsolja ki az *Enabled* kapcsolót az Account Details oldalon).

---

## 🚫 Kibuczált mappák {#excluded-folders}

A mappák két helyről zárhatók ki a szinkronizálásból, és a két lista **aditív**: egy mappát akkor hagy ki a rendszer, ha az **mindegyik** listával találkozik. Egyik lista sem tartalmazhatja újra azt, amit a másik már kizárt, így bármelyik listához új elem hozzáadása csak mappák eltávolítását eredményezheti a szinkronizálásból.

| Forrás | Hatókör | Hol |
|--------|-------|-------|
| Fiók kizárási lista | Egyetlen fiók | *Create/Edit Mail Account* oldal |
| `MailSync:GlobalExcludedFolders` | A telepítés minden fiókja | `appsettings.json` vagy `MailSync__GlobalExcludedFolders__<n>` |

A globális lista **alapértelmezés szerint üres**, így egy olyan telepítés, amely sosem konfigurálja azt, pontosan úgy viselkedik, mint korábban. Ez azért létezik, hogy ha sok postafiók kerül importálásra ugyanabból a szerverről, ne kelljen minden egyes fiókhoz azonos kizárási listát fenntartani.

Mindkét lista ugyanazokat a megfelelési szabályokat használja, így nem térhetnek el egymástól:

1. pontos egyezés a mappa teljes elérési útja alapján (`INBOX/Drafts`);
2. pontos egyezés a mappa saját neve alapján (`Drafts`), ami akkor is működik, ha a szerver előtagos elérési utat jelent, de a felhasználó a rövid nevet gekteti be;
3. elérési út suffix (suffix-alapú) egyezés, amely felismeri a különbsé trươngokat — `Drafts` egyezik a `INBOX.Drafts` és a `INBOX/Drafts` elemekkel is — valamint a szerver által előtagozott neveket, mint például a `[Provider]/Drafts`;
4. minden, ami egy megadott mappán belül található, így a `Archive` lefedzi a `Archive/Team` és a `INBOX.Archive.Team` elemeket is, amennyiben a `MailSync:ExcludeSubfolders` be van kapcsolva (ez alapértelmezés szerint ki van kapcsolva, megfelelve a beállítás megjelenése előtti viselkedésnek). Állítsa `true` értékre, hogy egy postafiók-fát a gyökere megnevezése helyett a benne lévő mappák megnevezése nélkül zárjon ki; az alapértelmezett beállítással egy elem csak azt a mappát jelöli meg, amelyet megneveztek.

Minden összehasonlítás nem érzékeny a kis- és nagybetűre. A teljes elérési út suffix szabálya a mappaseparátorra rögzül, így a `Archive` nem viszi magával egy `ArchiveWeek` nevű mappát. A névösszehasonlítás nem rögzül ugyanígy: egy rövid elem bármely olyan mappát is felismer, amelynek a neve **végződik** az elemmel, így a `Archive` magával viszi egy `OldArchive` nevű mappát is. Ahhoz, hogy hasonló nevű mappák közül pontosan egy mappát zárjon ki, adja meg annak teljes elérési útját.

A 4. szabály úgy rögzül a separátorra, ahogy az a 3. szabály is, így egész mappákat vesz fel, és soha nem egy név részét: a `Archive` lefedzi a `Archive/Team`-et, míg egy `Team Archive Review` nevű posta mappa megmarad a szinkronizálásban. Az ősmappák csak az elérési út alapján hasonlítódnak össze, így a nem rögzített névösszehasonlítás nem terjed át a mappa gyermekelemére. Egy `.` bárhol megjelenik, separátorként számít, ami azt jelenti, hogy egy olyan szerveren, amely a `/` karakterrel választja el az elemeket, egy szó szerint `Archive.ics` nevű felső szintű mappa úgy jelenik meg, mintha a `Archive` alatt lenne.

**Alapértelmezés szerint egyetlen mappa neve sem kerül kizárásra.** Az, hogy mely nevek érdemek, hogy listázzuk őket, teljesen a szervertől és annak nyelvétől függ — egy postafiók-fa, amely naptár-, kapcsolat-, feladat- és jegyzettel is rendelkezik, gyakori ok az erre a funkcióra, de a Mail Archiver nem feltételezi ezt. Tekintsen a [Setup.md](Setup.md) dokumentációra egy konfigurációs példáért.

Bármelyik lista módosítása nem távolít el semmit, ami már archiválva lett. Futtasson utána egy [Full Sync](#-full-sync-resync) folyamatot, ha ellenőrizni szeretné, hogy az archiválás megegyezik-e a jelenlegi kiválasztással.

A kizárás mindenhol alkalmazható, ahol a mappalista átjárásra kerül, nem csak az archiválás során: egy kizárt mappát a szerveroldali törlési folyamat is kihagy (lásd alább), így egy bejegyzés a mappát a szerveren is védi.

## 🗑️ Szerveroldali törlés a szinkronizálás során {#server-side-deletion-during-sync}

Ha egy fiókban `DeleteAfterDays` van beállítva (> 0), a Mail Archiver minden szinkronizálás után törli a **levél szervérről** a beállított küszöbértékenél idősebb üzeneteket:

- **IMAP**: `SearchQuery.SentBefore(now − DeleteAfterDays)` mappánként, majd expunge.
- **M365 (Graph)**: `receivedDateTime lt (now − DeleteAfterDays)` mappánként, majd delete.

A Mail Archiverben tárolt archivált példányokat ez **nem** érinti – csak a szerveroldali postafiók csökkentődik. Az egyik kizárási listán ([Excluded Folders](#-excluded-folders)) szereplő mappákat ez a törlési folyamat kihagyja, így azok a szerveren érintetlen maradnak. Lásd a [Retention Policies](RetentionPolicies.md) részt a helyi megőrzési szabályokról, amelyek azt szabályozzák, hogy az archivált példányokat meddig kell megőrizni.

---

## 🛟 Azok üzenetek visszaverése, amelyeket a szerver hiányosnak jelöl {#recovering-messages-the-server-reports-as-missing}

Néhány szerver elutasít egy üzenetet a normál UID fetch során, de mégis használható MIME dokumentumot ad vissza egy sima `BODY[]` fetch esetén. Ezt régebbi, on-premises Exchange szervereken tapasztaltuk, ahol a fetch a következő hibával sikertelenül zárul:

```
MailKit.MessageNotFoundException: The IMAP server did not return the requested message.
```

Egy ilyen mechanizmus nélküli megoldás esetén az ilyen üzenet elhibázott e-mailnek számít, és mivel a `LastSync` nem halad előre, amíg egy fiók hibákat jelez, a fiók minden futtatáskor ugyanazokat az üzeneteket olvassa újra, így soha nem tesz haladást.

**Amit a Mail Archiver tesz:** pontosan egy további fetch kísérletet tesz meg az adott UID esetén, és csak ezen a specifikus hibánál. Az autentikációs problémák, a kapcsolatvesztés, a throttling és a parse hibák nem érintettek, a meglévő ideiglenes újrapróbálási (transient-retry) viselkedés pedig változatlan. A kísérlet olvasható (read-only): nincs üzenet, amely olvasottnak jelölődne, nincs jelző (flag), amely megváltozna, semmi nem kerül mozgatásra vagy törlésre. Csak akkor számít sikeresnek, ha a nyers adat ténylegesen megérkezett **és** MIME üzenetként ki volt解析ítva — minden egyéb esetben az üzenet továbbra is elhibázott e-mailnek számít. A visszaverett üzenetek ezután a normál archiválási folyamaton mennek keresztül, beleértve a duplikáció-ellenőrzést is, így egy ismételt teljes szinkronizálás nem archiválja őket kétszer.

**Szolgáltatói hibahelyőrzők:** a szerver által visszaadott adat gyakran nem az eredeti üzenet, hanem egy dokumentum, amelyet a szolgáltató generált helyette, például:

```
Subject: Retrieval using the IMAP4 protocol failed for the following message: 270198
From: Microsoft Exchange Server 2010

The server couldn't retrieve the following message: ...
```

Ezt pontosan úgy archiváljuk, ahogy megérkezett, és soha nem írjuk át a benne idézett feladó, tárgy vagy lemez (body) adatokat. A Mail Archiver nem képes olyan tartalmat visszaverni, amelyet maga a szolgáltató megtagad a MIME formátumba konvertálását; az, amit megőr, a legjobb képbedali, amelyet a szerver képes biztosítani, valamint az a tény, hogy egy helyőrző érkezett meg. Mindegyiküket `Warning` szinten logoljuk fiók, mappa, UID és tárgy információkkal.

**Ha a fallback üresen tér vissza**, az üzenet továbbra is elhibázott e-mail marad, pontosan úgy, mint korábban, és a kísérletet `Warning` szinten logoljuk a csendes átmenet helyett — egy nem lekérdezett üzenet soha nem tűnhet archiváltnak. Ha egy szerver ilyen módon következetesen viselkedne, a dokumentált következő lépés az, hogy külön fetcheljük a `BODY.PEEK[HEADER]` és `BODY.PEEK[TEXT]` elemeket, majd gyűjtsük össze őket egyetlen MIME dokumentumba. Ez egy valóban más kérés, míg a jelenlegi fallback ugyanaz a kérés, csak másképp olvasva. Ezt szándékosan nem implementáltuk: minden üzenetnél egy második round trip költsége van, és egy új állapotot ("header arrived, text did not") kellene definiálni, ráadásul eddig tapasztalt szerverek egyetlen sem igényelte ezt.

Mindkét szám szerepel a fiók befejezettségének log sorában:

```
Sync completed for account: Example. New: 0, Failed: 0, Deleted: 0, Recovered: 25, Provider placeholders: 25, Failed folders: 0
```

A `Recovered` azokat az üzeneteket számolja, amelyeket a fallback megmentett; a `Provider placeholders` pedig azok részhalmazata, amelyek szolgáltató által generált hibadokumentumoknak bizonyultak. A `Failed: 0` mellettük jelzi a funkció lényegét — a fiók már nem áll meg lehenti folyamatban.

## 📁 Összesen hibás mappák {#folders-that-fail-as-a-whole}

Egyetlen üzenet is hibázhat, és egy mappa egységként is hibázhat — a szerver felsorolja, de a megnyitása vagy a benne végzett keresés hibát okoz. Egyes szerverek `LIST`/`LSUB` keresztül hirdetnek mappákat, amelyek később `EXAMINE`-on `NO ... doesn't exist` választ adnak.

Ezeket külön számolják, egyet minden mappára:

```
Sync completed for account: Example. New: 120, Failed: 0, Deleted: 0, Recovered: 0, Provider placeholders: 0, Failed folders: 2
```

Az `Failed folders: 2` azt jelenti, hogy két mappa egyáltalán nem szinkronizálhatólt. Ez **nem** azt jelenti, hogy bármelyik konkrét üzenet hibázott — amikor egy mappát nem lehet megnyitni, semmi nem derül ki benne lévő üzenetekről, így semmilyen hibás üzenetszám nem lenne hiteles.

**Miért van erre külön számláló.** A mappa szintű hiba korábban hibás *üzenetként* került rögzítésre, annyi üzenetként, amennyi éppen feldolgozásra került abban a mappában. Ezt a számot csak kitalálták, és felülíró módon felülírta a mappa valódi, üzenetenkénti hibáit. Így egy hozzáférhetetlen mappa akár több száz hibás üzenetet is jelenthetett, amelyek valójában tökéletesen archiválva voltak.

**Hatása az `LastSync`-ra, változatlan.** Egy mappa, amely egészében hibázott, továbbra is akadályozza az `LastSync` haladását, pontosan úgy, ahogy az akkor volt, amikor hibás üzenetként volt számlálva. Csak a jelentés változott meg, nem a viselkedés: a fiók továbbra is ugyanazt az időintervallumot próbálja meg újra a következő ciklusban. Ez szándékos — az az incrementális szinkronizálás, amely túllépett egy mappán, amelyet sosem sikerült beolvasnia, soha nem tér vissza majd hozzá az abban lévő levelekért.

Mindkét számláló látható az `Information` szinten, és a figyelmeztetés, amely megnevezné őket, minden alkalommal megjelenik, ha az `LastSync` visszatartásra kerül:

```
Not updating LastSync for account Example: 0 failed emails, 2 folders that could not be synced at all
```

### Elavult mappák, nem pedig megsérült mappák {#folders-that-are-gone-as-opposed-to-broken}

A mappa, amelyet a szerver felsorol, majd megtagad a megnyitását, nem feltétlenül jelent hibát. A leggyakoribb ok egyáltalán nem hiba: az RFC 3501 tiltja a szerver számára, hogy törölje a nevet az előfizetési listáról, amikor a mögötte lévő postafiók törlődik, így egy olyan mappa, amelyhez valaki valaha előfizetett egy IMAP kliensben, évek később is `LSUB` által jelentkezik. A mappák felfedezése az `LIST` és az `LSUB` egyesítését jelenti, így ezek a nevek eljutnak a szinkronizáláshoz, majd az `EXAMINE` `NO ... doesn't exist` választ ad.

Ez egy válasz, nem hiba. Nincs mit újra megpróbálni, és nincs mit visszahozni, ezért külön számolják, és **nem** tartja vissza az `LastSync`-et:

```
Sync completed for account: Example. New: 120, Failed: 0, ..., Failed folders: 0, Missing folders: 16
```

Ha hibaként számolnánk, az véglegesen megállítaná a fiókot, mivel egy olyan mappa, amely nem létezik, soha nem fog újra létrejönni. Ez pontosan az volt, ami egy 16 elavult előfizetéssel rendelkező postafióknál történt: a fiók megállt az `LastSync` haladásában, és nem tudott önmagától helyreállni.

Minden más hiba marad, és továbbra is tartja vissza a fiókot — jogosultság hiánya, megszakadt kapcsolat, korlátozás (throttling), szerverhiba. Ezek a következő futtatás során sikeresek lehetnek.

Az `Missing folders: N` érdemes megcélolni, még ha ártalmatlan is: azt jelenti, hogy a postafiók olyan mappákra vonatkozó előfizetéseket tartalmaz, amelyek már nem léteznek. Ezek törlése `UNSUBSCRIBE` minden egyes név esetén elvégezhető bármilyen IMAP klienssel, a szinkronizálás pedig szándékosan **nem** teszi meg — az archiváló nem módosíthatja azt a postafiókot, amelyet olvas.

Csak IMAP esetén. A Microsoft Graph az API-n keresztül sorolja fel a mappákat, ahol a törölt mappa egyszerűen nem kerül visszaküldésre, így itt nem fordulhat elő ilyen helyzet.

Mindkét szolgáltatónál vonatkozik: IMAP és M365 (Graph).

## 🗓️ Hogyan kerülnek ütemezésre {#how-accounts-are-scheduled}

Egy háttérfolyamat (tick) percenként egyszer fut le. Betölti a engedélyezett fiókokat, kiszámolja, melyek esedésesek, majd annyiukat indít el, amennyi szabad szinkronizációs hely áll rendelkezésre: összesen `MailSync:MaxConcurrentSyncs` darabot.
Ez **nem** vár a megindított szinkronizálások befejezdésére. Minden, ami nem fér bele, a következő ciklusra kerül, amely újból, sıra a kezdetektől dönt.

Minden fiók következő futásának időpontját akkor határozza meg, amikor az aktuális szinkronizálás **befejeződik**, attól a pillanattól számítva pedig az intervalluma addik.
Egy fiók, amelynek szinkronizálása tovább tart, mint az intervalluma, ezért azonnal újra esedékes, amint befejeződött, de soha nem fut egyszerre kétszer: a már futó fiókot egyszerűen kihagyja, nem teszi sorba (queue).

Ha több esedékes fiók van, mint amennyi szabad hely, a **leginkább elmaradt kerül előre**. Egyenlőség esetén az account id alapján dönten, így a felhalmozódott feladatok (backlog) reproduzierhető módon kezelhetők.

A befejeződő szinkron azonnal felébreszti az ütemezőt, így a ciklus nem tölti ki a percét pihenéssel, ha már felszabadult egy hely: a felhalmozódott feladatok egymás után futnak, még `MaxConcurrentSyncs: 1` esetén is, pontosan úgy, ahogy a régi batch loop tette, míg a perc továbbra is csak a két fióklista-ellenőrzés közötti legnagyobb szünetet jelenti.

Több szabad hely esetén érdemes lehet beállítani a `MailSync:TimeoutMinutes` értéket, amely alapértelmezés szerint `0` (nincs timeout). Egy szinkron addig foglalja el a helyét, amíg fut, így egyetlen fiók, amely végleg megállt a folyamatban, véglegesen csökkenti a többi fiók számára elérhető helyeket. Egy timeout leállítja az ilyen futást úgy, hogy megőrzi a checkpointjeit, a hely pedig a következő ciklusnál újra szabad lesz.

> ℹ️ Ezt korábban az úgy történt, hogy a ciklus összegyűjtötte minden esedékes fiókot, és várt az összes befejeződésére, mielőtt újra ránézné a listára. Így egyetlen nagy postafiók addig tartotta vissza minden más fiókot, amíg az futott: a helyek felszabadultak, de semmit nem értékelték újra, amíg az utolsó is vissza nem tért; egy `MaxConcurrentSyncs: 10` és egy hat órás postafiókkal rendelkező telepítés tehát gyakorlatilag hat óránkénti intervallummal szinkronizált mindent. A gyorsan befejeződő fiókok most már a saját intervallumukhoz igazodnak, függetlenül attól, hogy mi más fut éppen.

Leálláskor a szolgáltatás akár 30 másodpercig is vár a folyamatban lévő szinkronizálásokra, ahelyett, hogy egy nyitott IMAP session alatt döntené le a folyamatot. Ezek nem kerülnek leállításra; a szinkron korai leállításához tekintse meg a [Stopping a Sync Early](#-stopping-a-sync-early) részt.

## ⏹️ Szinkronizáció korai leállítása {#stopping-a-sync-early}

Egy futó szinkronizáció pontosan két okból áll meg, mielőtt minden mappát végigellenőrizne: vagy valaki lemondja a feladatot a **Jobs** oldalon, vagy a fiók `MailSync:TimeoutMinutes` időtartama lejár. Mindkét esetben három ponton ellenőrzést végeznek: minden mappa előtt, minden batch előtt, valamint minden egyes üzenet előtt, így egyiknek sem kell várnia egy nagy mappa befejeződésére.

A timeout **kizárólag a tervezett szinkronizációkra** vonatkozik. A felületről elindított szinkronizáció, a "Sync now" művelet vagy a teljes újraszinkronizálás timeout nélkül fut, így egy hosszú manuális szinkronizáció sosem szakad meg idő előtt.

A kettő eltérően fejezi be a feladatot, és ez a különbség fontos:

| | Job status | `LastSync` | Checkpoints | Retention passes |
|---|---|---|---|---|
| Cancelled from the UI | `Failed`, "Job was cancelled" üzenettel | nem halad elő | megmarad | kihagyódik |
| Sync timeout elapsed | `Timed Out` | nem halad elő | megmarad | kihagyódik |

A timeout egy **szünet, nem pedig hiba**. A szinkronizáció ott áll meg, ahol volt, megőrzi az archivált adatokat, `LastSync`-et érintetlenül hagy, és kihagyja a szerveroldali és helyi retention passokat, mert ezek futtatása ellentétes lenne a futási idő korlátozásának céljával. A következő tervezett futás a checkpointtől folytatja.

### Checkpoints {#checkpoints}

A haladás fiók és mappa szinten kerül rögzítésre az `mail_archiver.SyncCheckpoints`-ben: az adott mappában utoljára archivált üzenet UID-je, az adott pillanat mappán UIDVALIDITY értékével együtt. Minden telepítés írja őket; korábban `BandwidthTracking:Enabled`-hoz voltak kötve, ami azt jelentette, hogy egy megszakadt szinkronizáció csak ott tudott folytatódni, ahol az érintetlen funkció éppen aktív volt. A checkpointeket azonnal törlik, amint egy fiók sikeresen befejeződik.

Egy újraindított mappa **pontosan ugyanazt a keresést** futtatja, amelyet checkpoint nélkül is futtatott volna. Csak a vízszintnél vagy alatti UID-k kerülnek ki a találatok közül, így a keresési ablak sosem mozdul el, és egyetlen üzenet sem eshet ki belőle.

A vízszint nem halad tovább, amint egy üzenet hibázik a mappában. Az üzeneteket növekvő UID sorrendben járjuk be, így egy hibás UID feletti vízszint azt mondaná a következő futásnak, hogy a hibás üzenet már archiválva van, és soha nem próbálná újra, ami éppen azért létezik a visszatartott `LastSync`, hogy ezt kényszerítse. Ezért a hiba feletti minden adatot újra elolvasásra kerül a következő alkalommal; ez újraolvasást igényel, amit a duplikációellenőrzés elnyel.

A checkpointet figyelmen kívül hagyjuk, és a mappát teljes egészében beolvasszuk, ha nem bizonyítható, hogy alkalmazható: nincs rögzített UID, nincs rögzített UIDVALIDITY, vagy olyan UIDVALIDITY van, amely már nem egyezik a mappával. Az utóbbi eset azt jelenti, hogy a szerver átalakította a postafiókot, így a tárolt UID egy másik üzenetre utal. A mappa újraolvasása időt vesz igénybe, de ezt elnyeli a duplikációellenőrzés; ha kihagynánk, üzenetek vesznének el csendben, ezért minden bizonytalan esetet teljes egészében olvasunk be.

A Graph API szolgáltató nem ír UID checkpointeket, mert a Graph API-nak nincs megfelelője az IMAP UID-eknek. Egy timeout vagy a sávszélesség korlátozása miatt lelassult M365 szinkronizáció csak annyiban "folytatódik", hogy a `LastSync` nem halad elő, így a következő futás újra elolvassa az egész ablakot, a duplikációellenőrzés pedig elnyeli az átfedést.

> ℹ️ Ezt megelőzően a checkpoint az utolsó archivált üzenet **Date header** értékét tárolta, és azt adta át a mappa keresésének, amire a szerver az INTERNALDATE választ ad, ami egy másik óratempó, és migrált leveleknél akár évekkel eltérhet, miközben az üzeneteket UID sorrendben, nem pedig dátum sorrendben dolgozzák fel. Mindkét eltérés eltolthatná a keresési ablakot az olyan leveleken, amelyek sosem voltak archiválva. Ugyanezt az utat használják, amikor a szinkronizáció a sávszélesség korláta miatt szünetel, így ez a változás a folytatást is javítja.

### Nagy postafiókok és a timeout {#large-mailboxes-and-the-timeout}

Egy 150 000 üzenetes postafiók első teljes szinkronizációja órákig tart, és egy ennél rövidebb timeout minden alkalommal leállítaná azt. A checkpointtől folytatja, nem pedig a kezdőpontból, de a fiók nem ér el befejezett állapotot, ezért nem halad elő `LastSync`-ben, amíg egy futás nem megy végig az egészen. Ellenőrizze értékét a postafiókjaiban, és állítsa be `0` értékre, ha inkább egyáltalán ne legyen timeout.

---

## 👀 A szinkronizálás megfigyelése {#observing-the-sync}

### A fiókoldal megválaszolja a kérdést: "mit csinált az utolsó futás" {#the-account-page-answers-what-did-the-last-run-do}

Minden e-mail fiók egy **Last Sync Run** kártyát tartalmaz, amely a legutóbb befejezdett futást mutatja: mikor ért véget, mennyi ideig tartott, hány üzenetet dolgozott fel és hány volt új. Ez az adat túlél a 24 órás feladatmegtartási időn, így egy olyan postafiók, amely egész nap nyugodt volt, még mindig kap választ — csak egy újraindítás törli azt, és a kártya ezt jelzi, ahelyett, hogy azt állítaná, hogy minden rendben van a fiókkal.

Ha valami hiba történt, a kártya felsorolja azt, csoportosítva és típusonként összesítve:

- **Folders that could not be read** — a mappa egységként elbukott. Ez visszatartja a `LastSync`-at.
- **Folders the server does not have** — a felfedezés során jelentett, a megnyitáskor megtagadt. Általában törölt mappák maradvány előfizetései; ez nem tartja vissza a `LastSync`-et. Lásd: [Folders that are gone](#folders-that-are-gone-as-opposed-to-broken).
- **Messages that could not be archived** — mappával, tárgycímmel, UID-vel és a szerver saját megfogalmazásával.

Minden csoportot `MailSync:MaxIssuesPerKind` korlátoz, és a nem elférő elemeket "és N további" formátumban jelzi, így egyetlen típus áradata nem temeti el a többi hibát. Ha a `LastSync` visszatartásra került, azt a kártya egyetlen mondatban is megemlíti, mivel ez az a kérdés, amit egy elavult időbélyegző valójában felvet.

A fiókklista jelzi azokat a fiókokat, amelyek utolsó futása problémákat jelentett, az időbélyegző mellett. Szándékosan csak ezeket: minden sor mellett egy jelzés zajt okozna, és megsemmisítené a jelző célját.

- **Account Details page**: Megmutatja a jelenlegi `LastSync` időbélyegzőt és az aktív szinkronizálási feladatot (mappa, feldolgozott szám, új szám, elbukott szám). A **Full Resync** gomb itt található.
- **Logs**: A szinkronizálás haladása a `Information` szinten kerül naplózásra. Dockerben:
  ```bash
  docker compose logs -f mailarchive-app | grep -i sync
  ```
  Lásd a [Docker Compose Logs Guide](DockerComposeLogs.md) dokumentációt a naplózás szűrésével kapcsolatos tippekért.
- **Rate limiting**: Ha a szinkronizálás a sávszélesség-korlátozás miatt szünetel, a fiók "Rate-Limited" állapotot mutat, és az időablak lejárta után automatikusan folytatja. Lásd a [Rate Limit Handling](RateLimitHandling.md) részt.
- **Timeouts**: Egy `MailSync:TimeoutMinutes` által leállított szinkronizálás "Timed Out" állapotot mutat, és a következő futáskor a megállóhelyétől (checkpoint) folytatja. Lásd a [Stopping a Sync Early](#-stopping-a-sync-early) részt.

---
