# 📤 Date-Windowed Offload {#date-windowed-offload}

[← Naz dokumentacijski indeks](index.md)

## 📋 Pregled {#overview}

Offload doda arhivirano pošto je od presežnika (cutoff) v drug poštni predal in vsi starejše e-poštne sporočilo pusti v arhivu. Uporablja se za migracije, kjer bi nov poštni predal moral vsebovati le nedavne e-poštne sporočile, medtem ko bi bila polna zgodovina še vedno dostopna prek Mail Archiverja.

Od [Copy All Emails to Another Mailbox](MailboxMigration.md) se razlikuje na pet načinov:

| | Copy All Emails | Offload |
|---|---|---|
| Datumski filter | nobena, vse ali nič | presežnik, z možnostjo zgornje meje |
| Ponovljivost | ne, ponovno doda vse | da, preskoči tisto, kar cilj že vsebuje |
| Izključitve mapov | ne | da, konfigurabilno |
| Preimenovanje mapov | ne | da, konfigurabilno |
| Predogled | ne | poročilo o suh (dry run) po mapah brez pisanja |

Offload vedno samo dodaja v cilj. Nikoli ne izbriše ničesar iz arhivu in nikoli ne posega v izvorni poštni predal.

## 🔁 Ponovitev teka je varna {#repeating-a-run-is-safe}

Pred prvim dodajanjem se celoten ciljni poštni predal indeksira in vsako sporočilo se preveri z njim. Ponovljen tek torej ne doda ničesar, kar je že prispelo, temveč kot že prisotno to poroji. To ima tri praktične posledice:

- Prekinjen tek se obnovi preprosto z ponovnim zagonom.
- Končan tek je mogoče ponoviti kot preverjalni prehod. Praven rezultat je, da ni nič dodano in vse že prisotno.
- Sporočila, izbrisana v cilju, se ob naslednjem teku vrnitve, ker jih ni več v indeksu.

O tem, ali je sporočilo že prisotno, odločata dva kriterija v tem vrstnem redu:

1. **Message-ID**, normaliziran, skupaj z zadevo (subject) in datumom pošiljanja. Datuma se mora ujemati z razliko do enega dne; če nobena stran nima uporabnega datuma, se primerja le zadeva. To opravi skoraj vse delo. Kot pri sinhronizaciji, lahko pošiljatelj, ki ponovno uporabi `MessageId` za nespremenjeno zadevo več kot enkrat na dan, še vedno šteje kot prisoten, v tem primeru pa e-pošta ni dodana v ciljni poštni predal.
2. **Prstilo (fingerprint)** po pošiljatelju, prejemnikih, zadevi in času pošiljanja z razliko v dveh sekundah. To zajema sporočila, katerih shranjen Message-ID je manjkajoč ali neveljaven. Takih sporočil ni mogoče sploh obnoviti z njihovo izvirno Message-ID, zato bi brez tega drugega kriterija na vsakem samostojnem teku prišlo do dvojnikov.

Zadatak poroča, koliko ujemanj je prišlo iz prstila posebej, ker je to kriterij, ki bi lahko tiho zaviód.

## ⚙️ Konfiguracija {#configuration}

Novi razdelek `Offload` z privzetimi vrednostmi, ki ponazarajo prejšnje vedenje:

```json
"Offload": {
  "MaxConcurrentJobs": 1,
  "PrefetchMaxMessages": 500000,
  "ExcludedSourceFolders": [],
  "FolderRenameMap": {},
  "MarkAsSeen": true
}
```

