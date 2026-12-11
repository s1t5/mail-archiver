# 🔄 Sinhronizacija pošte (Hitra vs. Celotna sinhronizacija) {#mail-synchronization-quick-vs-full-sync}

[← Nazaj na indeks dokumentacije](index.md)

## 📋 Pregled {#overview}

Mail Archiver samodejno v ozadju sinhronizira vsako omogočeno poštno sanduče prek `MailSyncBackgroundService`. Storitev izvaja kratek zbirni cikel (vsakih 60 s), določi, katera računa so na vrsti, in jih sinhronizira — do `MailSync:MaxConcurrentSyncs` računov hkrati znotraj enega cikla — preden ponovno načrtuje vsak račun glede na njegov lastni interval sinhronizacije. Intervalov je mogoče konfigurirati globalno prek `appsettings.json` in jih prek strani za ustvarjanje/urejanje prekлично nastaviti za posamezen račun.

Obstajata dva ločena načina sinhronizacije:

| Način | Sprožilec | Obseg |
|------|--------------|-------|
| **Quick Sync** (inkrementalna) | Vsak cikel sinhronizacije (interval na račun) | Le nove/spoiljene sporoč same od zadnje uspešne sinhronizacije |
| **Full Sync** (ponovna sinhronizacija) | Nov račun, ročni gumb, `AlwaysForceFullSync` ali interval za Full Sync na račun / globalno | Vsako sporočilo v vsaki mapah, ki ni izključena |

Ob oba načina je ponovno zagnajanje varno – Mail Archiver zazna duplikate in preskoči sporočile, ki so že arhivirana. E-pošta se šteje kot duplikat, ko je `MessageId` že v arhivu in se zadeva in datum pošiljanja ujemata v okviru enega dne; če je kateričerkoli datum neznan, se primerja le zadeva. Sinhronizacija M365 in uvoz EML/MBOX dodatno obdeljata sporočilo kot duplikat, ko se pošiljatelj, prejemniki, zadeva in čas pošiljanja ujemajo v okviru dveh sekund, vendar le, če pri prihodnjem sporočilu ali arhivirani kopiji ni uporabnega `MessageId`. Dve pravi, a različni `MessageId` sta vedno dve različni e-pošti; odtis (fingerprint) ju ne povezuje več.

Enodnevni oken je nameren, saj so lahko starejši vrstki shranjeni z offsetom časovnega pasu. Kompromis je ta, da se lahko pošiljatelj, ki ponovno uporablja `MessageId` za neopchanged zado za **več kot enkrat na dan** (npr. opomnik vsakih nekaj ur), še vedno zamenja za duplikat: kasnejša e-pošta je nato izključena iz arhiviranja in, če je vklopljeno delete-after-archiving, izbrisana s strežnika, ne da bi bila kdaj arhivirana. E-pošta, poslana z razmakom polnega dneva ali več, se vedno arhivira ločeno.

---

## 🔁 Sinopsis cikla sinhronizacije {#the-sync-cycle-at-a-glance}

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

Zadnja odločitev je tista, ki šteje. `LastSync` napreduje le takrat, ko je tečaj
končal brez neuspešnih sporočil **in** brez neuspešnih map. Zato se
poštni predal z eno nečitljivo mapo nenehno ponovno bere namesto da
tiho nadaljuje – in zato tečaj, ki se konča zgodnje (timeout, prekinitva, rate limit),
povzroči ponovno branje namesto izgube pošte.

---

## ⚡ Hitra sinhronizacija (inkrementalna sinhronizacija) {#quick-sync-incremental-sync}

Hitra sinhronizacija je običajni operativni način, ki se samodejno izvaja v določenem intervalu. Globalna privzeta vrednost je `MailSync:IntervalMinutes` minut (privzeto 15); vsako račun lahko prekriva s svojo vrednostjo `SyncIntervalMinutes`, ki je nastavljena na strani za ustvarjanje/urejanje (pustite prazno, če želite uporabiti globalno privzeto vrednost).

### Kako deluje {#how-it-works}

1. Za vsak omogočen račun (razen računov ponudnika `IMPORT`) storitev prebere časovni žig `LastSync` računa.
2. Datumska filtracija je izgrajena iz `LastSync`:
   - **IMAP**: `SearchQuery.DeliveredAfter(LastSync − 12 hours)`
   - **M365 (Graph)**: `receivedDateTime ge (LastSync − 12 hours)`
