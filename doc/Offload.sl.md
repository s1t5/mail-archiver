# 📤 Date-Windowed Offload {#date-windowed-offload}

[← Nazaj na indeks dokumentacije](index.md)

## 📋 Pregled {#overview}

Offload doda arhivirano pošto, ki je novije od določene meje, v drug poštni predal in v arhivu pusti vse,
ki je starejše. Uporablja se za migracije, kjer naj bo novi poštni predal vseboval le nedavne pošte,
medtem ko ostane polna zgodovina dostopna prek Mail Archiverja.

Od [Copy All Emails to Another Mailbox](MailboxMigration.md) se razlikuje na pet načinov:

| | Copy All Emails | Offload |
|---|---|---|
| Filter datuma | nobena, vse ali nič | meja, s poljubno zgornjo mejo |
| Ponovljivost | ne, ponovno doda vse | da, preskoči tisto, kar cilj že vsebuje |
| Izključitev map | ne | da, konfigurabilno |
| Preimenovanje map | ne | da, konfigurabilno |
| Predogled | ne | dry run poročila po mapah brez pisanja |

Offload vedno dodaja v cilj. Nikoli ne briše iz arhivskega predala in nikoli ne posega v izvorni poštni predal.

## 🔁 Ponovitev teka je varna {#repeating-a-run-is-safe}

Pred prvim dodajanjem se celotni ciljni poštni predal indeksira in vsaka sporočilo se preveri glede na njega.
Ponovljen tek zato ne doda ničesar, kar je že prišlo, temveč kot že prisotno poroča. To ima tri praktične posledice:

- Prekinjen tek se obnovi preprosto s ponovnim zagonom.
- Končan tek je mogoče ponoviti kot preverovalni prehod. Praven rezultat je, da ni nič dodano in
  je vse že prisotno.
- Sporočila, izbrisana v cilju, se pri naslednjem teku vrnejo, ker jih ni več v
  indeksu.

O tem, ali je sporočilo že prisotno, odločata dva kriterija, v tem vrstnem redu:

1. **Message-ID**, normaliziran, skupaj z zadevo in datumom pošiljanja. Datum se mora ujemati v okviru enega dne; če imava katera koli stran neuporabnega datuma, se primerja le zadeva. To opravi skoraj vse delo. Kot pri sinhronizaciji, lahko pošiljatelj, ki ponovno uporabi `MessageId` za nespremenjeno zadevo več kot enkrat na dan, še vedno šteje kot prisoten, v tem primeru pošta ni dodana v ciljni poštni predal.
2. **Prstni odtis (fingerprint)** po pošiljatelju, prejemnikih, zadevi in času pošiljanja v okviru dveh sekund. Uporabi se le takrat, ko arhivirana vrstica ali ciljno sporočilo nima uporabnega Message-ID. Takih sporočil ni mogoče sploh obnoviti z njihove originalno Message-ID, zato bi brez tega drugega kriterija
   pri vsakem samostojnem teku prišlo do dvojnikov. Dva prava, a različna Message-ID nikoli nista združena s prstnim odtisom.

Zadatak poroča, koliko ujemanj je prišlo iz prstnega odtisa posebej, saj gre za kriterij, ki bi lahko tiho napdel.

## ⚙️ Konfiguracija {#configuration}

Novi razdelek `Offload` z privzetimi vrednostmi, ki ponovijo prejšnje vedenje:

```json
"Offload": {
  "MaxConcurrentJobs": 1,
  "PrefetchMaxMessages": 500000,
  "ExcludedSourceFolders": [],
  "FolderRenameMap": {},
  "MarkAsSeen": true
}
```