| Ključ | Privzeto | Namen |
|---|---|---|
| `MaxConcurrentJobs` | `1` | Koliko oprav offload oprav zažen lahko teče hkrati. Ena ohranja strogo serijsko vedenje, ki ga je vrstica oprav (job queue) vedno imela. Ne glede na to vrednost pa teče največ en zadatak na ciljni poštni predal. |
| `PrefetchMaxMessages` | `500000` | Zgornja meja, koliko sporočil je indeksiran iz ciljnega poštnega predala. Nad tem se preverjanje dvojnikov zožoli na eno mapo in se zabeleži, da je to storilo. |
| `ExcludedSourceFolders` | empty | Izvorni mapi, ki se nikoli ne offloadujejo. Ust匹配ano pred preimenovanjem in zajema podmape. |
| `FolderRenameMap` | empty | Prepiše začetne dele poti izvorne mape. |
| `MarkAsSeen` | `true` | Ali je dodana e-pošta označena kot prebrana. |

Obeh nastavitvah map je namerno pustiti prazni. Prepisovanje ali izbrisanje mapes brez vprašanja bi presenetilo vsakogar, ki že uporablja pot za obnovo (restore), zato z zagonom brez konfiguracije migrira vse, vključno s spam mapami, in ustvari niz drugo set posebnih map poleg tistih v cilju.

### Izključitve in preimenovanje map {#folder-exclusions-and-renaming}

Za migracijo iz Exchange v Dovecot sta dva nastavitva običajno takšna:

```json
"ExcludedSourceFolders": ["Junk E-Mail", "Deleted Items"],
"FolderRenameMap": {
  "Sent Items": "Sent",
  "Deleted Items": "Trash",
  "Junk E-Mail": "Junk"
}
```

Brez zemljega za preimenovanje (rename map) vsak migriran poštni predal konča z obema `Sent` in `Sent Items`, ker Dovecot predhodno ustvari svoje posebne mape (special-use folders).

O tem, kako se te uporabijo, je dobro vedeti štiri stvari, ker je vsaka od njih način za presenečenje:

1. **Izključki se najprej ujemajo** z izvirnim imenom. Če bi se preimenovanje zgodilo najprej, se izključitev za `Deleted Items` nikoli ne bi izpolnila, ko bi že postala `Trash`.
2. **Preimenovanje prepiše najdaljšo ujemajočo pot prefix**, na mejah segmentov. Če se `Sent Items` spremeni v `Sent`, to spremeni tudi `Sent Items/2019` v `Sent/2019` in pusti `Sent Items Archive` brez sprememb.
3. **Ujemanje je neobčinkljivo (case insensitive)**, obeh `/` in `\` pa sta štejeta kot ločevalce.
4. **Dve izvorni mapi lahko zatanj na en ciljni map.** Če se `Sent Items` in `Sent` obe spremenita v `Sent`, je to v redu in ne odpre ciljne mape dvakrat.

Sprememba zemlje za preimenovanje med dve zagoni ne ustvari dvojnikov, ker preverjanje dvojnikov pokriva celoten ciljni poštni predal namesto ene razpoložljive mape.

## 🖥️ Zagon iz uporabniškega vmesnika {#running-it-from-the-interface}

Na podrobni strani računa **Offload to Another Mailbox** odpre obrazec z ciljnim poštnim predalom, ciljno korensko mapo, možnostjo ohranjanja strukture map, časovnim oknom, stikalom za suh zagon (dry run) in možnostjo označevanja dodane e-pošte kot prebrane. Konfigurirane izključitve in zemlje za preimenovanje so prikazane samo za branje, zato zagon nikoli ni presenečenje.

Zadatak se doda v vrstico in njegov napredek ter poročilo po mapah sta vidna na strani statusa oprav (job status page) in pod **Jobs**. Poročilo po mapah navaja izvorne mape, zato je vidno le uporabniku, ki je začel zadatak, in administratorjem.

Ciljni poštni predal je lahko onemogočen IMAP račun, npr. za zagotavljanje cilja migracije, preden postane operativen; zagon ne bo uspeven ob povezavi, če je cilj nedosegljiv. Računi Microsoft 365 ne morejo biti cilji za offload; pot za obnovo Graph ostaja nespremenjena.

### Kdo lahko ga izvaja {#who-may-run-it}

Administratorji lahko izvajajo offload med katerimkoli dve računoma. Samoupravnik (self-manager) lahko izvaja offload **le med računi, ki so mu dodeljeni**, na obeh straneh: na viru, ker je stran računa že omejena na ta način, in na cilju, ker je seznam ciljev omejen na isti nabor in se zahteva ponovno preveri ob začetku opravila. Samoupravnik z enim dodeljenim računom zato nima primernega cilja in je o tem obveščen.

Omejitev (scoping) prihaja iz `IAccountAccessResolver`, istega resolverja, ki ga uporabljata REST API in MCP strežnik, zato obstaja ena definicija o tem, kdo lahko uporablja kateri poštni predal. Odločitev sama z Lastnika v `OffloadTargetEligibility`, ki kličeta tako seznam ciljev kot preverjanje zahtev, zato se ne more razlikovati med tem, kar ponuja obrazec in kar strežnik sprejema.

## ⌨️ Zagon iz ukazne linije {#running-it-from-the-command-line}

```bash
docker compose exec mailarchive-app dotnet MailArchiver.dll \
  --offload --source-account-id 3 --target-account-id 7 \
  --since 2025-08-01 \
  [--until 2026-08-01] [--target-folder INBOX] \
  [--preserve-folders] [--dry-run] [--no-mark-seen]
