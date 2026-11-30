# 🔄 Mail Synchronization (Quick vs. Full Sync) {#mail-synchronization-quick-vs-full-sync}

[← Nazaj na indeks dokumentacije](index.md)

## 📋 Overview {#overview}

Mail Archiver samodejno v ozadju sinhronizira vsako vklopljeno poštno sanduče prek `MailSyncBackgroundService`. Storitev izvaja kratek zbirni zmanjševni cikel (vsakih 60 s), določi, katera računa so naslednja na vrsti, in jih sinhronizira — do `MailSync:MaxConcurrentSyncs` računov hkrati znotraj enega cikla — preden ponovno načrtuje vsak račun glede na njegov lastni interval sinhronizacije. Intervale je mogoče konfigurirati globalno prek `appsettings.json` in jih prek strani Create/Edit prekлично spremeniti za posamezen račun.

Obstajata dva različna načina sinhronizacije:

| Način | Sprožilec | Obseg |
|------|--------------|-------|
| **Quick Sync** (inkrementalna) | Vsak cikel sinhronizacije (interval na račun) | Le nove/spremenjene sporočilo od zadnje uspešne sinhronizacije |
| **Full Sync** (ponovna sinhronizacija) | Nov račun, ročni gumb, `AlwaysForceFullSync` ali interval Full Sync na račun / globalno | Vsako sporočilo v vsaki mapah, ki ni izključena |

Oba načina sta varna za ponovljeno uporabo – Mail Archiver zazna duplikate in preskoči sporočila, ki so že arhivirana. E-pošta se šteje kot duplikat, ko je `MessageId` že v arhivu in se zadeva in datum pošiljanja ujemata znotraj enega dne; če je kateri koli datum neznan, se primerja le zadeva. Sinhronizacija M365 in uvoz EML/MBOX dodatno obravnavata sporočilo kot duplikat, ko se pošiljatelj, prejemniki, zadeva in čas pošiljanja ujemajo znotraj dveh sekund, kar zazna isto pošto, ki pride z različnim `MessageId` iz drugega vira.

Enodnevni obzorje je namerno izbran, saj so lahko starejši vrstki shranjeni z časovnim zamikom (timezone offset). Kompromis je ta, da se lahko pošiljatelj, ki ponovno uporablja `MessageId` za neopredeljeno zadevo **pogosteje kot enkrat na dan** (npr. opomnik vsakih nekaj ur), še vedno zamenja za duplikat: kasnejša pošta je nato izključena iz arhiviranja in, če je vklopljena funkcija delete-after-archiving, izbrisana s strežnika, ne da bi bila kdaj arhivirana. Pošte, poslane z razkorakom enega polnega dneva ali več, se vedno arhivirajo ločeno.

## 🔁 Sinoptični pregled cikla sinhronizacije {#the-sync-cycle-at-a-glance}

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

Zadnja odločitev je tista, ki šteje. `LastSync` napreduje le takrat, ko je izvajanje
končano brez neuspešnih sporočil **in** brez neuspešnih map. Zato se
poštni predal z eno nečitljivo mapo nenehno ponovno bere, namesto da bi
tiho prešel mimo nje — in zakaj izvajanje, ki se konča predčasno (timeout,
prekinitev, rate limit), povzroči ponovno branje namesto izgube pošte.

---

## ⚡ Hitra sinhronizacija (inkrementalna sinhronizacija) {#quick-sync-incremental-sync}

Hitra sinhronizacija je običajni operativni način, ki se samodejno izvaja v nastavljenem intervalu. Globalna privzeta vrednost je `MailSync:IntervalMinutes` minut (privzeto 15); vsak račun lahko to prekriči s svojo vrednostjo `SyncIntervalMinutes`, ki jo nastavite na strani Create/Edit (pustite prazno, da uporabite globalno privzeto vrednost).

### Kako deluje {#how-it-works}

1. Za vsak omogočen račun (razen računov ponudnika `IMPORT`) storitev prebere časovni žig `LastSync` računa.
2. Datumski filter je sestavljen iz `LastSync`:
   - **IMAP**: `SearchQuery.DeliveredAfter(LastSync − 12 hours)`
   - **M365 (Graph)**: `receivedDateTime ge (LastSync − 12 hours)`