3. 12-urnovni prelap je nameren. S tem zajame sporočila, ki jih je ponudnik dostavil po tem, ko se je začela prejšnja sinhronizacija, vendar z nekoliko starejšim časovnim žigom strežnika, hkrati pa omogoča tolerance manjših odклоjev v času med pošiljateljevim e-poštnim strežnikom in gostiteljem Mail Archiverja. Duplikati so izfiltrirani s preverjanjem duplikata, zato prelap nikoli ne ustvari dvojnih vnosov.
4. Za vsko mapo, ki ni izključena, se filtrirani seznam sporočil prevzame v paketih in arhivira. Obstoječa sporočila so preskočena.
5. Ob ** uspešni zaključitvi** (brez neuspešnih sporočil, brez map, ki so neuspešno obdelane kot celota, brez dosega omejitve številnih zahtev), je `LastSync` nastavljen na `DateTime.UtcNow` in naslednji cikel se začne od te točke.
6. Če se je **kakšno sporočilo ne uspelo** obdelati ali če **nobena mapa ni bila sinhronizirana sploh** (poglejte [Mappe, ki neuspešno obdelajo celoto](#-folders-that-fail-as-a-whole)), se `LastSync` **ne** posodobi, zato naslednji cikel ponovno poskuša isti časovni oken.
7. Če je račun **omejen glede na število zahtev** (poglejte [Obvladovanje omejitev števila zahtev](RateLimitHandling.md)), je tudi `LastSync` ostal neposredno nedotaknjen in se sinhronizacija nadaljuje s kontrolno točko na nivoju mape, ko se ponastavi dnevna kvota.

### Kdaj jo vidite {#when-you-see-it}

- Samodejno, vsak nekaj minut, za vse omogočene račune.
- Po tem, ko je končala začetna sinhronizacija novega računa (prvi cikel je polna sinhronizacija, poglejte spodaj).
- Noben uporabniški ukrep ni potreben.

## 🗄️ Celovit sinhronizacija (Resync) {#full-sync-resync}

Celovit sinhronizacija ignorira filter datuma in prevzema **vsako** sporočilo iz vsakega mape, ki ni izključena, s strežnika, ne glede na starost.

### Kaj sproži celovit sinhroniz way {#what-triggers-a-full-sync}

Celovit sinhronizacija se sproži vsoli, ko je `LastSync` računa nastavljen na Unix epoch (`1970-01-01T00:00:00Z`). To se zgodi v štirih situacijah:

1. **Nov račun** – Vsak nov ustvarjen IMAP ali M365 račun se začne s `LastSync = 1970-01-01`. Prvi načrtovani ciklus sinhronizacije za ta račun je zato samodejno celovit sinhroniz way, ki opravi začetni uvoz arhiva.
2. **Ročni gumb "Full Resync"** – Na strani *Account Details* gumb **Full Resync** (`MailAccounts/Resync`) ponastavi `LastSync` na epoch in takoj začne sinhronizacijo v prvi vrsti zahtev.
3. **`MailSync:AlwaysForceFullSync = true`** – Ko je ta konfiguracijska zastavica omogočena, ozadinski servis ponastavi `LastSync` na epoch za **vsak omogočen račun na začetku vsakega cikla sinhronizacije**. To dejansko vsak cikel spremeni v celovit sinhronizacijo. To je namenjeno le za reševanje težav in ga je treba izključiti, ko je težava odpravljena, saj drastično poveča obremenitev e-poštnega strežnika in instance Mail Archiver.
4. **Interval celovite sinhronizacije na račun ali globalno** – Ko ima račun nastavljen `FullSyncIntervalHours` (stran Create/Edit), ali je nastavljena globalna privzeta vrednost `MailSync:FullSyncIntervalHours` v `appsettings.json`, ozadinski servis samodejno sproži celovit sinhronizacijo, ko mine ta interval od zadnje celovite sinhronizacije računa (`LastFullSync`). Prednost ima vrednost na račun; ko nobena ni nastavljena, se ne izvaja samodejna celovita sinhronizacija in ostane le ročni gumb za resync (in `AlwaysForceFullSync` zgoraj). Po tem, ko se celovita sinhronizacija zaključi, se `LastFullSync` posodobi na `DateTime.UtcNow`, tako da je naslednja celovita sinhronizacija načrtovana od te točke naprej.

### Obnašanje med celovito sinhronizacijo {#behavior-during-a-full-sync}

- Ni uporabljen filter `DeliveredAfter` / `receivedDateTime ge …`. Od strežnika se zahteva vrnitev vseh sporočil v mapi.
- Če strežnik vrne manj rezultatov, kot jih mapa dejansko vsebuje (nekateri IMAP strežniki omejijo rezultate `SEARCH`), Mail Archiver zazna neskladje in se preklopi na pridobivanje vseh `UniqueId` s številko zaporedja, da sporočil ne bi tiho izlobilo.
- Sporočila, ki so že v arhivu, se zaznajo kot duplikati in preskočijo – obstoječa arhivirana kopija **ni** pretečena. Če je duplikat najden v drugačnem imenu mape kot prej, se polje `FolderName` posodobi, da odraža trenutno lokacijo.
- Za zelo velike predvrture lahko celovit sinhroniz way traja več ur ali celo dni. Ko je vklopljeno sledenje pasovni širini, sinhronizacija lepo postane pri dnevni kvoti in se naslednji dan nadaljuje s kontrolnih točk na mapi (glejte [Rate Limit Handling](RateLimitHandling.md)).
- `LastSync` se posodobi na `DateTime.UtcNow` šele po tem, ko se celovita sinhronizacija zaključi brez neuspešnih sporočil in brez neuspešnih map, točno tako kot Quick Sync.

### Kdaj uporabiti ročno celovito sinhronizacijo {#when-to-use-a-manual-full-sync}

Uporabite gumb **Full Resync**, ko:

- Spremenili ste seznam **izločenih map** računa in želite potrditi, da se arhiv ujema z izbranim izborom.
- Sumite, da v arhivu manjkajo sporočila (npr. po migraciji strežnika, izpadu ponudnika ali incidentu s časovnim zamikom).
- Migrirali ste predvrturo na drugačno pozadinsko infrastrukturo in želite preveriti celovitost.
- Želite ponovno zaznati sporočila, ki so bila premikana med mapami na strežniku.
- Mape, ki so bile prej Mail Archiveru nevidne, so ponovno postale vidne — npr. mape Outlook.com, ustvarjene prek tretih strank, ki so bile izključene iz seznama IMAP map, dokler niso bile preimenovane prek spletnega vmesnika (glejte [Personal Microsoft Account Setup → Troubleshooting](MSA_Outlook_Setup.md#-troubleshooting)). Celovita sinhronizacija je potrebna, ker Quick Sync ne bi dodal starejših sporočil v te mape.

**Ne** uporabljajte celovite sinhronizacije:

- Kot običajno opravilo – pove nepotrebno obremenitev ponudnika in vaše instance Mail Archiver.
- Za "osvežitev" vsebine sporočil ali metapodatkov – duplikati se preskočijo, zato obstoječe arhivirane kopije celovita sinhronizacija ne posodobi. Da bi zamenjali arhivirano sporočilo, ga morate najprej izbrisati iz arhiva, nato pa izvedeti (Quick ali Full) sinhronizacijo.
- Trajno preko `AlwaysForceFullSync=true` – to izključite v produkciji. To je diagnostično stikalo, ne način delovanja.

## 🆚 Hitra vs. celovita sinhronizacija na prvi pogled {#quick-sync-vs-full-sync-at-a-glance}

| Aspekt | Hitra sinhronizacija | Celovita sinhronizacija |
|--------|-----------|-----------|
| Filter datuma | od `LastSync − 12 h` do zdaj | Brez filtra (vsa sporočila) |
| Tipičen obseg | Nekaj novih sporočil | Celotni poštni predal |
| Trajanje | Sekunde do minut | Minute do dni (odvisno od velikosti predala in omejitev ponudnika) |
| Vpliv na pasovno širino | Nizek | Visok |
| `LastSync` posodovito ob uspehu | Da | Da |
| `LastSync` posodovito ob napaki / omejitvi hızı | Ne (poskusi v naslednjem ciklu) | Ne (nadaljuj od kontrolne točke) |
| Obdelava duplikatov | Preskoči že arhivirana sporočila | Preskoči že arhivirana sporočila |
| Sproženo z | Češček (interval na račun) | Nov račun, ročni gumb, `AlwaysForceFullSync` ali interval za celovito sinhronizacijo |
| Priporočeno za | Vsakodnevno delovanje | Začetni uvoz in občasno preverjanje |

## ⚙️ Konfiguracija {#configuration}

O vedenju sinhronizacije upravlja razdelek `MailSync` v `appsettings.json` (ali okoljske spremenljivke `MailSync__*` v Dockerju). Za celoten seznam parametrov poglejte [Setup.md](Setup.md).

| Nastavitev | Z умолчанию | Opis |
|---------|---------|-------------|
| `MailSync:IntervalMinutes` | `15` | Globalna privzeta vrednost za interval sinhronizacije na posamezno konto, v minutah. Vsak konto lahko to nastavitvo prekrije na strani Create/Edit (pustite prazno, da uporabite to privzeto vrednost). |
| `MailSync:FullSyncIntervalHours` | _unset_ | Valjana globalna privzeta vrednost za samodejne popolne ponovne sinhronizacije, v urah. Ko ni nastavljena (privzeto), se ne izvaja nobena samodejna popolna sinhronizacija, razen če je nastavljena vrednost `FullSyncIntervalHours` za posamezen konto. Vrednosti za posamezne konto to prekrivajo. |
| `MailSync:TimeoutMinutes` | `0` (none) | Čas izteka (timeout) sinhronizacije za posamezen konto. Sinhronizacija, ki traja dlje, se ustavi pri naslednji mejni mejniku in nadaljuje pri naslednjem zagonu. `0` (privzeto, ali katera koli nepozitivna vrednost) pomeni brez časovnega izteka. Poglejte [Stopping a Sync Early](#-stopping-a-sync-early). |
| `MailSync:ConnectionTimeoutSeconds` | `300` | Čas izteka (timeout) IMAP povezave. |
| `MailSync:CommandTimeoutSeconds` | `600` | Čas izteka (timeout) IMAP ukazov. |
| `MailSync:AlwaysForceFullSync` | `false` | Ko je `true`, je vsak cikel popolna sinhronizacija (Full Sync) za vse konto. **Samo za diagnostiko – v produkciji ob tem obdržite izključeno.** |
| `MailSync:IgnoreSelfSignedCert` | `false` | Sprejemanje samopotrdenih TLS certifikatov (neprišteven koren, nepopolna veriga) in neskladij z imiunom gostitelja za IMAP povezave — npr. Proton Bridge, katerega certifikat je izdan za `127.0.0.1`. Ostale težave verige, kot so zastareli certifikati, so še vedno zavrnjene. |
| `MailSync:MaxConcurrentSyncs` | `1` | Koliko sinhronizacij kontov lahko teče hkrati. Mesta se ponovno zapolnijo, ko postanejo prosti, poglejte [How accounts are scheduled](#-how-accounts-are-scheduled). `1` ohranja sinhronizacije zaporedne; povečajte, da jih izvedete hkrati — upoštevajte omejitve števila zahtev ponudnika in lokalno porabo virov. |
| `MailSync:InterAccountDelaySeconds` | `0` | Valjana zakasnitev (stagger delay) v sekundah, ki se uporabi ob koncu vsake naloge sinhronizacije konta. Uporabno za izogibanje zaporednim zagonom, ko je `MaxConcurrentSyncs > 1`. `0` to izključi. |
| `MailSync:MaxIssuesPerKind` | `20` | Koliko težav vsake vrste zapomni naloga sinhronizacije za stran konta — neuspešni deški, manjkajoči deški in neuspešna sporočila so v ločenih proračunih. Vse, kar preseže to, se šteje, ne pa shranjuje. `0` izključi podrobnosti in pusti le števalnice. |
| `MailSync:GlobalExcludedFolders` | _empty_ | Deški, izključeni iz sinhronizacije za vsak konto, kot dodatek k lastnemu seznamu posameznega konta. Poglejte [Excluded Folders](#-excluded-folders) spodaj. |
| `MailSync:ExcludeSubfolders` | `false` | Ali vpis izključitve pokriva tudi deške pod tistim, ki ga navaja, v obeh seznamih. Poglejte [Excluded Folders](#-excluded-folders) spodaj. |

> 💡 Oba intervala — običajni interval sinhronizacije in interval popolne sinhronizacije — lahko prekričite za posamezen konto na strani **Create/Edit Mail Account**. Polja za posamezne konto pustite prazna, da se uporabijo globalne privzete vrednosti zgoraj. Če želite konto popolnoma odstraniti iz načrtovalnika, ga onemogočite (izklopite *Enabled* na strani Account Details).

---

## 🚫 Izključeni mapi {#excluded-folders}

Mapi lahko izključite iz sinhronizacije na dveh mestih in ta dva mesta sta **nadstępna**: mapa se preskoči, če ustreza **katere koli** od obeh seznamov. Noben seznam ne more ponovno vključiti tistega, kar je izključil drugi, zato lahko dodajanje vnosov kadarkoli le odstrani mape iz sinhronizacije.

| Vir | Obseg | Kje |
|--------|-------|-------|
| Seznam izključitev računa | En račun | stran *Create/Edit Mail Account* |
| `MailSync:GlobalExcludedFolders` | Vsak račun v namestitvi | `appsettings.json` ali `MailSync__GlobalExcludedFolders__<n>` |

Globalni seznam je **samodejno prazen**, zato se namestitev, ki ga nikoli ne konfigurira, obnašatočno tako kot prej. Obstaja za primer, ko je iz uvoženih veliko poštovnih predalov z istega strežnika in je alternativa vzdrževanje identičnega seznama izključitev pri vsakem posameznem računu.

Oba seznama uporabljata iste pravila ujemanja, zato se ne morejo odstopiti drug od drugega:

1. natančno ujemanje s polno potjo mape (`INBOX/Drafts`);
2. natančno ujemanje z imenom same mape (`Drafts`), kar zajame vnos, vnesen kot kratko ime, ko strežnik poroča pot z prefiksom;
3. ujemanje z koncem poti (path-suffix), ki zajema različice ločilnikov — `Drafts` ustreza tudi `INBOX.Drafts` in `INBOX/Drafts` — ter imena s predponom strežnika, kot je `[Provider]/Drafts`;
4. vse pod mapo, ki jo vnos navaja, zato `Archive` pokriva tudi `Archive/Team` in `INBOX.Archive.Team`, kadar je `MailSync:ExcludeSubfolders` omogočeno (samodejno je izклюčeno, kar ustreza obnašanju, preden je ta možnost obstajala). Nastavite na `true`, da izključite celoten drevesni strukturo poštnega predala tako, da navedete njegovo korenino namesto vsake mape v njej; s privzeto nastavitvijo vnos ustreza le tisti eni mapi, ki jo navaja.

Vsa primerjavanja so neobzirna glede velike/male črke. Pravilo za končec polne poti je navezano na ločilnik poti, zato `Archive` ne vključi mape z imenom `ArchiveWeek`. Primerjavo imen ni mogoče navezati na isti način: kratki vnos ustreza tudi katerikoli mapi, katere ime se **konča z** njim, zato `Archive` vključi mapo z imenom `OldArchive`. Če želite izključiti natančno eno mapo med similarly poimenovanimi, vnesite njeno polno pot.

Pravilo 4 je navezano na ločilnik na isti način kot pravilo 3, zato zajema celotne mape in nikoli le dela imena: `Archive` pokriva `Archive/Team`, medtem ko mapa z imenom `Team Archive Review` ostane v sinhronizaciji. Predniki se primerjajo le po poti, zato se neurejeno primerjavo imen ne prenaša na otroke mape. `.` šteje kot ločilnik, wherever se pojavi, kar pomeni, da na strežniku, ki uporablja `/` kot ločilnik, se mapa na najvišji ravni, ki je dobesedno poimenovana `Archive.ics`, bere kot da se nahaja pod `Archive`.

**Nobeno ime mape ni izključeno samodejno.** To, katera imena je vredno navesti, je odvisno izključno od strežnika in njegovega jezika — drevo poštnega predala, ki vsebuje tudi mape za koledar, kontakte, naloge in opombe, je pogost razlog za uporabo tega, vendar Mail Archiver tega ne predpostavlja. Za primer konfiguracije si oglejte [Setup.md](Setup.md).

S spremembo katerega koli seznama ne odstranite ničesar, kar je že arhivirano. Po tem izvedite [Full Sync](#-full-sync-resync), če želite potrditi, da se arhiv ujema z trenutno izbiro.

Izključitev se uporablja wszde, kjer se prešteje seznam map, ne le pri arhiviranju: izključena mapa je preskočena tudi pri fazi brisanja na strani strežnika (poglejte spodaj), zato vnos ščiti mapo tudi na strežniku.

## 🗑️ Brisanje na strani strežnika med sinhronizacijo {#server-side-deletion-during-sync}

Če ima račun konfiguriran `DeleteAfterDays` (> 0), Mail Archiver po vsaki sinhronizaciji iz **poštovnega strežnika** izbriše sporočila, ki so starejša od konfiguriranega praga:

- **IMAP**: `SearchQuery.SentBefore(now − DeleteAfterDays)` po mapi, nato expunge.
- **M365 (Graph)**: `receivedDateTime lt (now − DeleteAfterDays)` po mapi, nato delete.

Arhivirane kopije v Mail Archiverju niso **pripetane** s tem – zmanjšuje se le predvalvna pošta na strani strežnika. Mape na katerikoli seznamu izključitev ([Excluded Folders](#-excluded-folders)) jih ta proces brisanja preskoči in jih na strežniku pusti nedotaknjene. Za lokalni protetni counterpart, ki nadzoruje, kako dolgo so arhivirane kopije shranjene, poglejte [Retention Policies](RetentionPolicies.md).

## 🛟 Obnavljanje sporočil, ki jih strežnik prijavi kot manjkajoča {#recovering-messages-the-server-reports-as-missing}

Nekateri strežniki zavrnejo sporočilo prek običajnega UID fetch in še vedno vrnejo uporabljiv MIME dokument za običajen `BODY[]` fetch. To je bilo opaziti pri starejših on-premises Exchange sistemih, kjer fetch ne uspe:

```
MailKit.MessageNotFoundException: The IMAP server did not return the requested message.
```

Brez nadomestnega ukrepa (fallback) se takšno sporočilo šteje kot neuspešno e-poštno sporočilo, in ker se `LastSync` ne napreduje, dokler ima račun napake, račun ob vsakem zagonu ponovno bere ista sporočila in nikoli ne naredi napredka.

**Kaj Mail Archiver naredi:** natančno en dodatni poskus fetch za ta UID, in to le v primeru te specifične napake. Te težave z avtentikacijo, izgubo povezave, omejevanjem (throttling) in napake pri razlaganju (parse errors) niso vplivane, obstoječe vedenje za začasne ponovne poskuse (transient-retry) pa ostaja nespremenjeno. Poskus je samo za branje: nobena sporočilo ni označeno kot prebrano, nobena zastavica (flag) ni spremenjena, nič ni premaknuto ali izbrisano. Šteje za uspešno le, če so surovi podatki dejansko prispeli **in** bili razlagani kot MIME sporočilo — vse pod tem ostane neuspešno e-poštno sporočilo. Obnovljena sporočila nato sledijo običajni poti arhiviranja, vključno s preverjanjem podvojenih sporočil, tako da ponovni polni sinhronizacija (full sync) ne arhivira sporočil dvakrat.

**Predlogani simboli za napake ponudnika:** tisto, kar vrne strežnik, pogosto ni originalno sporočilo, temveč dokument, ki ga je ponudnik ustvaril namesto njega, na primer:

```
Subject: Retrieval using the IMAP4 protocol failed for the following message: 270198
From: Microsoft Exchange Server 2010

The server couldn't retrieve the following message: ...
```

To se arhivira točno tako, kot je prejeto, in se nikoli ne prepisuje v pošiljatelja, zadevo (subject) ali telo, citirano znotraj njega. Mail Archiver ne more obnoviti vsebine, ki je ponudnik sam zavrnil pretvorbo v MIME; tisto, kar ohranja, je najboljša predstavitev, ki jo lahko strežnik razpolože, plus dejstvo, da je prišlo samo nadomestno sporočilo (placeholder). Vsako od njih je zabeleženo na ravni `Warning` s podatki o računu, mapi, UID in zadevi.

**Ko nadomestni ukrep vrne prazno vrednost**, sporočilo ostane neuspešno e-poštno sporočilo, točno kot prej, poskus pa je zabeležen na ravni `Warning` namesto da bi mimo 지나л — neizbrano sporočilo ne sme nikoli izgledati kot arhivirano. Če bi se strežnik kdaj ves čas obnašal tako, je dokumentiran naslednji korak, da se izbrata `BODY.PEEK[HEADER]` in `BODY.PEEK[TEXT]` ločeno in združita v en MIME dokument. To je resnično drugačna zahteva, medtem ko je trenutni fallback ista zahteva, le drugače prebrana. To je namerno neimplementirano: zahteva drugi krog komunikacije na sporočilo in dodaja stanje "zavodba prišla, besedilo ni", ki bi ga bilo treba definirati, pri nobenem do sedaj videnem strežniku pa to ni potrebno.

Oba številčna vrednosti se pojavita v vrstici dnevnika za dokončanje računa:

```
Sync completed for account: Example. New: 0, Failed: 0, Deleted: 0, Recovered: 25, Provider placeholders: 25, Failed folders: 0
```

`Recovered` šteje sporočila, ki jih je nadomestni ukrep rešil; `Provider placeholders` je podskupina tistih, ki so se izkazala za dokumente o napakah, ki jih je ustvaril ponudnik. `Failed: 0` skupaj z njimi je bistvo funkcije — račun več ni blokiran.

## 📁 Mnenje, ki neuspešno delujejo kot celota {#folders-that-fail-as-a-whole}

Sporočilo lahko neuspešno deluje samo po sebi, mapa pa lahko neuspešno deluje kot celota — strežnik jo navede, vendar odpiranje ali iskanje v njej povzroči napako. Nekateri strežniki oglašujejo mape prek `LIST`/`LSUB`, ki nato odgovorijo `NO ... doesn't exist` na `EXAMINE`.

Te so šteje posebej, ena na mapo:

```
Sync completed for account: Example. New: 120, Failed: 0, Deleted: 0, Recovered: 0, Provider placeholders: 0, Failed folders: 2
```

`Failed folders: 2` pomeni, da dve mapi sploh nista mogli biti sinhronizirani. To **ne** pomeni, da je neko določeno sporočilo neuspelo — ko mape ni mogoče odpreti, o sporočilih v njej ni nič znano, zato nobena številka neuspešnih sporočil ne bi bila resnična.

**Zakaj je to ločen števec.** Napaka na ravni mape je bila nekoč zabeležena kot neuspešna *sporočila*, v številih toliko, kolikor jih je bilo v tisti mapi do tistega trenutka obdelanih. Ta številka je bila izmišljena in je prepišala dejanske neuspešne posamezne sporočila v mapi. Ena nedostopna mapa je lahko zato poročala o stesek hundreds neuspešnih sporočil, ki so bila v resnici arhivirana popolnoma pravilno.

**Vpliv na `LastSync`, neopredeljen.** Mapa, ki je neuspela kot celota, še vedno preprečuje napredovanje `LastSync`, prav tako kot je bilo, ko je bila štejena kot neuspešna sporočila. Zmijenilo se je le poročanje, ne pa vedenje: račun še vedno poskuša ponovno zitihi isto okno v naslednjem ciklu. To je namerno — inkrementalna sinhronizacija, ki je prešla mimo mape, ki je nikoli ne uspela prebrati, se ne bi nikoli vrnila po pošti v njej.

Oba štejanja sta vidna na ravni `Information`, opozorilo, ki ju imenuje, pa se izda vsakič, ko je `LastSync` zadržan:

```
Not updating LastSync for account Example: 0 failed emails, 2 folders that could not be synced at all
```

### Mape, ki so izginile, v nasprotju z okvarjenimi {#folders-that-are-gone-as-opposed-to-broken}

Mapa, ki jo strežnik navede in nato odkloni odpiranje, ni samodejno napaka. Najpogostejši razlog sploh ni napaka: RFC 3501 strežniku ne dovoljuje odstraniti imena iz seznama naročnikov, ko je poštni predal, ki se nahaja za njim, izbrisan, zato je mapa, na katero se je nekdo nekoč naročil v IMAP klientu, še vedno prijavljena prek `LSUB` tudi čez leta. Iskanje map izvzema union `LIST` in `LSUB`, zato ta imena dosežejo sinhronizacijo, `EXAMINE` pa nato odgovori na `NO ... doesn't exist`.

To je odgovor, ne pa napaka. Ničesar ni za ponovni poskus in ničesar ni za povzetek, zato se to šteje posebej in **ne** zadržuje `LastSync`:

```
Sync completed for account: Example. New: 120, Failed: 0, ..., Failed folders: 0, Missing folders: 16
```

Števanje tega kot napake bi stalno ustavilo račun, ker mapa, ki ne obstaja, nikoli ne začne ponovno obstajati. To je bilo pravto tisto, kar se je zgodilo pri poštnem predalu s 16 zastarelim naročniki: račun je prenehal napredovati `LastSync` in se ni mogel sam obnoviti.

Vse ostalo ostane napaka in še naprej zadržuje račun — nobena dovoljenja, prekinjena povezava, omejitev hitrosti (throttling), napaka strežnika. Te lahko uspejo pri naslednjem zagonu.

`Missing folders: N` je vredno obdelati, čeprav je neškodljivo: to pomeni, da poštni predal vsebuje naročnike na mape, ki ne obstajajo več. Čiščenje teh naročnikov je `UNSUBSCRIBE` na ime, opravljeno z katerimkoli IMAP klientom, sinhronizacija pa to namerno **ne** izvaja — arhivator ne sme spreminjati poštnega predala, ki ga bere.

Samo IMAP. Microsoft Graph navaja mape prek API, kjer izbrana mapa preprosto ni vrnjena, zato situacija tam ne more nastati.

Velja za oba ponudnika, IMAP in M365 (Graph).

## 🗓️ Kako so računi načrtovani {#how-accounts-are-scheduled}

V ozadju teče ciklično delovanje (tick), ki se izvaja enkrat na minuto. Naloži omogočene račune, izračuna, kateri so primerni za sinhronizacijo, in začne toliko njih, kolikor je prostih prostih delovnih mest za sinhronizacijo: skupaj `MailSync:MaxConcurrentSyncs`.
**Ne** čaka na sinhronizacije, ki jih je začel. Vse, kar ne gre v prid, ostane za naslednji ciklični korak, ki nato ponovno odloči od začetka.

Naslednji zagon vsakega računa je načrtovan, ko se njegova sinhronizacija **konča**, od tistega trenutka plus njegov interval.
Račun, čija sinhronizacija traja dlje od njegovega intervala, je torej primeren za ponovni zagon takoj ko je končal, vendar nikoli dvakrat hkrati: račun, ki že teče, se preskoči, ne pa doda v vrsto čakanja.

Ko je primernih več računov, kot je prostih prostih delovnih mest, **prvi gre tisti, ki najbolj zamuja**. V primeru enakih časovnih terminov se odloči glede na account id, tako da se zaostali naloži predelujejo ponovljivo.

Končana sinhronizacija takoj zbudi načrtovalnik, tako da zanka ne čaka na svoj minutni interval idle časa, ko se je že sprostilo delovno mesto: zaostali naloži se predelujejo neposredno drug za drugim, tudi pri `MaxConcurrentSyncs: 1`, prav tako kot je deloval stari batch loop, medtem ko minuta ostane le najdaljši razmak med dvema pregledoma seznama računov.

Pri več kot enem prostem delovnem mestu razmislite o nastavitvi `MailSync:TimeoutMinutes`, ki je privzeto `0` (brez časovnega omejitev). Sinhronizacija ohranja svoje delovno mesto tako dolgo, kot teče, zato lahko en sam račun, ki trajno ne napreduje, trajno zmanjša število prostih delovnih mest za vse ostale. Časovna omejitev (timeout) takšno delovanje prekine kot pavzo, ki ohrani svoje kontrolne točke (checkpoints), delovno mesto pa postane ponovno prosto pri naslednjem cikličnem koraku.

> ℹ️ Pred tem je ciklični korak zbral vse primerne račune in čakal na vse njih, preden bi ponovno pregledal seznam. Zato je ena velika poštanska predala ustavljala vse ostale račune tako dolgo, kot je trajala njena sinhronizacija: delovna mesta so se sprostila, vendar se nič ni ponovno ocenilo, dokler se zadnji račun ni vrnil, zato je bila namestitev z `MaxConcurrentSyncs: 10` in enim šesturnim poštanskim predalom v praktičnem smislu sinhronizirana vse na šesturnem intervalu. Računi, ki se hitro končajo, se zdaj držijo svojega intervala, ne glede na to, kaj drugega teče.

Ob ustavljanju storitev čaka do 30 sekund na še tekoče sinhronizacije, namesto da bi proces ugasnila med odprto IMAP sesijo. Te niso prekličane; za informacije o tem, kaj sinhronizacijo dejansko prekine, si oglejte [Stopping a Sync Early](#-stopping-a-sync-early).

## ⏹️ Prečasna ustavitev sinhronizacije {#stopping-a-sync-early}

V tekoča sinhronizacija se ustavi, še preden obdelava vsako mapo, točno iz dveh razlogov: nekdo prekliče opravilo na strani **Jobs**, ali pa poteče `MailSync:TimeoutMinutes` računa. Oba razloga se preverita v treh točkah: pred vsako mapo, pred vsako paketo in pred vsako posamezno sporočilo, tako da nobena od teh ne čaka, da se konča velika mapa.

Časovna omejitev velja **le za načrtovane sinhronizacije**. Sinhronizacija, zagnana iz uporabniškega vmesnika, z ukazom "Sync now" ali polna ponovna sinhronizacija, teče brez časovne omejitve, zato dolga ročna sinhronizacija nikoli ne pride prekrajšana.

Ti dve načini opravilo končata na drugačen način, kar je pomembno:

| | Status opravila | `LastSync` | Checkpoints | Retention passes |
|---|---|---|---|---|
| Prekličano iz UI | `Failed`, z "Job was cancelled" | ni napredovalo | ohranjeno | preskočeno |
| Potečla časovna omejitev sinhronizacije | `Timed Out` | ni napredovalo | ohranjeno | preskočeno |

Časovna omejitev je **pavza, ne napaka**. Sinhronizacija se ustavi tam, kjer je, ohrani tisto, kar je že arhivirala, pusti `LastSync` nedotikljivo in preskoči preverjanja za ohranjanje (retention passes) na strani strežnika in lokalno, saj bi njihovo izvajanje uničilo namen omejitve trajanja. Naslednje načrtovano izvajanje nadaljuje od kontrolne točke (checkpoint).

### Checkpoints {#checkpoints}

Napredovanje se beleži za vsak račun in mapo v `mail_archiver.SyncCheckpoints`: UID zadnje arhivirane sporočilo v tej mapi skupaj s trenutno vrednostjo UIDVALIDITY te mape. Vsaka namestitev jih zapisuje; prej so bili povezani s `BandwidthTracking:Enabled`, kar je pomenilo, da je lahko prekinjena sinhronizacija nadaljevala le tam, kjer je bila ta nepovezana funkcija bila vklopljena. Kontrolne točke se ponovno izbrišejo takoj, ko račun konča brez napak.

Ponovno zagnana mapa izvaja **točno isto iskanje**, kot bi ga izvedala brez kontrolne točke. Po tem so iz rezultata izločene le tiste UID, ki so na mejni vrednosti ali pod njo, zato se okno iskanja ne premika in nobena sporočilo ne more izstopiti iz njega.

Mejna vrednost (watermark) ne napreduje takoj, ko pri sporočilu v tej mapi pride do napake. Sporočila se obdelujejo v naraščajočem vrstnem redu UID, zato bi bila mejna vrednost nad neuspelim UID naslednjemu izvajanju povedala, da je neuspešno sporočilo že arhivirano, in ga ne bi nikoli ponovno poskusilo obdelati, kar je pravto namen, zaradi katerega obstaja zadržan `LastSync`. Vse nad napako se zato naslednjič ponovno prebere; to povzroči ponovno branje, a ga preverjanje duplikatov absorbe.

Kontrolna točka se ignorira in mapa se prebere v celoti, kadar ni mogoče dokazati, da velja: še ni zabeležen noben UID, še ni zabeležena UIDVALIDITY ali pa UIDVALIDITY ne ustreza več mapi. Zadnji primer pomeni, da je strežnik preštevil poštni predal, zato zabeleženi UID imenuje drugo sporočilo. Ponovno branje mape zahteva čas in ga absorbe preverjanje duplikatov; preskakanje bi povzročilo tiho izgubo pošte, zato se v vsakem dvomljivem primeru mapa prebere v celoti.

Ponudnik Graph API ne piše UID kontrolnih točk, ker Graph API nima čnothinga, čemur bi ustrezali IMAP-ovi UID-ji. Sinhronizacija M365, ki je časovno omejena ali omejena s pasovno širino, "nadaljuje" le v smislu, da se `LastSync` ne napreduje, zato naslednje izvajanje ponovno prebere celotno okno in preverjanje duplikatov absorbe prek립.

> ℹ️ Pred tem je kontrolna točka shranjevala **zavod (Date header)** zadnjega arhiviranega sporočila in ga uporabljala pri iskanju v mapi, na čem strežnik odgovarja z INTERNALDATE, kar je drugaji časovni mehanizem, ki lahko pri migrirani pošti odstopa za več let, medtem ko se sporočila obdelujejo v vrstnem redu UID, ne pa v vrstnem redu datumov. Oba neskladja bi lahko premaknila okno iskanja mimo pošte, ki še nikoli ni bila arhivirana. Isto pot se uporablja tudi, ko se sinhronizacija ustavi zaradi omejitve pasovne širine, zato je tudi ta nadaljevanje popravljeno s to spremembo.

### Veliki poštni predali in časovna omejitev {#large-mailboxes-and-the-timeout}

Prva polna sinhronizacija poštnega predala z 150.000 sporočili traja uras, časovna omejitev, ki bi bila krajša od tega, bi jo vsakič ustavila. Sinhronizacija nadaljuje od svoje kontrolne točke namesto da bi začela znova, vendar račun ne bo dosegel stanja končane, zato pa ne bo napredoval `LastSync`, dokler celotno izvajanje ne bo uspešno zaključeno. Preglej vrednost za svoje poštne predale in jo nastavite na `0`, če bi raje imeli sploh nožne časovne omejitve.

## 👀 Opazovanje sinhronizacije {#observing-the-sync}

### Stran računa odgovarja na vprašanje "kaj je naredilo zadnje izvajanje" {#the-account-page-answers-what-did-the-last-run-do}

Vsak e-poštni račun vsebuje kartico **Last Sync Run**, ki prikazuje izvajanje, ki je končano nedavno: kdaj je končalo, koliko je trahalo, koliko sporočil je obdelalo in koliko je bilo novih. Kartica ostane vidna tudi po 24-urnem obdobju shranjevanja oprav, zato ima nabiralnik, ki je bil č всего dan brez aktivnosti, še vedno odgovor — le ponovni zagon jo izbriše, pri čemer kartica to jasno navede namesto da bi pretvarjala, da je z računom vse v redu.

Ko je prišlo do napake, jo kartica navede, razvrščeno in omejeno glede na vrsto:

- **Folders that could not be read** — izvajanje mape ni uspelo kot celota. To zadržuje `LastSync`.
- **Folders the server does not have** — prijavljeno pri iskanju, zavrnjeno ob odpiranju. Običajno gre za preostale naročnine na izbrisanih mapah; to ne zadržuje `LastSync`. Poglej [Folders that are gone](#folders-that-are-gone-as-opposed-to-broken).
- **Messages that could not be archived** — z mapo, z thuso, UID in lastno besedilo strežnika.

Vsaka skupina je omejena z `MailSync:MaxIssuesPerKind` in tisto, kar ni zmelo, poročila kot "and N more", da bi preplavljanje ene vrste ne preglobilo drugih. Ko je bil `LastSync` zadržan, kartica to navede tudi v enem stavku, saj je to vprašanje, ki ga dejansko postavi zastarel časovni žig.

Seznam računov ob([[X11]]) označuje račune, na katerih je bilo zadnje izvajanje prijavilo težave, poleg časovnega žiga. Namerno le te: kljukica v vsakem vrstici bi bila hrup in bi uničila namen oznake.

- **Account Details stran**: Prikazuje trenutni `LastSync` časovni žig in aktivno opravo sinhronizacije (mapa, število obdelanih, število novih, število neuspelih). Gumb **Full Resync** se nahaja tukaj.
- **Logs**: Napredovanje sinhronizacije je zabeleženo na ravni `Information`. V Dockerju:
  ```bash
  docker compose logs -f mailarchive-app | grep -i sync
  ```
  Za naslete pri filtriranju dnevnišnikov poglej [Docker Compose Logs Guide](DockerComposeLogs.md).
- **Rate limiting**: Ko je sinhronizacija ustavljena zaradi omejitev pasovne širine, račun prikaže status "Rate-Limited" in se samodejno nadaljuje po obdobju ponastavitve. Poglej [Rate Limit Handling](RateLimitHandling.md).
- **Timeouts**: Sinhronizacija, ki jo je ustavil `MailSync:TimeoutMinutes`, prikazuje "Timed Out" in se ob naslednjem zagonu nadaljuje od svojega kontrolnega mesta. Poglej [Stopping a Sync Early](#-stopping-a-sync-early).

---