```

| Argument | Pomen |
|---|---|
| `--source-account-id` | Račun, iz katerega se bere arhivirana e-pošta. Obvezno. |
| `--target-account-id` | IMAP račun, kamor se dodaja. Obvezno, in mora se razlikovati od izvora. |
| `--since` | Vključena spodnja meja datuma pošiljanja, `YYYY-MM-DD`. Obvezno. |
| `--until` | Fakultativna vključena zgornja meja. |
| `--target-folder` | Korenska mapa v ciljnem poštnem predalu. Privzeto je `INBOX`. |
| `--preserve-folders` | Ponovno ustvari strukturo izvornih map pod korenino. |
| `--dry-run` | Poroči, kaj bi se zgodilo, ne doda pa ničesar. |
| `--no-mark-seen` | Dodaj brez oznake Seen. |

Exit kodi:

| Koda | Pomen |
|---|---|
| `0` | Vse je bilo dodano ali je že prisotno. |
| `1` | Vsaj eno sporočilo je bilo neuspešno ali pa je sam tek neuspešen. |
| `2` | Klic je bil napačen: napačni ali manjkajoči argumenti, neznan račun, cilj ni IMAP, vir je enak cilju. |

En klic obravnava en poštni predal, kar omogoča programsko upravljanje celotne flote poštnih predal iz CSV datoteke s viri, cilji in presežniki.

> **Simultanen zagon več oprav.** Pravilo enega oprav na cilj obstaja le znotraj enega samostojnega procesa, zato bi lahko dva hkrati zvezana klica ukazne linije proti *istemu* ciljnemu poštnemu predalu vsak prevzela svoj indeks dvojnikov pred tem, ko bi drugi začel pisati, in bi lahko kasneje oba dodala isto e-pošto. Razdelite delo tako, da ima vsak hkraten klic drugačen cilj, kar je običajen primer, ko je vsak vrtec v CSV datoteki drug poštni predal.

## 🗓️ Kako se interpretira presežnik {#how-the-cutoff-is-interpreted}

- Filter je na **datumu pošiljanja**, ne na tem, kdaj je bilo sporočilo arhivirano. Časovni žig "arhivirano v" (archived-at) je čas teže zvoženega arhiviranja in nima pomena za presežnik.
- Relativno okno, kot je "zadnjih dvanajst mesecev", se **razreši v fiksni datum ob ustvaritvi opravila**. Zadatak lahko teče dolgo časa in se kasneje ponavlja, in vedno mora izbrati isto e-pošto; shranjeno relativno okno bi se premikalo.
- Presežniki se interpretirajo v **konfiguriranem časovnem pasu prikazov**, istem, ki ga prikazuje zaslon za iskanje, spodnja meja pa je vključena od 00:00 dnešnjega dne. Zgornja meja vključuje celoten dan. Relativna okna ("zadnjih N mesecev") se prav tako razrešijo v tem časovnem pasu prikaza, skladno s tem, kako je `SentDate` shranjeno.

### Znana omejitev {#known-limitation}

- Ko indeks dvojnikov doseže `Offload:PrefetchMaxMessages`, se obseg zmanjša in zabeleži namesto tega, da bi poskušal znova z eno mapo. Nadomestni mehanizem `restrictToFolder`, ki ga ponuja graditelj indeksa, trenutno v poti za offload ne uporablja; razrešitev je povečanje omejitve.

## 📋 Migracija od začetka do konca {#a-migration-end-to-end}

1. Ustvarite ciljne poštne predale. Za več njih hkrati poglejte massovni uvoz CSV v [Account Import](Account-Import.md).
2. Konfigurirajte `Offload:ExcludedSourceFolders` in `Offload:FolderRenameMap`. Oba sta privzeto prazna, zato preskočiti to pomeni migracijo spam map in ustvaritev dvojnih posebnih map.
3. Potrdite, da je vsak izvorni poštni predal popolno arhiviran, preden ga začnete offloadirati.
4. **Suh zagon (dry run) za vse.** Preverite števila in razloščene nazive ciljnih map, preden koli kaj zapišete.
5. Realen zagon. Začnite z `MaxConcurrentJobs` na vrednosti 2 in jo dvignite šele po tem, ko opazujete, kako se ciljni strežnik справlja; Dovecot omejuje hkradne povezave na uporabnika in na IP.
6. Ponovite tek za preverjanje. Pričakujte, da ni nič dodano in da je vse že prisotno.
7. onemogočite izvorne račune.

Protok (throughput) je omejen s `BatchOperation:PauseBetweenEmailsMs`, kar je privzeto 50 ms in tako dovoljuje največ dvajset dodajanj na sekundo, preden se začne upoštevati latenca strežnika.

## 🔍 Kaj pomenijo številke {#what-the-counters-mean}

| Števec | Pomen |
|---|---|
| Dodano (Appended) | Zapisano v cilj. Pri suhem zagonu (dry run) bi bilo to, kar bi bilo zapisano. |
| Že prisotno (Already present) | Cilj je že vsebuje, po katerem koli od obeh kriterijev. |
| od tistih po prstilu (of those by fingerprint) | Koliko je bilo prepoznanega po drugem kriteriju namesto po Message-ID. |
| Izključena mapa (Excluded folder) | Preskočeno, ker je izvorna mapa izključena. |
| Neuspešno (Failed) | Ni bilo mogoče dodati. |

Opozorilo se poroji, če indeks dvojnikov ni pokrio celotnega ciljnega poštnega predala, kar se zgodi nad `PrefetchMaxMessages` ali ko je mape ni mogoče brati. V tem stanju lahko ponovljen tek doda e-pošto, ki je že prisotna v delih, ki niso bili indeksirani.

## ⚠️ Opombe in omejitve {#notes-and-limits}

- Arhivirana e-pošta zdaj nosi svoj **izvirni čas dostave** kot IMAP interno datum, vzet iz verige `Received` sporočila in kot nadomestek uporablja datum pošiljanja. Prej je nosila čas teže zvoženega arhiviranja, kar je uničilo sortiranje na strani strežnika po prijavi in vse pravilo na podlagi starosti v cilju.
- Ker ponovljen tek preskoči tisto, kar je že prisotno, se napačnega notranjega datuma ni mogoče popraviti z ponovnim zagonom: sporočila so prepoznana in preskočena. To uredite pred produkcijskim zagonom ali pa izbrišite affected sporočila v cilju in zagonajte znova.
- Microsoft 365 ni podponovčen kot cilj za offload.
- Prepoznavanje dvojnikov lahko prepozna le tisto, kar lahko vidi v ciljnem poštnem predalu. E-pošta, ki je do cilja prišla po kakšni drugi poti, je ujeta le toliko, kadar se dva kriterija z drugega zgodila, da se ujema sta.