3. 12-urnost prekrivanja je namerna. Ta zajame sporočila, ki jih je ponudnik dostavil po začetku prejšnje sinhronizacije, vendar s nekoliko starejšim časovnim žigom strežnika, hkrati pa omogoča tolerance pri manjših odstopanjih v času med pošiljnim strežnikom in gostiteljem Mail Archiverja. Podvojeni zapisi jih izloči preverjanje duplikatov, zato prekrivanje nikoli ne ustvari dvojnih vnosov.
4. Za vsako mapo, ki ni izključena, se filtrirani seznam sporočil pretegnen v paketi in arhivira. Obstoječa sporočila se preskočijo.
5. Ob **uspešni zaključenju** (brez neuspešnih sporočil, brez map, ki so neuspešno arhivirane kot celota, brez doseženega omejitev hızı), se `LastSync` nastavi na `DateTime.UtcNow` in naslednji cikel se začne od te točke.
6. Če se **obračilo ne uspe** pri obdelavi kakšnega sporočila ali če **ni mogoče sinhronizirati nobene mape** (glejte [Folders That Fail as a Whole](#-folders-that-fail-as-a-whole)), se `LastSync` **ne** posodobi, zato naslednji cikel ponovno poskuša z istim časovnim oknom.
7. Če je račun **omejen zaradi prevelike pogostosti zahtev** (glejte [Rate Limit Handling](RateLimitHandling.md)), se tudi `LastSync` ne spremeni in se sinhronizacija nadaljuje s kontrolno točko na nivoju posamezne mape, ko se dnevna kvota ponastavi.

### Kdaj jo vidite {#when-you-see-it}

- Samodejno, vsaj nekaj minut, za vse omogočene račune.
- Po tem, ko se zaključi začetna sinhronizacija novega računa (prvi cikel je Full Sync, glejte spodaj).
- Noben uporabniški ukrep ni potreben.

## 🗄️ Polna sinhronizacija (Resync) {#full-sync-resync}

Polna sinhronizacija ignorira filter datuma in prevzema **vsako** sporočilo iz vsakega mape, ki ni izključena, s strežnika, ne glede na starost.

### Kaj sproži polno sinhronizacijo {#what-triggers-a-full-sync}

Polna sinhronizacija se sproži vsakič, ko je `LastSync` računa nastavljen na Unix epoch (`1970-01-01T00:00:00Z`). To se zgodi v štirih situacijah:

1. **Nov račun** – Vsak nov ustvarjen IMAP ali M365 račun se začne s `LastSync = 1970-01-01`. Prvi načrtovani ciklus sinhronizacije za ta račun je zato samodejno polna sinhronizacija, ki opravi začetni uvoz arhiva.
2. **Ročni gumb "Full Resync"** – Na strani *Account Details* gumb **Full Resync** (`MailAccounts/Resync`) ponastavi `LastSync` na epoch in takoj začne sinhronizacijo v prvi bližini zahtev.
3. **`MailSync:AlwaysForceFullSync = true`** – Ko je ta konfiguracijska zastavica omogočena, servis v ozadju ponastavi `LastSync` na epoch za **vsak omogočen račun na začetku vsakega cikla sinhronizacije**. To dejansko vsak cikel spremeni v polno sinhronizacijo. To je namenjeno le za reševanje težav in ga je treba izključiti, ko je težava odpravljena, saj drastično poveča obremenitev e-poštnega strežnika in instance Mail Archiver.
4. **Interval polne sinhronizacije na račun ali globalno** – Ko ima račun nastavljen `FullSyncIntervalHours` (stran Create/Edit), ali je nastavljena globalna privzeta vrednost `MailSync:FullSyncIntervalHours` v `appsettings.json`, servis v ozadju samodejno sproži polno sinhronizacijo, ko je minilo ta interval od zadnje polne sinhronizacije računa (`LastFullSync`). Vrednost na račun ima prednost; ko ni nastavljena nobena, se ne izvaja samodejna polna sinhronizacija in ostane le ročni gumb za resync (in `AlwaysForceFullSync` zgoraj). Po tem, ko se polna sinhronizacija zaključi, se `LastFullSync` posodobi na `DateTime.UtcNow`, tako da je naslednja polna sinhronizacija načrtovana od te točke naprej.

### Obnašanje med polno sinhronizacijo {#behavior-during-a-full-sync}

- Ni uporabljen filter `DeliveredAfter` / `receivedDateTime ge …`. Od strežnika se zahteva vrnitev vseh sporočil v mapi.
- Če strežnik vrne manj rezultatov, kot jih mapa dejansko vsebuje (nekateri IMAP strežniki omejujejo število `SEARCH` rezultatov), Mail Archiver zazna neskladje in se preklopi na pridobivanje vseh `UniqueId` s številko zaporedja, da sporočila ne bi bila tiho izpuščena.
- Sporočila, ki so že v arhivu, se zaznajo kot dvojniki in preskočijo – obstoječa arhivirana kopija **ni** prepišana. Če je dvojnik najden v drugi imeni mape kot prej, se polje `FolderName` posodobi, da odraža trenutno lokacijo.
- Pri zelo velikih poštnih predalih lahko polna sinhronizacija traja več ur ali celo dni. Ko je vklopljeno sledenje pasovni širini, sinhronizacija lepo neposredno prekine ob dnevni kvoti in nadaljuje s kontrolnih točk na vsako mapo naslednji dan (glejte [Rate Limit Handling](RateLimitHandling.md)).
- `LastSync` se posodobi na `DateTime.UtcNow` šele takrat, ko se polna sinhronizacija zaključi brez neuspešnih sporočil in brez neuspešnih map, točno tako kot Quick Sync.

### Kdaj uporabiti ročno polno sinhronizacijo {#when-to-use-a-manual-full-sync}

Uporabite gumb **Full Resync**, ko:

- Spremenili ste seznam **izločenih map** računa in želite potrditi, da se arhiv ujema z izbranim izborom.
- Sumite, da v arhivu manjkajo sporočila (npr. po migraciji strežnika, izpadu ponudnika ali incidentu s časovnim pomikom).
- Premigirali ste poštni predal na drugačno pozadinsko infrastrukturo in želite preveriti celovitost.
- Želite ponovno zaznati sporočila, ki so bila premikana med mapami na strežniku.
- Mape, ki so bile prej Mail Archiverju nevidne, so ponovno postale vidne — npr. mape Outlook.com, ustvarjene prek tretjih oglasnikov, ki so bile izfiltrirane iz seznama IMAP map, dokler niso bile preimenovane prek spletnega vmesnika (glejte [Personal Microsoft Account Setup → Troubleshooting](MSA_Outlook_Setup.md#-troubleshooting)). Polna sinhronizacija je potrebna, ker Quick Sync ne bi dodal starejših sporočil v te mape.

**Ne** uporabljajte polne sinhronizacije:

- Kot običajno opravilo – poveča nepotrebno obremenitev ponudnika in vaše instance Mail Archiver.
- Za "osvežitev" vsebine sporočil ali metapodatkov – dvojniki se preskočijo, zato polna sinhronizacija ne posodobi obstoječih arhiviranih kopij. Da bi zamenjali arhivirano sporočilo, ga morate najprej izbrisati iz arhiva, nato pa izvedeti (Quick ali Full) sinhronizacijo.
- Trajno preko `AlwaysForceFullSync=true` – v produkciji to izključite. To je diagnostično stikalo, ne način delovanja.

## 🆚 Hitra vs. celovita sinhronizacija na prvi pogled {#quick-sync-vs-full-sync-at-a-glance}

| Aspekt | Hitra sinhronizacija | Celovita sinhronizacija |
|--------|-----------|-----------|
| Filter datuma | od `LastSync − 12 h` do zdaj | Brez filtra (vsa sporočila) |
| Tipičen obseg | Nekaj novih sporočil | Celotni poštni predal |
| Trajanje | Sekunde do minut | Minute do dni (odvisno od velikosti predala in omejitev ponudnika) |
| Vpliv na pasovno širino | Nizek | Visok |
| `LastSync` posodovito ob uspehu | Da | Da |
| `LastSync` posodovito ob napaki / omejitvi števila zahtev | Ne (ponovitev v naslednjem ciklu) | Ne (nadaljevanje od kontrolne točke) |
| Obdelava duplikatov | Preskoči že arhivirana sporočila | Preskoči že arhivirana sporočila |
| Sprožitev | Češček (interval na konto) | Nov račun, ročni gumb, `AlwaysForceFullSync` ali interval za celovito sinhronizacijo |
| Priporočeno za | Vsakodnevno delovanje | Prvotni uvoz in občasno preverjanje |

## ⚙️ Konfiguracija {#configuration}

Vedbehjanje sinhronizacije nadzoruje razdelek `MailSync` v `appsettings.json` (ali okoljske spremenljivke `MailSync__*` v Dockerju). Za celoten seznam parametrov poglejte [Setup.md](Setup.md).

| Nastavitev | Privzeto | Opis |
|---------|---------|-------------|
| `MailSync:IntervalMinutes` | `15` | Globalna privzeta vrednost za interval sinhronizacije na posamezno konto, v minutah. Vsak konto lahko prekriva na strani Create/Edit (pustite prazno, da uporabite to privzeto vrednost). |
| `MailSync:FullSyncIntervalHours` | _unset_ | Nepričakovana globalna privzeta vrednost za samodejne popolne ponovne sinhronizacije, v urah. Ko ni nastavljena (privzeto), se ne izvaja nobena samodejna popolna sinhronizacija, razen če je nastavena vrednost `FullSyncIntervalHours` za posamezen konto. Vrednosti za posamezne konto prekrivajo to nastavitev. |
| `MailSync:TimeoutMinutes` | `0` (none) | Čas izteka (timeout) sinhronizacije za posamezen konto. Sinhronizacija, ki traja dlje, se ustavi pri naslednji meji sporočila in nadaljuje pri naslednjem zagonu. `0` (privzeto, ali katera koli nepozitivna vrednost) pomeni brez časovnega izteka. Poglejte [Stopping a Sync Early](#-stopping-a-sync-early). |
| `MailSync:ConnectionTimeoutSeconds` | `300` | Čas izteka (timeout) IMAP povezave. |
| `MailSync:CommandTimeoutSeconds` | `600` | Čas izteka (timeout) IMAP ukazov. |
| `MailSync:AlwaysForceFullSync` | `false` | Ko je `true`, je vsak ciklus Polna sinhronizacija (Full Sync) za vse konto. **Samo za diagnostiko – v produkciji ob tem držite izključeno.** |
| `MailSync:IgnoreSelfSignedCert` | `false` | Sprejemi samodejan podpisane TLS certifikate (nepričneva korenina, nepopolna veriga) in neskladja z imena gostitelja za IMAP povezave — npr. Proton Bridge, katere certifikat je izdan za `127.0.0.1`. Druge težave z verigo, kot so zastareli certifikati, so še vedno zavrnjene. |
| `MailSync:MaxConcurrentSyncs` | `1` | Koliko sinhronizacij kontov lahko teče hkrati. Vrstice se ponovno napolnijo, ko postanejo prosti, poglejte [How accounts are scheduled](#-how-accounts-are-scheduled). `1` ohranja sinhronizacije zaporedne; povečajte, da bi jih izvedli hkrati — upoštevajte omejitve hitrosti ponudnika in lokalno porabo virov. |
| `MailSync:InterAccountDelaySeconds` | `0` | Nepričakovana zakasnitev v sekundah, ki se uporabi ob koncu vsake naloge sinhronizacije konta. Uporabno za izogibanje kratkim udarcem ob zagonu, ko je `MaxConcurrentSyncs > 1`. `0` to izključi. |
| `MailSync:MaxIssuesPerKind` | `20` | Koliko težav vsakega tipo zaporedna naloga sinhronizacije zapomni za stran konta — neuspešni klasörji, manjkajoči klasörji in neuspešna sporočila se štejejo posebej. Vse z beyond se šteje, ne pa shranjuje. `0` izključi podrobnosti in pusti le števalnike. |
| `MailSync:GlobalExcludedFolders` | _empty_ | Klasörji, izključeni iz sinhronizacije za vsak konto, kot dodatek k lastnemu seznamu vsakega konta. Poglejte [Excluded Folders](#-excluded-folders) spodaj. |
| `MailSync:ExcludeSubfolders` | `false` | Ali vpis za izključitev pokriva tudi klasörje pod tistim, ki ga navaja, v obeh seznamih. Poglejte [Excluded Folders](#-excluded-folders) spodaj. |

> 💡 Tako navadni interval sinhronizacije kot interval popolne sinhronizacije lahko prekrijeta za posamezen konto na strani **Create/Edit Mail Account**. Polja za posamezne konto pustite prazna, da se vrnete na zgoraj navedene globalne privzete vrednosti. Če želite konto popolnoma odstraniti iz načrtovalnika, ga onemogočite (izklopite *Enabled* na strani Account Details).

---

## 🚫 Izključeni mapi {#excluded-folders}

Mapi lahko izključite iz sinhronizacije na dveh mestih in ta dva mesta sta **nadstępna**: mapa se preskoči, če ustreza **katere koli** od obeh seznamov. Noben seznam ne more ponovno vključiti tistega, kar je izključil drugi, zato lahko dodajanje vnosov kadarkoli le odstrani mape iz sinhronizacije.

| Vir | Obseg | Kje |
|--------|-------|-------|
| Seznam izključitev računov | En račun | stran *Create/Edit Mail Account* |
| `MailSync:GlobalExcludedFolders` | Vsak račun v namestitvi | `appsettings.json` ali `MailSync__GlobalExcludedFolders__<n>` |

Globalni seznam je **samodejno prazen**, zato se namestitev, ki ga nikoli ne konfigurira, obnašatočno tako kot prej. Obstaja za primer, ko se iz istega strežnika uvozi veliko poštovnih predalov in je alternativa vzdrževanje identičnega seznama izključitev pri vsakem posameznem računu.

Oba seznama uporabljata iste pravila ujemanja, zato se ne morejo odstopiti drug od drugega:

1. natančno ujemanje s polno potjo mape (`INBOX/Drafts`);
2. natančno ujemanje z imenom same mape (`Drafts`), kar zajame vnos, vtipkan kot kratko ime, ko strežnik poroča pot s predponom;
3. ujemanje z končnico poti, ki zajema različice ločilnikov — `Drafts` ustreza tudi `INBOX.Drafts` in `INBOX/Drafts` — ter imena s predponami strežnika, kot je `[Provider]/Drafts`;
4. vse pod mapo, ki jo vnos navaja, zato `Archive` pokriva tudi `Archive/Team` in `INBOX.Archive.Team`, kadar je `MailSync:ExcludeSubfolders` omogočeno (samodejno je izклюčeno, kar ustreza vedenju, preden je ta možnost obstajala). Nastavite na `true`, da izključite celoten drevesni strukturo poštnega predala tako, da navedete njegovo korenino namesto vsake mape v njej; s privzeto nastavitvijo vnos ustreza le tisti mapi, ki jo navaja.

Vsa primerjavanja so neobzirna glede velikih in malih črk. Pravilo za končnico polne poti je usmerjeno na ločilnik poti, zato `Archive` ne vključuje mape z imenom `ArchiveWeek`. Primerjavo imen ni mogoče usmeriti na isti način: kratki vnos ustreza tudi poljubni mapi, katere ime **se končuje** z njim, zato `Archive` vključuje mapo z imenom `OldArchive`. Če želite izključiti natančno eno mapo med similarly poimenovanimi, vnesite njeno polno pot.

Pravilo 4 je usmerjeno na ločilnik na način, kot je pravilo 3, zato zajema celotne mape in nikoli le dela imena: `Archive` pokriva `Archive/Team`, medtem ko mapa z imenom `Team Archive Review` ostane v sinhronizaciji. Predniki se primerjajo le po poti, zato se neusmerjeno primerjavo imen ne prenaša na zameznike mape. `.` šteje kot ločilnik kadarkoli se pojavi, kar pomeni, da se na strežniku, ki uporablja `/` za ločitev, mapa na najvišji ravni, ki je dobesedno poimenovana `Archive.ics`, prebere kot da se nahaja pod `Archive`.

**Nobeno ime mape ni izključeno samodejno.** To, katera imena je vredno navesti, je odvisno izključno od strežnika in njegovega jezika — drevesna struktura poštnega predala, ki vključuje tudi mape za koledar, kontakte, naloge in opombe, je pogost razlog za uporabo tega, vendar Mail Archiver tega ne predpostavlja. Za primer konfiguracije si oglejte [Setup.md](Setup.md).

S spremembo poljubnega seznama ne odstranite ničesar, kar je že arhivirano. Po tem izvedite [Full Sync](#-full-sync-resync), če želite potrditi, da se arhiv ujema z trenutno izbiro.

Izključitev se uporablja povsod, kjer se prebere seznam map, ne le pri arhiviranju: izključena mapa je preskočena tudi pri fazi brisanja na strani strežnika (glejte spodaj), zato vnos ščiti mapo tudi na strežniku.

## 🗑️ Brisanje na strani strežnika med sinhronizacijo {#server-side-deletion-during-sync}

Če ima račun konfiguriran `DeleteAfterDays` (> 0), Mail Archiver po vsaki sinhronizaciji iz **poštovnega strežnika** izbriše sporočila, ki so starejša od konfiguriranega praga:

- **IMAP**: `SearchQuery.SentBefore(now − DeleteAfterDays)` po mapi, nato expunge.
- **M365 (Graph)**: `receivedDateTime lt (now − DeleteAfterDays)` po mapi, nato delete.

Arhivirane kopije v Mail Archiver na to **niso** vplivne – z rezanjem se spremeni le nabiralnik na strani strežnika. Mapi na seznamu izključitev ([Excluded Folders](#-excluded-folders)) ta fazo brisanja preskoči in jih na strežniku pusti nedotaknjene. Za lokalni prot|_{\|}retencijski prot|_{\|} za nadzor nad tem, koliko časa so arhivirane kopije shranjene, poglejte [Retention Policies](RetentionPolicies.md).

---

## 🛟 Obnavljanje sporočil, ki jih strežnik prijavi kot manjkajoča {#recovering-messages-the-server-reports-as-missing}

Nekateri strežniki zavrnejo sporočilo prek običajnega UID fetch postopka, vendar še vrnejo uporabljiv MIME dokument za navaden `BODY[]` fetch. To je bilo opazilo na starejših on-premises Exchange sistemih, kjer fetch ne uspe:

```
MailKit.MessageNotFoundException: The IMAP server did not return the requested message.
```

Brez nadomestnega postopka (fallback) se takšno sporočilo šteje kot neuspešno e-poštno sporočilo, in ker se `LastSync` ne napreduje, dokler ima račun napake, račun ob vsakem zagonu ponovno bere ista sporočila in nikoli ne naredi napredka.

**Kaj Mail Archiver naredi:** natančno en dodatni poskus fetch za ta UID, in to le v primeru te specifične napake. Te težave z avtentikacijo, izguba povezave, omejevanje (throttling) in napake pri razlaganju (parse errors) niso vplivane, obstoječe vedenje za začasne ponovni poskuse (transient-retry) pa ostaja nespremenjeno. Poskus je samo za branje: nobena sporočilo ni označeno kot prebrano, nobena zastavica (flag) ni spremenjena, nič ni premaknuto ali izbrisano. Šteje za uspešno le, če so raw podatki dejansko prispeli **in** razloženi kot MIME sporočilo — vse pod to ostane neuspešno e-poštno sporočilo. Obnovljena sporočila nato sledijo običajni poti arhiviranja, vključno s preverjanjem podvojenih sporočil, tako da ponovni polni sinhronizacija (full sync) ne arhivira sporočil dvakrat.

**Predstavniki napak ponudnika:** tisto, kar vrne strežnik, pogosto ni originalno sporočilo, temveč dokument, ki ga je ponudnik generiral namesto njega, na primer:

```
Subject: Retrieval using the IMAP4 protocol failed for the following message: 270198
From: Microsoft Exchange Server 2010

The server couldn't retrieve the following message: ...
```

To se arhivira točno tako, kot je bilo prejeto, in se nikoli ne prepisuje v pošiljatelja, zadevo (subject) ali telo, ki je citirano znotraj njega. Mail Archiver ne more obnoviti vsebine, ki je sam ponudnik zavrnil pretvorbo v MIME; tisto, kar ohrani, je najboljša predstavitev, ki jo lahko strežnik razpolože, plus dejstvo, da je prišlo samo nadomestno besedilo (placeholder). Vsako od njih je zabeleženo na ravni `Warning` z računom, mapo, UID in zadevo.

**Ko je nadomestni postopek prazen**, sporočilo ostane neuspešno e-poštno sporočilo, točno kot prej, in poskus je zabeležen na `Warning` namesto da bi mimo 지나л — neizbrano sporočilo nikoli ne sme izgledati kot arhivirano. Če bi se strežnik kdaj vedno obnašal tako, je dokumentiran naslednji korak, da se fetchujejo `BODY.PEEK[HEADER]` in `BODY.PEEK[TEXT]` ločeno in ju sestavi v en MIME dokument. To je resnično drugačna zahteva, kjer je trenutni fallback ista zahteva, le drugače prebrana. To je namerno neimplementirano: zahteva drugi krog komunikacije na sporočilo in dodaja stanje "zavodba prišla, besedilo ni", ki ga je treba definirati, pri nobenem strežniku, ki smo ga do sedaj videli, pa to ni potrebno.

Oba številčna vrednosti sta vidni v vrstici dnevnika za dokončanje računa:

```
Sync completed for account: Example. New: 0, Failed: 0, Deleted: 0, Recovered: 25, Provider placeholders: 25, Failed folders: 0
```

`Recovered` šteje sporočila, ki jih je fallback rešil; `Provider placeholders` je podskupina tistih, ki so se izkazala za dokumente napak, ki jih je generiral ponudnik. `Failed: 0` skupaj z njimi je bistvo funkcije — račun več ni blokiran.

## 📁 Mapi, ki neuspešno delujejo kot celota {#folders-that-fail-as-a-whole}

Sporočilo lahko neuspešno obdelava samo po sebi, mapa pa lahko neuspešno deluje kot celota — strežnik jo navede, odpiranje ali iskanje v njej pa povzroči napako. Nekateri strežniki objavljajo mape prek `LIST`/`LSUB`, ki nato odgovorijo `NO ... doesn't exist` na `EXAMINE`.

Ti številci se štejejo ločeno, en za vsako mapo:

```
Sync completed for account: Example. New: 120, Failed: 0, Deleted: 0, Recovered: 0, Provider placeholders: 0, Failed folders: 2
```

`Failed folders: 2` pomeni, da dve mapi sploh nista mogli biti sinhronizirani. To **ne** pomeni, da je neko določeno sporočilo neuspešno — ko mape ni mogoče odpreti, o sporočilih v njej ni nič znano, zato nobena številka neuspešnih sporočil ne bi bila resnična.

**Zakaj je to ločen števec.** Neuspeh na ravni mape je bil nekoč zabeležen kot neuspešna *sporočila*, in to v številih toliko, kolikor jih je bilo v tej mapi do tistega trenutka obdelanih. Ta številka je bila izmišljena in je prepišala dejanske neuspehe posameznih sporočil v mapi. Ena nedostopna mapa je lahko zato poročala o stesmerkrat neuspešnih sporočilih, ki so bila v resnici arhivirana popolnoma pravilno.

**Vpliv na `LastSync`, neopazen.** Mapa, ki je neuspešno delovala kot celota, še vedno preprečuje napredovanje `LastSync`, prav tako kot je bilo, ko je bila štejena kot neuspešna sporočila. Zamenilo se je le poročanje, ne pa vedenje: račun še vedno poskuša ponovno obdelati isto obdobje v naslednjem ciklu. To je namerno — inkrementalna sinhronizacija, ki bi prešla mimo mape, ki je nikoli ne uspela prebrati, se ne bi nikoli vrnila po pošti, ki je v njej.

Oba številčna vrednosti sta vidni na ravni `Information`, opozorilo, ki ju imenuje, pa se izda vsakič, ko je `LastSync` zadržan:

```
Not updating LastSync for account Example: 0 failed emails, 2 folders that could not be synced at all
```

### Mape, ki so izginile, v nasprotju z okvarjenimi {#folders-that-are-gone-as-opposed-to-broken}

Mapa, ki jo strežnik navede in nato zavrne odpiranje, ni samodejno neuspeh. Najpogostejši razlog sploh ni napaka: RFC 3501 strežniku ne dovoljuje odstraniti imena iz seznama naročnikov, ko je poštni predal, ki se skriva za njim, izbrisan, zato je mapa, kateri se je nekdo nekoč naročil v IMAP klientu, še vedno navedena v `LSUB` čez leta. Iskanje map izvaja unija `LIST` in `LSUB`, zato ta imena dosežejo sinhronizacijo in `EXAMINE` nato odgovori na `NO ... doesn't exist`.

To je odgovor, ne pa napaka. Ničesar ni treba ponovno poskušati in ničesar ni treba obnavljati, zato se to šteje ločeno in **ne** zadržuje `LastSync`:

```
Sync completed for account: Example. New: 120, Failed: 0, ..., Failed folders: 0, Missing folders: 16
```

Če bi to štejemo kot neuspeh, bi se račun trajno ustavil, saj mapa, ki ne obstaja, nikoli ne bo znova začela obstajati. To je pravto tisto, kar se je zgodilo pri poštnem predalu s 16 zastarelim naročniki: račun je prenehal napredovati `LastSync` in se samega ni mogel obnoviti.

Vse ostalo ostane neuspeh in še naprej zadržuje račun — ni dovoljenja, prekinjena povezava, omejevanje h速度 (throttling), napaka strežnika. Ti lahko uspejo pri naslednjem zagonu.

`Missing folders: N` je vredno obdelati, čeprav je neškodljivo: to pomeni, da poštni predal vsebuje naročnike na mape, ki ne obstajajo. Čiščenje teh naročnikov je `UNSUBSCRIBE` na ime, opravljeno z katerimkoli IMAP klientom, sinhronizacija pa to namerno **ne** izvaja — arhivator ne sme spreminjati poštnega predala, ki ga bere.

Samo IMAP. Microsoft Graph navaja mape prek API, kjer izbrana mapa preprosto ni vrnjena, zato v tem primeru situacija ne lahko nastane.

Velja za oba ponudnika, IMAP in M365 (Graph).

---

## 🗓️ Kako so računi načrtovani {#how-accounts-are-scheduled}

V ozadju se vsako minuto odvzema "tick". Naloži omogočene račune, izračuna, kateri so primerni za sinhronizacijo, in začne toliko njih, kolikor je prostih prostora za sinhronizacijo: skupaj `MailSync:MaxConcurrentSyncs`.
Ne čaka na sinhronizacije, ki jih začne. Vse, kar ne gre v prost prostor, ostane za naslednji "tick", ki ponovno odloča od začetka.

Naslednji zagon vsakega računa je načrtovan, ko se njegova sinhronizacija **konča**, od tistega trenutka plus njegov interval.
Račun, čija sinhronizacija traja dlje od njegovega intervala, je torej primeren za ponovni zagon takoj ko je končal, vendar nikoli dvakrat hkrati: račun, ki že teče, se preskoči, ne pa vstavi v vrsto.

Ko je primernih več računov, kot je na voljo prostih prostorov, **najprej gre tisti, ki najbolj zamuja**. Ob enakih vrednostih se odloči po id računa, da se zaostali nalogi obdelajo na ponovljiv način.

Končana sinhronizacija takoj zbudi načrtovalnik, tako da zanka ne čaka na svoj minutni interval, ko se je že osvodil prostor: zaostali nalogi se obdelajo zaporedno tudi pri `MaxConcurrentSyncs: 1`, prav tako kot je delal stari zbirni zagon, medtem ko je minutni čas le najdaljši razmak med dvema pregledoma seznama računov.

Pri več kot enem prostoru razmislite o nastavitvi `MailSync:TimeoutMinutes`, ki je privzeto `0` (brez časovnega omejitve). Sinhronizacija ohranja svoj prostor tako dolgo, dokler teče, zato lahko en sam račun, ki trajno ne napreduje, trajno zmanjša število prostih prostorov za vse ostale. Časovna omejitev (timeout) takšno delovanje prekine kot pavzo, ki ohranja svoje kontrolne točke, prostor pa postane ponovno na voljo pri naslednjem "ticku".

> ℹ️ Pred tem je "tick" zbral vse primerne račune in čakal na vse njih, preden bi ponovno pogledal seznam. Zato je en velik poštni predal zadržal vse ostale račune tako dolgo, dokler je tekel: prostori so se osvobodili, vendar ničesar ni bilo ponovno ocenjeno, dokler se zadnji ni končal, zato je bila namestitev z `MaxConcurrentSyncs: 10` in enim šesturnim poštni predalom dejansko sinhronizirana vse na šesturnem intervalu. Računi, ki se hitro končajo, se zdaj držijo svojega intervala, ne glede na to, kaj drugega teče.

Ob ustavljanju storitev čaka do 30 sekund na še tekoče sinhronizacije, namesto da bi proces ugasnila med odprto IMAP sesijo. Te niso prekličane; za informacije o tem, kaj sinhronizacijo dejansko ustavi, poglejte [Stopping a Sync Early](#-stopping-a-sync-early).

## ⏹️ Prečasna ustavitev sinhronizacije {#stopping-a-sync-early}

Vzemeljena sinhronizacija se ustavi, še preden obdelava vse mapi, iz natanko dveh razlogov: nekdo
prekliče opravilo na strani **Jobs**, ali pa poteče `MailSync:TimeoutMinutes` računa. Oba razloga se
preverita v treh točkah: pred vsako mapo, pred vsako paketo in pred vsakim posameznim sporočilom,
tako da ni treba čakati, da se konča velika mapa.

Časovni omejitev (timeout) velja **le za načrtovane sinhronizacije**. Sinhronizacija, zagnana iz uporabniškega vmesnika,
akcija "Sync now" ali popolna ponovna sinhronizacija, teče brez časovne omejitve, zato dolga ročna sinhronizacija
nikoli ne pride prekrajšana.

Ti dve načini opravilo končata na drugačen način, kar je pomembno:

| | Status opravila | `LastSync` | Checkpoints | Retention passes |
|---|---|---|---|---|
| Prekličano iz UI | `Failed`, z "Job was cancelled" | ni napredovalo | ohranjeno | preskočeno |
| Potečla časovna omejitev sinhronizacije | `Timed Out` | ni napredovalo | ohranjeno | preskočeno |

Časovna omejitev je **pavza, ne napaka**. Sinhronizacija se ustavi tam, kjer je, ohrani tisto, kar je arhivirala,
pusti `LastSync` nedotaknjeno in preskoči preverjanja za zadrževanje (retention passes) na strani strežnika in lokalno,
saj bi njihovo izvajanje uničilo namen omejitve trajanja. Naslednje načrtovano izvajanje nadaljuje od kontrolne točke (checkpoint).

### Checkpoints {#checkpoints}

Napredovanje se beleži za vsak račun in mapo v `mail_archiver.SyncCheckpoints`: UID zadnjega
arhiviranega sporočila v tej mapi, skupaj z UIDVALIDITY mape v tistem trenutku. Vsaka
instalacija jih zapisuje; prej so bili povezani s `BandwidthTracking:Enabled`, kar je pomenilo,
da je lahko prekinjena sinhronizacija nadaljevala le tam, kjer je bila ta nepovezana funkcija vklopljena.
Kontrolne točke se ponovno zavbrjo takoj, ko račun konča brez napak.

Ponovno zagnana mapa izvaja **točno isto iskanje**, kot bi izvajala brez kontrolne točke.
UID-ji na mejni vrednosti ali pod njo so po tem iztaknjeni iz rezultata, tako da se okno iskanja
nikoli ne premakne in nobena sporočila ne pade iz njega.

Mejna vrednost (watermark) ne napreduje več takoj, ko napaka nastane pri sporočilu v tej mapi.
Sporočila se obdelujejo v naraščajočem vrstnem redu UID, zato bi mejna vrednost nad neuspelim UID
naslednjem izvajanju povedala, da je neuspešno sporočilo že arhivirano, in ga ne bi nikoli ponovno poskusilo,
kar je pravto tisto, česar se zadržana `LastSync` trdi, da bi preprečila. Vse nad napako se zato naslednjič
ponovno prebere; to povzroči ponovno branje, a ga preverjanje duplikatov absorbe.

Kontrolna točka se ignorira in mapa se prebere v celoti, kadar ni mogoče dokazati, da velja:
še ni zabeležen noben UID, še ni zabeležen UIDVALIDITY ali pa UIDVALIDITY ne ustreza več mapi.
Zadnji primer pomeni, da je strežnik preštevil poštni predal, zato zabeleženi UID imenuje drugo sporočilo.
Ponovno branje mape zahteva čas in ga absorbe preverjanje duplikatov; preskakanje bi povzročilo tiho izgubo pošte,
zato vsak sumljiv primer prebere v celoti.

Ponudnik Graph API ne piše UID kontrolnih točk, ker Graph API nima čeznika za
IMAP-ove UID-je. Sinhronizacija M365 s časovno omejitvijo ali omejenimi pasovino ne "nadaljuje" le v smislu, da `LastSync` ni
napredovalo, zato naslednje izvajanje ponovno prebere celotno okno in preverjanje duplikatov absorbe prek립.

> ℹ️ Prej je kontrolna točka shranjevala **zavod (Date header)** zadnjega arhiviranega sporočila in ga
> posredovala v iskanje mape, na katere strežnik odgovori z INTERNALDATE, kar je drugaji časovni mehanizem,
> ki lahko pri premešani pošti odstopa za leta, medtem ko so sporočila procesirana v vrstnem redu UID, ne v vrstnem redu datumov.
> Oba neskladja bi lahko premaknila okno iskanja mimo pošte, ki še nikoli ni bila arhivirana. Isto pot
> se uporablja tudi, ko se sinhronizacija ustavi zaradi omejitve pasovine, zato je tudi to nadaljevanje popravljeno s to spremembo.

### Veliki poštni predali in časovna omejitev {#large-mailboxes-and-the-timeout}

Prva popolna sinhronizacija poštnega predala z 150.000 sporočili traja uras, časovna omejitev, ki bi bila krajša od tega,
bi jo vsakič ustavila. Nadaljuje od svoje kontrolne točke namesto ponovnega začetka, vendar
račun ne bo dosegel stanja končano, zato ne bo napredoval z `LastSync`, dokler eno izvajanje ne bo uspešno končalo.
Preglej vrednost za svoje poštne predale in jo nastavite na `0`, če želite, da časovne omejitve sploh ne bo.

---

## 👀 Opazovanje sinhronizacije {#observing-the-sync}

### Stran računa odgovarja na vprašanje "kaj je naredil zadnji zagon" {#the-account-page-answers-what-did-the-last-run-do}

Vsak e-poštni račun vsebuje kartico **Last Sync Run**, ki prikazuje zadnji končan izveden zagon: kdaj se je končal, koliko je trajal, koliko sporočil je obdelal in koliko je bilo novih. Kartica ostane tudi po 24-urnem obdobju shranjevanja opravil, zato ima poštni predal, ki je bil ves dan mirujoč, še vedno odgovor — le ponovni zagon jo izbriše, in kartica to jasno pove, namesto da bi pretvarjala, da je z računom vse v redu.

Ko pride do težav, jih kartica navede, razvrščene in razdeljene po vrstah:

- **Folders that could not be read** — dejavnost mape kot enote je bila neuspešna. To zadržuje `LastSync`.
- **Folders the server does not have** — prijavljeno med iskanjem, zavrnjeno ob odpiranju. Običajno gre za preostale naročnine na izbrisanih mapah; to ne zadržuje `LastSync`. Poglejte [Folders that are gone](#folders-that-are-gone-as-opposed-to-broken).
- **Messages that could not be archived** — s prikazom mape, zadeve, UID in lastno besedilo strežnika.

Vsaka skupina je omejena z `MailSync:MaxIssuesPerKind` in neustrezne primere priporoča kot "and N more", da množica ene vrste ne bi prikrila drugih. Ko je bil `LastSync` zadržan, kartica to prav tako navede v enem stavku, saj je to vprašanje, ki ga dejansko postavi zastarel časovni žig.

Seznam računov ob časovnem žigu označi račune, pri katerih je zadnji zagon prijavil težave. Namerno le te: kljukica v vsakem vrstici bi bila le hrup in bi izničila namen oznake.

- **Account Details page**: Prikazuje trenutni časovni žig `LastSync` in aktivno opravilo za sinhronizacijo (mapa, število obdelanih, število novih, število neuspešnih). Gumb **Full Resync** se nahaja tukaj.
- **Logs**: Napredovanje sinhronizacije je zabeleženo na ravni `Information`. V Dockerju:
  ```bash
  docker compose logs -f mailarchive-app | grep -i sync
  ```
  Za naslove o filtriranju dnevniških zapisov poglejte [Docker Compose Logs Guide](DockerComposeLogs.md).
- **Rate limiting**: Ko je sinhronizacija ustavljena zaradi omejitve pasovne širine, račun prikaže status "Rate-Limited" in se po obdobju ponastavitve samodejno nadaljuje. Poglejte [Rate Limit Handling](RateLimitHandling.md).
- **Timeouts**: Sinhronizacija, ki jo je ustavil `MailSync:TimeoutMinutes`, prikazuje "Timed Out" in se ob naslednjem zagonu nadaljuje od svojega kontrolnega točke. Poglejte [Stopping a Sync Early](#-stopping-a-sync-early).

---
