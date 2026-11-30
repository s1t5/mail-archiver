# 🔄 Mail Synchronization (Quick vs. Full Sync) {#mail-synchronization-quick-vs-full-sync}

[← Back to Documentation Index](index.md)

## 📋 Overview {#overview}

A Mail Archiver minden engedélyezett postafiókot automatikusan, háttérben szinkronizál a `MailSyncBackgroundService` segítségével. A szolgáltatás futtat egy rövid lekérdezési ciklust (60 s minden egyes), meghatározza, melyik fiókok esedzesek, majd szinkronizálja azokat – egyetlen cikluson belül akár `MailSync:MaxConcurrentSyncs` fiókot párhuzamosan – mielőtt minden egyes fiókot a saját szinkronization-intervallumuk szerint újra ütemezne. Az intervallumok globálisan, a `appsettings.json` segítségével konfigurálhatók, és fiók szinten is felülírhatók a Create/Edit oldalon.

Két különféle szinkronizációs mód létezik:

| Mode | Triggered by | Scope |
|------|--------------|-------|
| **Quick Sync** (incremental) | Minden szinkron ciklus (fiókonkénti intervallum) | Csak az utolsó sikeres szinkron óta megjelent/megváltozott üzenetek |
| **Full Sync** (resync) | Új fiók, manuális gomb, `AlwaysForceFullSync`, vagy fiók alatti / globális Full Sync intervallum | Minden üzenet minden nem kizárt mappában |

Mindkét módot biztonságosan futtathat ismétلve – a Mail Archiver felismeri a duplikált elemeket, és kihagyja azokat az üzeneteket, amelyek már archiválva vannak. Egy üzenet akkor számít duplikáltnak, ha a `MessageId` már az archívumban található, a tárgy (subject) és a küldés dátuma pedig egy napon belül megegyezik; ha bármelyik dátum ismeretlen, csak a tárgyat hasonlítja össze. A M365 szinkron és az EML/MBOX import esetén egy üzenet akkor is duplikáltnak számít, ha a feladó, a címzettek, a tárgy és a küldés időpontja két másodpercen belül megegyezik, ami lehetővé teszi, hogy ugyanaz az üzenet, amely mástól, eltérő `MessageId` azonosítóval érkezik, ne szinkronizálódjon újra.

Az egy napos ablak szándékos, mivel a régebbi sorok időzóna-eltéréssel tárolhatók. A hátránya az, hogy egy feladó, aki egy változatlan tárgyhoz ugyanazt a `MessageId` azonosítót használja **gyakrabban, mint naponta egyszer** (például néhány óránként küldött emlékeztetőt), még mindig tévesen duplikáltnak olvasható: az utóbbi üzenet ilyenkor kihagyódik az archiválásból, és ha a delete-after-archiving be van kapcsolva, a szerverről törlődik anélkül, hogy valaha is archiválva lett volna. A teljes egy napnél vagy annál nagyobb különbséggel küldött üzenetek mindig külön archiválódnak.

---

## 🔁 A szinkronizálási ciklus áttekintése {#the-sync-cycle-at-a-glance}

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

A végső döntés az, amelyik számít. `LastSync` csak akkor halad tovább, ha a futás
sikeresen lezárult **és** nem volt benne elromlott üzenet, **és** nem volt benne elromlott mappa. Ezért egy
olvashatatlan mappával rendelkező postafiók folyamatosan ugyanazt az időintervallumot próbálja újraolvasni,
amiatt, hogy ne ugorjon át csendben — és ezért egy korán lezárt futás (timeout, cancel, rate
limit) egy újraolvasást igényel, ahelyett, hogy leveleket veszítene.

---

## ⚡ Gyors szinkronizálás (Inkrementális szinkronizálás) {#quick-sync-incremental-sync}

A Quick sync a normál működési mód, amely a beállított intervallumban fut automatikusan. A globális alapértelmezett érték `MailSync:IntervalMinutes` perc (alapértelmezett 15); minden egyes fiók felülírhatja ezt a saját `SyncIntervalMinutes` értékével, amelyet a Create/Edit oldalon lehet beállítani (hagyja üresen a globális alapértelmezett érték használatához).

### Hogyan működik {#how-it-works}

1. Minden engedélyezett fiók esetében (kivéve a `IMPORT` szolgáltatóval rendelkező fiókokat) a szolgáltatás beolvassa a fiók `LastSync` időbélyegét.
2. A dátumszűrőt a következőkből építik fel: `LastSync`:
   - **IMAP**: `SearchQuery.DeliveredAfter(LastSync − 12 hours)`
   - **M365 (Graph)**: `receivedDateTime ge (LastSync − 12 hours)`