| Ključ | Zasedena vrednost | Namen |
|---|---|---|
| `MaxConcurrentJobs` | `1` | Koliko oprav `restore` ali `offload` oprav lahko teče hkrati. Ena ohranja strogo zaporedno vedenje, ki ga je vrstica oprav vedno imela. Največ ena oprav na ciljni poštni predal teče ne glede na to vrednost. |
| `PrefetchMaxMessages` | `500000` | Zgornja meja na število indeksiranih sporočil iz ciljnega poštnega predala. Nad njo se preverjanje dvojnikov zoži na eno mapo in zabeleži, da je to storilo. |
| `ExcludedSourceFolders` | empty | Izvorni folderji, ki se nikoli ne offloadujejo. Preverjeno pred preimenovanjem in zajema podmape. |
| `FolderRenameMap` | empty | Prepiše začetne dele poti izvornih map. |
| `MarkAsSeen` | `true` | Ali je dodana pošta označena kot prebrana. |

Oba nastavitva map sta namerno prazni. Prepisovanje ali izbrisovanje map brez vprašanja bi presenetilo vsakogar, ki že uporablja pot `restore`, zato zagon brez konfiguracije migrira vse, vključno s spam mapami, in ustvari drugi nabor posebnih map poleg tistih v cilju.

### Izključitev in preimenovanje map {#folder-exclusions-and-renaming}

Za migracijo iz Exchange v Dovecot sta dva nastavitvi običajno takšna:

```json
"ExcludedSourceFolders": ["Junk E-Mail", "Deleted Items"],
"FolderRenameMap": {
  "Sent Items": "Sent",
  "Deleted Items": "Trash",
  "Junk E-Mail": "Junk"
}
```

Brez zemljevidov za preimenovanje vsak migriran poštni predal konča z `Sent` in `Sent Items`, ker
Dovecot vnaprej ustvari svoje posebne map uporabne za uporabo.

Vredno je vedeti štiri stvari o tem, kako se ti nastavitvi uporabljata, saj je vsaka način, da vas nekaj preseneti:

1. **Izključki se najprej ujemajo** z izvornim imenom. Če bi se preimenovanje zgodilo najprej, izključitev za `Deleted Items` nikoli ne bi delovala, ko bi že postala `Trash`.
2. **Preimenovanje prepiše najdaljšo ujemajočo pot** na mejah segmentov. `Sent Items`
   postane `Sent`, kar tudi spremeni `Sent Items/2019` v `Sent/2019`, in pusti
   `Sent Items Archive` brez sprememb.
3. **Ujemanje je neobčutno na velike in male črke**, in tako `/` kot `\` štejeta kot ločevalci.
4. **Dve izvorni mapi se lahko združita v eno ciljno.** To, da postaneta `Sent Items` in `Sent` v `Sent`, je v redu in ne odpre ciljne mape dvakrat.

Sprememba zemljevida za preimenovanje med dve zagoni ne ustvari dvojnikov, saj preverjanje dvojnikov pokriva celoten ciljni poštni predal namesto ene razžeščene mape.

## 🖥️ Zagon prek vmesnika {#running-it-from-the-interface}

Na strani podrobnosti računa **Offload to Another Mailbox** odpre obrazec s ciljnim poštnim predalom,
ciljno korensko mapo, možnost ohranitve strukture map, časovnim oknom, stikalo za `dry run` in možnost označevanja dodane pošte kot prebrane. Konfigurirane izključitve in zemljevid za preimenovanje so prikazani samo za branje, zato zagon nikoli ni presenečenje.

Zadatak se doda v vrstico in njegov napredek ter poročilo po mapah sta vidna na strani statusa oprav in pod
**Jobs**. Poročilo po mapah navaja izvorne mape, zato je vidno le uporabniku, ki je začel oprav, in administratorjem.

Ciljni poštni predal je lahko onemogočen IMAP račun, npr. za zagotovitev cilja migracije, preden postane aktiven; zagon neuspešno prijavi povezavo, če je cilj nedostopen. Računi Microsoft 365 ne morejo biti cilji za offload; pot `Graph restore` ostaja nespremenjena.

### Kdo lahko izvaja opravo {#who-may-run-it}

Administratorji lahko izvajajo offload med katerima koli dve računoma. Samostojni upravitelj lahko izvaja offload **le med računi, ki so mu dodeljeni**, na obeh straneh: na viru, ker je stran računa že omejena na to, in na cilju, ker je seznam ciljev omejen na isto množico in se zahteva ponovno preveri ob zagonu oprav. Samostojni upravitelj z enim dodeljenim računom zato nima primernega cilja in je o tem obveščen.

Omejitev prihaja iz `IAccountAccessResolver`, istega ločevalca, ki ga uporabljata REST API in MCP strežnik, zato obstaja ena definicija tega, kdo lahko uporablja kateri poštni predal. Odločitev pa živi v `OffloadTargetEligibility`, ki jo kličeta tako seznam ciljev kot preverjanje zahtev, zato se ponujeno v obrazcu in sprejeto na strežniku ne more zrazti.

## ⌨️ Zagon iz ukazne vrstice {#running-it-from-the-command-line}

```bash
docker compose exec mailarchive-app dotnet MailArchiver.dll \
  --offload --source-account-id 3 --target-account-id 7 \
  --since 2025-08-01 \
  [--until 2026-08-01] [--target-folder INBOX] \
  [--preserve-folders] [--dry-run] [--no-mark-seen]
```

| Argument | Pom meaning |
|---|---|
| `--source-account-id` | Račun, iz katerega se berejo arhivirane pošte. Obvezno. |
| `--target-account-id` | IMAP račun, kamor se dodaja. Obvezno in mora biti različen od izvora. |
| `--since` | Vključna spodnja meja datuma pošiljanja, `YYYY-MM-DD`. Obvezno. |
| `--until` | Prostovoljna vključna zgornja meja. |
| `--target-folder` | Korenska mapa v cilnem poštnem predalu. Privzeto je `INBOX`. |
| `--preserve-folders` | Ponovno ustvari strukturo izvornih map pod korenino. |
| `--dry-run` | Poroča o tem, kaj bi se zgodilo, ne doda ničesar. |
| `--no-mark-seen` | Dodaj brez zastavice Seen. |

Exit kodi:

| Koda | Pom meaning |
|---|---|
| `0` | Vse je bilo dodano ali je že prisotno. |
| `1` | Vsaj eno sporočilo je neuspelo ali pa je sam tek neuspešen. |
| `2` | Klic je bil napačen: napačni ali manjkajoči argumenti, neznan račun, cilj ni IMAP, vir je enak cilju. |

Ena izziva obravnava en poštni predal, kar omogoča upravljanje celotne flote poštnih predal prek skript z uporabo CSV datoteke s viri, cilji in mejo.

> **Zagon večih hkrati.** Pravilo enega oprav na cilj velja le znotraj enega procesa, zato bi lahko dve hkrati zrazni izzava ukazne vrstice proti *istemu* ciljnemu poštnemu predalu vsaka prevzela svoj indeks dvojnikov, preden bi druga začela pisati, in bi lahko oba dodala isto pošto. Razdelite delo tako, da ima vsaka hkrati zrazna izzava različno ciljno destinacijo, kar je običajen primer, ko je vsak vrstica v CSV datoteki drug poštni predal.

## 🗓️ Kako se interpretira meja {#how-the-cutoff-is-interpreted}

- Filter je na **datumu pošiljanja**, ne na tem, kdaj je bilo sporočilo arhivirano. Žig `archived-at` je čas teka arhiviranja in nima pomena za mejo.
- Relativno okno, kot je "zadnjih dvanajst mesecev", se **razreši v fiksni datum ob ustvarjanju oprav**. Oprav lahko teče dolgo in se nato ponavlja, in mora vsakič izbrati isto pošto; shranjeno relativno okno bi se premikalo.
- Meje se interpretirajo v **konfigurirani časovni coni prikazov**, isti kot na zaslonu za iskanje, spodnja meja pa je vključna od 00:00 dneva. Zgornja meja vključuje celoten dan. Relativna okna ("zadnjih N mesecev") se prav tako razrešijo v tej časovni coni prikazov, kar ustreza načinu shranjevanja `SentDate`.

### Znana omejitev {#known-limitation}

- Ko indeks dvojnikov doseže `Offload:PrefetchMaxMessages`, se obseg zmanjša in zabeleži, namesto da bi se poskušalo znova z eno mapo. Nadomestni način `restrictToFolder`, ki ga ponuja graditelj indeksa, trenutno ni uporabljen v poti `offload`; zvičanje meje je podprto rešitev.

## 📋 Migracija, od začetka do konca {#a-migration-end-to-end}

1. Ustvarite ciljne poštne predale. Za več njih hkrati si oglejte CSV bulk import v
   [Account Import](Account-Import.md).
2. Konfigurirajte `Offload:ExcludedSourceFolders` in `Offload:FolderRenameMap`. Oba sta privzeto prazna, zato preskok z tega migrira spam mape in ustvari dvojnike posebnih map.
3. Potrdite, da je vsak izvorni poštni predal popolnoma arhiviran, preden ga začnete offloadovati.
4. **Preverite vse s dry run.** Preverite števila in razžeščena imena ciljnih map, preden karkoli zapišete.
5. Pravi zagon. Začnite s `MaxConcurrentJobs` na vrednosti 2 in ga povečajte šele po opazovanju, kako se ciljni strežnik справlja; Dovecot omejuje hkratišnje povezave na uporabnika in na IP.
6. Ponovite tek za preverjanje. Pričakujte, da ni nič dodano in da je vse že prisotno.
7. Onemogočite izvorne račune.

Protok je omejen s `BatchOperation:PauseBetweenEmailsMs`, ki je privzeto 50 ms in tako
omogoča največ dvajset dodajanj na sekundo, preden se upošteva latenca strežnika.

## 🔍 Kaj pomenijo števalniki {#what-the-counters-mean}

| Števalnik | Pom meaning |
|---|---|
| Appended | Zapisano v cilj. Pri dry runu, kar bi bilo zapisano. |
| Already present | Cilj je že imel to, po katerem koli kriteriju. |
| of those by fingerprint | Koliko je bilo prepoznanih s drugim kriterijem namesto s Message-ID. |
| Excluded folder | Preskočeno, ker je izvorna mapa izključena. |
| Failed | Ni bilo mogoče dodati. |

Opozorilo se prijavi, če indeks dvojnikov ni pokrili celotnega ciljnega poštnega predala, kar
se zgodi nad `PrefetchMaxMessages` ali ko mape ni mogoče brati. V tem stanju lahko ponovljen
tek doda pošto, ki je že prisotna v delih, ki niso bili indeksirani.

## ⚠️ Opombe in omejitve {#notes-and-limits}

- Obnovljena pošta zdaj nosi svoj **originalni čas dostave** kot IMAP interno datum, vzet iz
  verige `Received` sporočila in z odločitvijo na datum pošiljanja. Prej je nosila
  čas teka arhiviranja, kar je uničilo razvrščanje na strani strežnika po prihodu in vse pravilo na podlagi starosti na cilju.
- Ker ponovljen tek preskoči tisto, kar je že prisotno, se napačnega internega datuma ne more popraviti s ponovnim zagonom: sporočila so prepoznana in preskočena. To uredite pred produkcijskim zagonom ali pa izbrišite priAfficirana sporočila v cilju in zagonajte znova.
- Microsoft 365 ni podprt kot cilj za offload.
- Zaznavanje dvojnikov lahko prepozna le tisto, kar lahko vidi v ciljnem poštnem predalu. Pošto, ki je prišla v
  cilj po kakšni drugi poti, ustreti le toliko, kadar se oba kriterija z njo slučajno ujemata.