3. A 12 órás átfedés szándékos. Ez azoknak az üzeneteknek a felfedezését szolgálja, amelyeket a szolgáltató az előző szinkronizálás elindítása után továbbított, de valamivel régebbi szerver-időbélyeggel, valamint tolerálja az apró időeltéréseket a levelezőserver és a Mail Archiver host között. A duplikációkat a duplikáció-ellenőrzés szűri ki, így az átfedés sosem hoz létre duplikált bejegyzéseket.
4. Minden nem kizárt mappánál a szűrt üzenetlistát csoportokban (batches) lekérik és archiválják. A már meglévő üzeneteket kihagyják.
5. **Sikeres befeźdés** esetén (nincs elhasadt üzenet, nincs egész mappában elhibásodott folyamat, nem érinték a rate-limit), a `LastSync` értéket `DateTime.UtcNow`-ra állítják, és a következő ciklus onnan indul.
6. Ha **bármely üzenet feldolgozása elhibásodott**, vagy **egyáltalán nem szinkronizálható volt bármely mappa** (lásd: [Folders That Fail as a Whole](#-folders-that-fail-as-a-whole)), a `LastSync` értéket **nem** frissítik, így a következő ciklus újra megpróbálja ugyanazt az időintervallumot.
7. Ha a fiók **rate-limit** korlátozásba került (lásd: [Rate Limit Handling](RateLimitHandling.md)), a `LastSync` értéket is érintetlenül hagyják, és a szinkronizálás mappánkénti ellenőrzőpontról (checkpoint) folytatódik, amint a napi kvóta újraáll.

### Mikor látja {#when-you-see-it}

- Automatikusan, néhány percenként, minden engedélyezett fiók esetében.
- Egy új fiók első szinkronizálása befejeződését követően (az első ciklus Full Sync, lásd alább).
- Felhasználói művelet nem szükséges.

## 🗄️ Teljes szinkronizáció (Resync) {#full-sync-resync}

A Teljes szinkronizáció (Full Sync) figyelmen kívül hagyja a dátumszűrőt, és a szerverről **minden** üzenetet letölt minden, nem kizárított mappából, regardless of age.

### Mi váltja ki a Teljes szinkronizációt {#what-triggers-a-full-sync}

A Teljes szinkronizáció akkor indul el, ha egy fiók `LastSync` értéke a Unix epoch (`1970-01-01T00:00:00Z`) időpontra van állítva. Ez négy helyzetben fordul elő:

1. **Új fiók** – Minden újonnan létreolt IMAP vagy M365 fiók `LastSync = 1970-01-01` értékkel indul. Így az adott fiók első ütemezett szinkronizációs ciklusa automatikusan Teljes szinkronizáció lesz, amely elvégzi az első archiválás-importálást.
2. **Manuális "Full Resync" gomb** – Az *Account Details* oldalon a **Full Resync** gomb (`MailAccounts/Resync`) visszaállítja a `LastSync` értéket az epoch időpontra, és azonnal elindítja a szinkronizációt a kérés foregroundjában.
3. **`MailSync:AlwaysForceFullSync = true`** – Ha ez a konfigurációs flag engedélyezve van, a háttérszolgáltatás **minden egyes szinkronizációs ciklus elején minden engedélyezett fiókhoz** visszaállítja a `LastSync` értéket az epoch időpontra. Ez gyakorlatilag minden ciklust Teljes szinkronizációvá alakít. Ez kizárólag hibaelégítés (troubleshooting) célból szolgál, és a probléma megoldása után vissza kell kapcsolni, mivel drasztikusan megnöveli a levél szerver és a Mail Archiver példány terhelését.
4. **Fiókonkénti vagy globális Teljes szinkronizációs intervallum** – Ha egy fiókhoz `FullSyncIntervalHours` érték van beállítva (Create/Edit oldal), vagy a globális alapértelmezett `MailSync:FullSyncIntervalHours` a `appsettings.json` helyen van konfigurálva, a háttérszolgáltatás automatikusan elindít egy Teljes szinkronizációt, miután az intervallum eltelt az облі fiók utolsó teljes szinkronizációjától (`LastFullSync`). A fiókonkénti érték elsőbbséget élvez; ha egyik sem van beállítva, nincs automatikus teljes szinkronizáció, és csak a manuális resync gomb (és a fentebb említett `AlwaysForceFullSync`) marad meg. Miután a teljes szinkronizáció befejeződött, a `LastFullSync` értéket frissítik `DateTime.UtcNow` értékre, így a következő teljes szinkronizáció abbtól az időponttól kerül ütemezésre.

### Viselkedés a Teljes szinkronizáció során {#behavior-during-a-full-sync}

- Nincs `DeliveredAfter` / `receivedDateTime ge …` szűrő alkalmazva. A szervert arra kérik, hogy minden mappában található üzenetet visszaadjon.
- Ha a szerver kevesebb eredményt ad vissza, mint amennyit a mappa valójában tartalmaz (néhány IMAP szerver korlátozza a `SEARCH` eredményeket), a Mail Archiver felismeri a különbséget, és a sorrend szám alapján történő összes `UniqueId` lekérésére vált (fallback), így semmilyen üzenet nem esik ki csendben.
- Azok az üzenetek, amelyek már az archivban vannak, duplikáteként kerülnek felismerésre és kihagyásra – a meglévő archivált másolatot **nem** írja felül. Ha a duplikát egy korábban megadott mappánál más mappanév alatt található meg, a tárolt `FolderName` mező frissül, hogy tükrözzön a jelenlegi helyet.
- Nagраmból, nagyon nagy lomniczek esetén a Teljes szinkronizáció több óráig vagy akár napokig is eltarthat. Ha a sávszélesség-követés engedélyezve van, a szinkronizáció rendesen megáll a napi keretnél, és a következő napon a mappánkénti ellenőrzőpontokról (checkpoint) folytatódik (lásd: [Rate Limit Handling](RateLimitHandling.md)).
- A `LastSync` csak akkor frissül `DateTime.UtcNow` értékre, ha a Teljes szinkronizáció sikeresen lezárult hibás üzenetek és hibás mappák nélkül, pontosan úgy, mint egy Quick Sync.

### Mikor használjunk manuális Teljes szinkronizációt {#when-to-use-a-manual-full-sync}

Használja a **Full Resync** gombot, ha:

- Megváltoztatta a fiók **kizárt mappák** (excluded folders) listáját, és meg akarja erősíteni, hogy az archiv megfelel a jelenlegi választásoknak.
- Gyanúja van arra, hogy üzenetek hiányoznak az archivból (például szervermigráció, szolgáltatókimarás vagy időeltérés esetén).
- Más backendre migrálta a lomniczeket, és ellenőrizni akarja a teljesítettséget.
- Újra fel szeretné ismerni azokat az üzeneteket, amelyeket a szerveren mappák között mozgatottak.
- A korábban a Mail Archiver számára láthatatlan mappák újra láthatóvá váltak – például az Outlook.com mappák, amelyeket harmadik féltől származó klienseken keresztül hoztak létre, és amelyek az IMAP mappa-listázásból szűnték ki, amíg át nem neveztek őket a webes felületen keresztül (lásd: [Personal Microsoft Account Setup → Troubleshooting](MSA_Outlook_Setup.md#-troubleshooting)). Teljes szinkronizáció szükséges, mert egy Quick Sync nem tölti vissza a mappák korábbi üzeneteit.

**NE** használja a Teljes szinkronizációt:

- Á regular operationként – felesleges terhelést okoz a szolgáltatónak és a Mail Archiver példányának.
- Üzenet-testek vagy metaadatok "frissítésére" – a duplikákat kihagyja, így a meglévő archivált másolatokat a Teljes szinkronizáció nem frissíti. Ahhoz, hogy egy archivált üzenetet lecseréljen, először törölnie kell azt az archivból, majd futtatnia kell egy (Quick vagy Full) szinkronizációt.
- Permanent módon a `AlwaysForceFullSync=true` segítségével – hagyja ezt kikapcsolva a terméküzemben (production). Ez egy diagnosztikai kapcsoló, nem pedig működési mód.

## 🆚 Gyors szinkronizálás vs. Teljes szinkronizálás áttekintése {#quick-sync-vs-full-sync-at-a-glance}

| Aspekt | Gyors szinkronizálás | Teljes szinkronizálás |
|--------|-----------|-----------|
| Dátum szűrő | `LastSync − 12 h`-tól mostanáig | Nincs (összes üzenet) |
| Tipikus volumen | Néhány új üzenet | Egész postafiók |
| Időtartam | Másodpercek | Percek | Egész postafiók | Minuten | Napok (a postafiók méretétől és a szolgáltató korlátaiattól függően) |
| Sávszélesség igény | Alacsony | Magas |
| `LastSync` frissítve sikeres esetben | Igen | Igen |
| `LastSync` frissítve hiba / sebességkorlátozás esetén | Nem (próbálkozik a következő ciklusban) | Nem (folytatja a naplóképtől/checkpointtől) |
| Duplikáció kezelése | Már archivált üzenetek kihagyása | Már archivált üzenetek kihagyása |
| Indító | Időzítő (számlónkénti intervallum) | Új fiók, manuális gomb, `AlwaysForceFullSync`, vagy Teljes szinkronizálás intervallum |
| Ajánlott | Napi működéshez | Első importáláshoz és alkalmi ellenőrzéshez |

## ⚙️ Konfiguráció {#configuration}

A szinkronizálási viselkedést a `appsettings.json` `MailSync` szekciója szabályozza (vagy a Dockerben a `MailSync__*` környezeti változók). A teljes paraméterlistáért lásd a [Setup.md](Setup.md) dokumentációt.

| Beállítás | Alapértelmezett | Leírás |
|---------|---------|-------------|
| `MailSync:IntervalMinutes` | `15` | Globális alapértelmezett az accountonkénti szinkronizálási intervallumhoz, perces egységben. Minden account felülbírálhatja ezt a Létrehozás/Szerkesztés oldalon (hagyja üresen a fenti alapértelmezett használatához). |
| `MailSync:FullSyncIntervalHours` | _unset_ | Opcionális globális alapértelmezett az automatikus teljes újraszinkronizálásokhoz, órában kifejezve. Ha nincs beállítva (az alapértelmezett), nem fut automatikus teljes szinkronization, hacsak nincs accountonkénti `FullSyncIntervalHours` érték megadva. Az accountonkénti értékek felülbírálják ezt. |
| `MailSync:TimeoutMinutes` | `0` (nincs) | Accountonkénti szinkronizálási timeout. Egy olyan szinkron, amely tovább fut, mint amennyi megengedett, a következő üzenet határonál megáll, és a következő futtatáskor folytatja. A `0` (az alapértelmezett, vagy bármilyen nem pozitív érték) azt jelenti, hogy nincs timeout. Lásd: [Stopping a Sync Early](#-stopping-a-sync-early). |
| `MailSync:ConnectionTimeoutSeconds` | `300` | IMAP kapcsolat timeout. |
| `MailSync:CommandTimeoutSeconds` | `600` | IMAP parancs timeout. |
| `MailSync:AlwaysForceFullSync` | `false` | Ha `true`, minden ciklus Teljes Szinkronization minden account számára. **Csak diagnosztikához – ne hagyja bekapcsolva produkcióban.** |
| `MailSync:IgnoreSelfSignedCert` | `false` | Önmagában aláírt TLS tanúsítványok (nem megbízható root, hiányos lánc) és hostname eltérések elfogadása az IMAP kapcsolatoknál — pl. Proton Bridge, amelynek a tanúsítványa a `127.0.0.1` címre szól. Az egyéb láncproblémákat, például az lejárt tanúsítványokat, továbbra is elutasítjuk. |
| `MailSync:MaxConcurrentSyncs` | `1` | Hány account szinkron futhat egyszerre. A slotokat akkor töltik újra, amikor felszabadulnak, lásd: [How accounts are scheduled](#-how-accounts-are-scheduled). A `1` sorrendben tartja a szinkronokat; növelve párhuzamosíthatja őket — ügyeljen a szolgáltató sebességkorlátaira és a helyi erőforrás-használatra. |
| `MailSync:InterAccountDelaySeconds` | `0` | Opcionális, másodpercekben megadott késleltetés (stagger delay), amely minden account szinkron feladat végén alkalmazandó. Hasznos a hirtelen tömeges indítások elkerülésére, amikor `MaxConcurrentSyncs > 1`. A `0` kikapcsolja. |
| `MailSync:MaxIssuesPerKind` | `20` | Hány darab mindenféle probléma maradjon meg a szinkron feladatnak az account oldalon — a sikertelen mappák, a hiányzó mappák és a sikertelen üzenetek külön költségvetésűek. Minden, ami ezen túl van, csak számolva kerül megjegyzésre, nem tárolódik. A `0` kikapcsolja a részletezést, és csak a számlálókat hagyja meg. |
| `MailSync:GlobalExcludedFolders` | _empty_ | Minden account számára a szinkronizationból kizárt mappák, kiegészítve az egyes accountok saját listájához. Lásd: [Excluded Folders](#-excluded-folders) lentebb. |
| `MailSync:ExcludeSubfolders` | `false` | Azt jelzi, hogy egy kizárási bejegyzés a megnevezett mappa alatti mappákat is lefedi-e mindkét listában. Lásd: [Excluded Folders](#-excluded-folders) lentebb. |

> 💡 Mind a normál szinkronizálási intervallum, mind a teljes szinkronizálási intervallum felülírható accountonként a **Create/Edit Mail Account** oldalon. Hagyja üresen az accountonkénti mezőket a fenti globális alapértelmezettekhez való visszatéréshez. Ha egy accountot teljesen ki szeretne távolítani a schedulerből, tiltsálya le (kapcsolja ki az *Enabled* kapcsolót az Account Details oldalon).

---

## 🚫 Kizárt mappák {#excluded-folders}

A mappák két helyről is kizárhatók a szinkronizálásból, és a két lista **aditív**: egy mappát akkor hagy ki, ha az **egyik** listában szerepel. egyik lista sem tudja visszahozni azt, amit a másik kizárta, így bármelyik listában egy új bejegyzés hozzáadása csak tovább csökkentheti a szinkronizált mappák számát.

| Forrás | Hatókör | Hol |
|--------|-------|-------|
| Fiók kizárási lista | Egyetlen fiók | *Create/Edit Mail Account* oldal |
| `MailSync:GlobalExcludedFolders` | A telepítés minden fiókja | `appsettings.json` vagy `MailSync__GlobalExcludedFolders__<n>` |

A globális lista **alapértelmezés szerint üres**, így egy olyan telepítés, amely sosem konfigurálja azt, pontosan úgy viselkedik, mint korábban. Ez azért létezik, hogy ha sok postafiókot ugyanazon a szerveren importálnak, ne kelljen minden egyes fiókhoz azonos kizárási listát fenntartani.

Mindkét lista ugyanazokat aosonozatási szabályokat használ, így nem térhetnek el egymástól:

1. pontos egyezés a mappa teljes útvonalával (`INBOX/Drafts`);
2. pontos egyezés a mappa saját nevével (`Drafts`), ami akkor is felismeri a rövid nevet megadott bejegyzést, ha a szerver prefixált útvonalat jelent;
3. útvonal-suffix egyezés, amely kiszűri a különbsz型okat (a `Drafts` a `INBOX.Drafts` és `INBOX/Drafts` esetét is lefedi) és a szerver-prefixelt neveket, mint például az `[Provider]/Drafts`;
4. minden, ami egy bejegyzés által megnevezett mappa alatt található, így a `Archive` a `Archive/Team` és `INBOX.Archive.Team` esetét is le fede, amennyiben a `MailSync:ExcludeSubfolders` be van kapcsolva (ez alapértelmezés szerint ki van, így megfelel a lehetőség megjelenése előtti viselkedésnek). Állítsát felt a `true` értékre, hogy egy postafiók-fát a gyökér megnevezése helyett ne minden egyes mappát külön megnevezve zárjon ki; az alapértelmezett beállításnál egy bejegyzés csak azt a mappát fedezi le, amelyet megnevez.

Minden összehasonlitás tördelem független. A teljes útvonal suffix szabály az útvonal-elosztóhoz kötődik, így az `Archive` nem viszi magával az `ArchiveWeek` nevű mappát. A névösszehasonlítás nem ilyen módon kötődik: egy rövid bejegyzés minden olyan mappát is lefed, amelynek neve **végződik** azzal, így az `Archive` magával viszi az `OldArchive` nevű mappát is. Ha a hasonló nevű mappák közül pontosan egyat szeretne kizárni, adja meg annak teljes útvonalát.

A 4. szabály úgy kötődik az elosztóhoz, ahogy az 3. szabály, így egész mappákat fed le, és soha nem egy név részét: az `Archive` lefedelezi az `Archive/Team`-et, míg egy `Team Archive Review` nevű posta mappája megmarad a szinkronizálásban. A lelő mappák összehasonlítása csak az útvonal alapján történik, így a nem kötött névösszehasonlítás nem terjed át a mappa gyermekelemeire. Egy `.` bárhol megjelenik, elosztónak számít, ami azt jelenti, hogy egy `/` elosztóval különбöztetett szerveren egy, szó szerint `Archive.ics` nevű felső szintű mappa úgy jelenik meg, mintha az az `Archive` alatt lenne.

**Alapértelmezés szerint semmilyen mappanév nem kerül kizárásra.** Az, hogy mely nevek érdemesek a listába kerülni, teljesen a szervertől és annak nyelvétől függ — egy postafiók-fa, amely tartalmaz kalendár-, kontaktus-, feladat- és jegyzettel ellátott mappákat is, gyakori ok az erre a funkcióra, de a Mail Archiver nem feltételezi ezt. Tekintse meg a [Setup.md](Setup.md) dokumentációt a konfigurációs példáért.

Bármelyik lista megváltoztatása nem távolít el semmit, ami már archiválva volt. Utána futtason le egy [Full Sync](#-full-sync-resync) folyamatot, ha ellenőrizni szeretné, hogy az archiválás megfelel-e a jelenlegi kiválasztásnak.

A kizárás minden olyan helyen alkalmazható, ahol a mappalista léptethető keresztül, nemcsak az archiválásnál: egy kizárt mappát a szerver oldali törlési folyamat is kihagy (lásd alább), így egy bejegyzés a szerveren is megvédi a mappát.

## 🗑️ Szerveroldali törlés a szinkronizálás során {#server-side-deletion-during-sync}

Ha egy fiókban `DeleteAfterDays` van beállítva (> 0), a Mail Archiver minden szinkronizálás után törli a **levél szervérről** a beállított küszöbértéknél idősebb üzeneteket:

- **IMAP**: `SearchQuery.SentBefore(now − DeleteAfterDays)` mappánként, majd expunge.
- **M365 (Graph)**: `receivedDateTime lt (now − DeleteAfterDays)` mappánként, majd delete.

A Mail Archiverben tárolt archivált példányokat ez **nem** érinti – csak a szerveroldali postafalakot csökkenti le. Az egyik kizárási listán ([Excluded Folders](#-excluded-folders)) szereplő mappákat ez a törlési folyamat kihagyja, azok a szerveren érintetlen maradnak. Lásd a [Retention Policies](RetentionPolicies.md) részt a helyi megőrzési szabályokról, amelyek azt szabályozzák, hogy az archivált példányokat meddig kell megőrizni.

---

## 🛟 Azok üzenetek visszaverése, amelyeket a szerver hiányosnak jelöl {#recovering-messages-the-server-reports-as-missing}

Néhány szerver elutasít egy üzenetet a normál UID fetch során, de mégis használható MIME dokumentumot ad vissza egy egyszerű `BODY[]` fetch esetén. Ezt régebbi, on-premises Exchange szervereken tapasztaltuk, ahol a fetch a következő hibával sikertelenül lezárul:

```
MailKit.MessageNotFoundException: The IMAP server did not return the requested message.
```

Egy ilyen mechanizmus nélküli rendszerben az üzenet elhibázott e-mailnek számít, és mivel a `LastSync` nem halad előre, amíg egy fiók hibákat jelez, a fiók minden futtatáskor ugyanazokat az üzeneteket olvassa újra, így soha nem tesz haladást.

**Amit a Mail Archiver tesz:** pontosan egy további fetch kísérletet tesz meg az adott UID esetében, és csak ezen a specifikus hibánál. Az autentikációs problémák, a kapcsolatvesztés, a korlátozás (throttling) és a parse hibák nem érintettek, a meglévő ideiglenes újrapróbálási (transient-retry) viselkedés pedig változatlan marad. A kísérlet olvasható: nincs üzenet, amely olvasottnak jelölődne, nincs jelző (flag), amely megváltozna, semmi sem kerül mozgatásra vagy törlésre. Csak akkor számít sikeresnek, ha a nyers adatok ténylegesen megérkeztek **és** MIME üzenetként ki voltak解析ítva — minden egyéb esetben az üzenet továbbra is elhibázott e-mailnek számít. A visszaverett üzenetek ezután a normál archiválási folyamaton mennek keresztül, beleértve a duplikáció ellenőrzést is, így egy ismételt teljes szinkronizálás nem archiválja őket kétszer.

**Szolgáltatói hibahelyesek:** amit a szerver visszaad, az gyakran nem az eredeti üzenet, hanem egy dokumentum, amelyet a szolgáltató generált helyette, például:

```
Subject: Retrieval using the IMAP4 protocol failed for the following message: 270198
From: Microsoft Exchange Server 2010

The server couldn't retrieve the following message: ...
```

Ezt pontosan úgy archiváljuk, ahogy megérkezett, és soha nem írjuk át a benne idézett feladó, tárgy vagy lemez (body) adatokat. A Mail Archiver nem képes visszaverni olyan tartalmat, amelyet maga a szolgáltató megtagad a MIME formátumba konvertálást; amit megőriz, az a legjobb reprezentáció, amelyet a szerver képes biztosítani, valamint az a tény, hogy egy helyőrző érkezett meg. Mindegyik esetet a `Warning` szinten rögzítjük fiók, mappa, UID és tárgy információkkal.

**Ha a tartalék (fallback) üres vissza**, az üzenet továbbra is elhibázott e-mail marad, pontosan úgy, mint korábban, és a kísérletet a `Warning` szinten rögzítjük a csendes átlépés helyett — egy nem lekérdezett üzenet soha nem tűnhet archiváltnak. Ha egy szerver állandóan így viselkedne, a dokumentált következő lépés az, hogy külön fetcheljük a `BODY.PEEK[HEADER]` és `BODY.PEEK[TEXT]` elemeket, majd gyűjtsük össze őket egyetlen MIME dokumentumká. Ez egy valóban más kérés, míg a jelenlegi tartalék ugyanaz a kérés, csak másképp olvasva. Ezt szándékosan nem implementáltuk: minden egyes üzenetnél egy második round trip költsége van, emellett egy új állapotot ("header megérkezett, szöveg nem") kellene definiálni, és eddig tapasztalt szervernél erre nincs szükség.

Mindkét szám szerepel a fiók befejezési logjában:

```
Sync completed for account: Example. New: 0, Failed: 0, Deleted: 0, Recovered: 25, Provider placeholders: 25, Failed folders: 0
```

A `Recovered` azokat az üzeneteket számolja, amelyeket a tartalék mentett meg; a `Provider placeholders` pedig azok részhalmazata, amelyek szolgáltató által generált hibadokumentumoknak bizonyultak. A `Failed: 0` mellettük jelzi a funkció lényegét — a fiók már nem áll meg a folyamatban.

## 📁 Összesen elromlott mappák {#folders-that-fail-as-a-whole}

Egyetlen üzenet is elromolhat, és egy mappa egészen is elromolhat — a szerver felsorolja, de a megnyitása vagy a keresése hibát okoz. Egyes szerverek `LIST`/`LSUB` keresztül hirdetnek mappákat, amelyek később `EXAMINE`-on `NO ... doesn't exist` választ adnak.

Ezeket külön számoljuk, egyet minden mappára:

```
Sync completed for account: Example. New: 120, Failed: 0, Deleted: 0, Recovered: 0, Provider placeholders: 0, Failed folders: 2
```

Az `Failed folders: 2` azt jelenti, hogy két mappa egyáltalán nem szinkronizálhatólt. Ez **nem** azt jelenti, hogy bármelyik konkrét üzenet elromlott — amikor egy mappát nem lehet megnyitni, semmi nem derül ki benne lévő üzenetekről, így semmilyen hibás üzenetszám nem lenne hiteles.

**Miért ez egy külön számláló.** A mappa szintű hibát korábban elromlott *üzenetként* rögzítették, annyi mint annyi üzenet volt eddig feldolgozva az adott mappában. Ezt a számot csak kitalálták, és felülíródtak vele a mappa valós, üzenetenkénti hibái. Így egy hozzáférhetetlen mappa több száz olyan elromlott üzenetet is jelenthet, amelyek valójában tökéletesen archiválva voltak.

**Hatás az `LastSync`-ra, változatlan.** Egy mappa, amely egészében elromlott, továbbra is megakadályozza az `LastSync` haladását, pontosan úgy, ahogy az akkor is tette, amikor elromlott üzenetként volt számlálva. Csak a jelentés változott meg, nem a viselkedés: a fiók továbbra is ugyanarra az intervallumra próbálkozik a következő ciklusban. Ez szándékos — az az inkrementális szinkronizálás, amely túllépett egy mappán, amelyet soha nem sikerült beolvasnia, soha nem tér vissza majd hozzá az üzenetekért.

Mindkét számláló látható az `Information` szinten, és a figyelmeztetés, amely megnevezné őket, minden alkalommal megjelenik, ha az `LastSync` akadályozva van:

```
Not updating LastSync for account Example: 0 failed emails, 2 folders that could not be synced at all
```

### Elavult mappák, nem pedig elromlottak {#folders-that-are-gone-as-opposed-to-broken}

Egy mappa, amelyet a szerver felsorol, majd megtagad a megnyitását, nem jelent automatikusan hibát. A leggyakoribb ok egyáltalán nem hiba: az RFC 3501 tiltja a szerver számára, hogy törölje a nevet az előfizetési listáról, amikor a mögötte lévő postafiók törlődik, így egy olyan mappa, amelyhez valaki valaha előfizetett egy IMAP kliensben, évek később is az `LSUB` által jelentett. A mappák felfedezése az `LIST` és az `LSUB` egyesítését jelenti, így ezek a nevek eljutnak a szinkronizáláshoz, majd az `EXAMINE` `NO ... doesn't exist` választ ad.

Ez egy válasz, nem hiba. Nincs mit újra megpróbálni, és nincs mit visszahozni, ezért külön számoljuk, és **nem** tartja vissza az `LastSync`-et:

```
Sync completed for account: Example. New: 120, Failed: 0, ..., Failed folders: 0, Missing folders: 16
```

Ha hibaként számolnánk, az véglegesen megállítaná a fiókot, mert egy olyan mappa, amely nem létezik, soha nem fog újra létrejönni. Ez pontosan az volt, ami egy 16 elavult előfizetéssel rendelkező postafióknál történt: a fiók megállította az `LastSync` haladását, és nem tudott önmagában helyreállni.

Minden más továbbra is hiba marad, és továbbra is akadályozza a fiókot — jogosultság hiánya, megszakadt kapcsolat, korlátozás (throttling), szerverhiba. Ezek a következő futtatás során sikeresek lehetnek.

Az `Missing folders: N` érdemes megadni még akkor is, ha ártatlan: azt jelenti, hogy a postafiók olyan mappákra vonatkozó előfizetéseket tartalmaz, amelyek már nem léteznek. Ezek törlése `UNSUBSCRIBE` minden egyes név esetén elvégezhető bármilyen IMAP klienssel, a szinkronizálás pedig szándékosan **nem** teszi meg — az archiváló nem módosíthatja azt a postafiókot, amelyet olvas.

Csak IMAP esetén. A Microsoft Graph az API-n keresztül sorolja fel a mappákat, ahol egy törölt mappa egyszerűen nem kerül vissza, így itt nem fordulhat elő ilyen helyzet.

Mindkét szolgáltatónál vonatkozik: IMAP és M365 (Graph).

## 🗓️ Hogyan kerülnek sor a fiókok időzítésére {#how-accounts-are-scheduled}

Egy háttérfolyamat (tick) percenként egyszer fut le. Betölti a bekapcsolt fiókokat, kiszámolja, melyek esedésre kerültek, és annyi őket elindítja, amennyi szabad szinkronizációs hely áll rendelkezésre: összesen `MailSync:MaxConcurrentSyncs` darabot.
Ez **nem** vár a folyamatban lévő szinkronizálások befejeződésére. Minden, ami nem fér bele, a következő ciklusra kerül, amely újból elindítja a folyamatot.

Minden fiók következő futásának időpontját akkor határozza meg, amikor az aktuális szinkronizálás **befejeződik**, attól a pillanattól számítva, hozzávetölve az intervallumát.
Egy fiók, amelynek szinkronizálása tovább tart, mint az intervalluma, tehát azonnal újra esedékes, amint befejeződött, de soha nem fut egyszerre kétszer: a már futó fiókot egyszerűen kihagyja, nem teszi sorba.

Ha több fiók esedékes, mint amennyi hely áll rendelkezésre, a **leginkább elmaradt kerül előre**. Esetleges egyenlőség esetén az account id alapján dönten, így a felhalmozódott feladatok reproduzierhető módon kezelhetőek.

A befejeződő szinkron azonnal felébreszti az időzítőt, így a ciklus nem tölti el a percét pihenéssel, ha egy hely már felszabadult: a felhalmozódott feladatok egymás után kerülnek elvégezésre még `MaxConcurrentSyncs: 1` esetén is, pontosan úgy, ahogy a régi batch loop tette, míg a perc csak a két fióklista-ellenőrzés közötti leghosszabb szünetet jelenti.

Ha több mint egy hely áll rendelkezésre, érdemes beállítani a `MailSync:TimeoutMinutes` paramétert, amely alapértelmezés szerint `0` (nincs timeout). Egy szinkron addig foglalja el a helyét, amíg fut, így egyetlen fiók, amely nem tud haladni, véglegesen csökkenti a többi fiók számára elérhető helyeket. Egy timeout leállítja az ilyen futást úgy, hogy megőrzi a checkpointjeit, a hely pedig a következő ciklusnál újra felszabadul.

> ℹ️ Ezt korábban az úgy volt, hogy a ciklus összegyűjtötte minden esedékes fiókot, és várt az összes befejeződésére, mielőtt újra ránézné a listára. Így egyetlen nagy postafiók addig tartotta vissza minden más fiókot, amíg az futott: a helyek felszabadultak, de semmit nem értékelték újra, amíg az utolsó is vissza nem tért, így egy `MaxConcurrentSyncs: 10` és egy hat órás postafiókkal rendelkező telepítés gyakorlatilag hat óránként szinkronizált mindent. A gyorsan befejeződő fiókok most már saját intervallumukhoz igazodnak, függetlenül attól, mi más fut éppen.

Leálláskor a szolgáltatás akár 30 másodpercig is vár a folyamatban lévő szinkronizálásokra, ahelyett, hogy egy nyitott IMAP session alatt döntené le a folyamatot. Ezek nem kerülnek leállításra; nézze meg a [Stopping a Sync Early](#-stopping-a-sync-early) részt, hogy mi miért állítja meg a szinkronizálást.

---

## ⏹️ Szinkronizáció korai leállítása {#stopping-a-sync-early}

A folyamatban lévő szinkronizáció pontosan két okból áll meg, mielőtt minden mappát végigellenőrizne: vagy valaki lemondja a feladatot a **Jobs** oldalon, vagy a fiók `MailSync:TimeoutMinutes` időtartama lejár. Mindkét esetet három ponton ellenőrizünk: minden mappa előtt, minden batch előtt, valamint minden egyes üzenet előtt, így egyiknek sem kell várnia egy nagy mappa befejeződésére.

A timeout **kizárólag a tervezett szinkronizációkra** vonatkozik. A felületről elindított szinkronizáció, a "Sync now" művelet vagy egy teljes újraszinkronizálás timeout nélkül fut, így egy hosszú manuális szinkronizáció sosem szakad meg időhiány miatt.

A két eset eltérően fejezi be a feladatot, és ez a különbség fontos:

| | Job status | `LastSync` | Checkpoints | Retention passes |
|---|---|---|---|---|
| Cancelled from the UI | `Failed`, "Job was cancelled" üzenettel | nem halad előre | megmarad | kihagyódik |
| Sync timeout elapsed | `Timed Out` | nem halad előre | megmarad | kihagyódik |

A timeout nem hiba, hanem egy **szünet**. A szinkronizáció ott áll meg, ahol volt, megtartja az archivált elemeket, `LastSync`-et érintetlenül hagy, és kihagyja a szerveroldali és helyi retention passokat, mert ezek futtatása ellentétes lenne a futási idő korlátozásának céljával. A következő tervezett futás a checkpointtől folytatja.

### Checkpoints {#checkpoints}

A haladás fiókonként és mappánként `mail_archiver.SyncCheckpoints`-ben kerül rögzítésre: az adott mappában utoljára archivált üzenet UID-je, az adott pillanat mappánkénti UIDVALIDITY értékével együtt. Minden telepítés írja őket; korábban `BandwidthTracking:Enabled`-hoz voltak kötve, ami azt jelentette, hogy egy megszakadt szinkronizáció csak ott tudott folytatni, ahol az az érintetlen funkció éppen aktív volt. A checkpointeket azonnal törlik, amint egy fiók sikeresen befejeződik.

Egy újraindított mappa **pontosan ugyanazt a keresést** futtatja, amelyet checkpoint nélkül is futtatott volna. Csak a vízszintnél vagy alatti UID-k kerülnek ki a találatok közül, így a keresési ablak sosem mozdul el, és egyetlen üzenet sem eshet ki belőle.

A vízszint nem halad tovább, amint egy üzenet ebben a mappában hibát jelez. Az üzeneteket növekvő UID sorrendben haladjuk meg, így egy hibás UID feletti vízszint azt mondaná az seura futásnak, hogy a hibás üzenet már archiválva van, és soha nem próbálná újra, ami pontosan az, amit a visszatartott `LastSync` megakadályoz. Ezért a hiba feletti minden elemet újra el kell olvasni legközelebb; ez újrafolvasást igényel, amit a duplikációellenőrzés elnyel.

A checkpointet figyelmen kívül hagyjuk, és a mappát teljes egészében elolvassuk, ha nem bizonyítható, hogy alkalmazható: nincs rögzített UID, nincs rögzített UIDVALIDITY, vagy olyan UIDVALIDITY van, amely már nem egyezik a mappával. Az utóbbi eset azt jelenti, hogy a szerver átalakította a postafiókot, így a tárolt UID egy másik üzenetre utal. A mappa újrafolvasása időt vesz igénybe, de ezt elnyeli a duplikációellenőrzés; ha kihagyjuk, üzenetek veszthetők el csendben, ezért minden kétséges esetben teljes körű olvasást végzünk.

A Graph API szolgáltató nem ír UID checkpointeket, mert a Graph API-nak nincs megfelelője az IMAP UID-nek. Egy timeout vagy a sávszélre korlátozott M365 szinkronizáció csak annyiban "folytatja" a folyamatot, hogy `LastSync` nem halad előre, így a következő futás újra elolvassa az egész ablakot, és a duplikációellenőrzés elnyeli az átfedést.

> ℹ️ Eztelőtt a checkpoint az utolsó archivált üzenet **Date header** értékét tárolta, és azt adta át a mappa keresésének, amelyre a szerver az INTERNALDATE választ ad, ami egy másik órázás, és migrált leveleknél évekkel eltérhet, miközben az üzeneteket UID sorrendben, nem pedig dátum sorrendben dolgozzuk fel. Mindkét eltérés eltolthatná a keresési ablakot az olyan leveleken, amelyek sosem voltak archiválva. Ugyanezt az utat használja akkor is, ha a szinkronizáció a sávszél korlátozás miatt szünetel, így a visszatartás ezt a változást is javítja.

### Nagy postafiókok és a timeout {#large-mailboxes-and-the-timeout}

Egy 150 000 üzenetes postafiók első teljes szinkronizációja órákig tart, és egy ennél rövidebb timeout minden alkalommal leállítaná azt. A checkpointtől folytatja, nem pedig a kezdőpontból, de a fiók nem ér el befejezett állapotot, és így nem halad előre `LastSync`-ben, amíg egy futás nem megy végig az egészen végére. Ellenőrizze az értékeket a postafiókjaiban, és állítsa be `0` értékre, ha inkább egyáltalán ne legyen timeout.

---

## 👀 A szinkronizálás megfigyelése {#observing-the-sync}

### A fiókoldal megválaszolja a kérdést: "mit csinált az utolsó futás" {#the-account-page-answers-what-did-the-last-run-do}

Minden e-mail fiók egy **Last Sync Run** kártyát tartalmaz, amely a legutóbb befejezdett futást mutatja: mikor ért véget, mennyi ideig tartott, hány üzenetet feldolgozott és hány volt új. Ez túlél a 24 órás feladatmegtartási időn, így egy mailbox, amely egész nap csendes volt, még mindig kap választ — csak egy újraindítás törli azt, és a kártya ezt jelzi, ahelyett, hogy azt állítaná, hogy a fiók rendben van.

Ha valami hiba történt, a kártya felsorolja azt, csoportosítva és típusonként korlátozva:

- **Folders that could not be read** — a mappa egységként elbukott. Ez visszatartja a `LastSync`-at.
- **Folders the server does not have** — a felfedezés során jelentett, a megnyitáskor megtagadt. Általában törölt mappák maradvány előfizetései; nem tartja vissza a `LastSync`-et. Lásd: [Folders that are gone](#folders-that-are-gone-as-opposed-to-broken).
- **Messages that could not be archived** — mappával, tárgyintézettel, UID-vel és a szerver saját megfogalmazásával.

Minden csoportot `MailSync:MaxIssuesPerKind` korlátoz, és a nem elférő elemeket "és N további" formátumban jelzi, így egyetlen típus áradata nem temetheti el a többi hibát. Ha a `LastSync` visszatartásra került, azt a kártya egyetlen mondatban is jelzi, mivel ez az a kérdés, amit egy elavult időbélyegző ténylegesen felvet.

A fióklista jelzi azokat a fiókokat, amelyek utolsó futása problémákat jelentett, az időbélyegző mellett. Szándékosan csak ezeket: minden sor mellett egy pipát tenni zaj lenne, és megsemmisítené a jelző célját.

- **Account Details page**: Megmutatja a jelenlegi `LastSync` időbélyegzőt és az aktív szinkronizálási feladatot (mappa, feldolgozott szám, új szám, elbukott szám). A **Full Resync** gomb itt található.
- **Logs**: A szinkronizálás haladása a `Information` szinten kerül naplózásra. Dockerben:
  ```bash
  docker compose logs -f mailarchive-app | grep -i sync
  ```
  Lásd a [Docker Compose Logs Guide](DockerComposeLogs.md) dokumentációt a naplózás szűrésére vonatkozó tippekért.
- **Rate limiting**: Ha a szinkronizálás a sávszélesség-korlátok miatt szünetel, a fiók "Rate-Limited" állapotot mutat, és az időablak lejárta után automatikusan folytatja. Lásd a [Rate Limit Handling](RateLimitHandling.md) részt.
- **Timeouts**: Egy `MailSync:TimeoutMinutes` által leállított szinkronizálás "Timed Out" állapotot mutat, és a következő futásnál a mentési pontról (checkpoint) folytatja. Lásd a [Stopping a Sync Early](#-stopping-a-sync-early) részt.

---
