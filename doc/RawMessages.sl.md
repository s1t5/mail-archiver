# 📧 Shranovanje originalnih sporočil {#original-message-storage}

[← Nazaj na indeks dokumentacije](index.md)

## 📋 Pregled {#overview}

Privzeto arhiv ohranja **razdeljene dele** e-pošte: glave, besedilna in HTML telesa ter priloge. Iz teh polj je znova sestavljeno `.eml`.

To je dovolj za branje e-pošte, vendar sporočilo ni **tisto, ki je bilo prejeto**. Prenosne kodiranja, MIME meje in upogibanje glav se razlikujejo od originala, zato znova sestavljeno sporočilo ne potrjuje več svoje DKIM podpisa in ga spam skenerji ocenjujejo drugače.

Če je shranovanje originalnih sporočil omogočeno, arhiv poleg razdeljenih pol ohrani celotno sporočilo, kot je prišlo. Shranjeno originalno sporočilo je tisto, ki ga lahko arhiv dokaže kot dostavljeno.

| | Le razdeljeni deli | S shranjenim originalom |
| --- | --- | --- |
| Glave, telo, priloge | ✅ | ✅ |
| Bytovno natančno sporočilo | ❌ | ✅ |
| DKIM podpis se potrdi | ❌ | ✅ |
| Forenzična uporaba (sod, revizija) | omejena | ✅ |

## 🎯 Kje je original na voljo {#where-the-original-is-served}

Ko je original shranjen, se vrne kadar koli, ko se pričakuje celovito sporočilo:

| Kra 끝 | Kaj se zgodi |
| --- | --- |
| Gumb **Export EML** na strani s podrobnostmi e-pošte | Če obstaja shranjen original, ga posreduje; v drevo se zateknje v rekonstrukcijo za e-poštna sporočila, shranjena brez originala. |
| **Restore to a mailbox** | Če obstaja shranjen original, ga doda; v drevo se zatekne v rekonstrukcijo za e-poštna sporočila, shranjena brez originala. |
| `GET /api/v1/emails/{id}/raw` | Prenos prek REST API, poglejte [vodnik REST API](API.md#download-original-message). |
| `get_email_raw` | Orodje MCP, poglejte [vodnik MCP](MCP.md#get_email_raw). |

Odgovor vam pove, katero obliko ste prejeli, tako da lahko klicatelj razlikuje pravi original od rekonstrukcije brez pregledovanja bajtov:

| Signal | Pomen |
| --- | --- |
| `X-Raw-Message-Source: imap` | Natančna kopija z IMAP strežnika (`BODY[]` kot je bila dostavljena). |
| `X-Raw-Message-Source: graph` | Natančna kopija, MIME vsebina, ki jo je vrnil Exchange. |
| `X-Raw-Message-Source: eml-file` | Natančna kopija vsebine uvozenega `.eml` datoteke. |
| `X-Raw-Message-Source: smtp` | Natančna kopija SMTP `DATA` bajtov, ki jih je prejel poslušalec [SMTP ingest](SmtpIngest.md). |
| `X-Raw-Message-Source: serialized` | Parsirano sporočilo, ponovno zapisano. Identično, razen če so končnice vrstic CRLF (uvoz MBox, pridobitev pri obnavi IMAP). |
| `X-Raw-Message-Sha256` | SHA-256 shranjenega originala. |
| `X-Raw-Message-Reconstructed: true` | Ni shranjenega originala; sporočilo je bilo zgrajeno ponovno. Brez glavičnega podatka o kontrolni sumi. |
| `X-Raw-Message-Storage` | Nazadnje, iz katerega je bil original prebran (`postgres` ali `filesystem`). |

Imen datoteke to tudi pove: `email-{id}-original-...eml` za shranjen original, `email-{id}-...eml` za rekonstrukcijo.

Ko shranjen original **ne opravi kontrole sume**, se izvoz in obnova zavrnejo z besedilom o napaki. Vrnitev rekonstrukcije namesto tega bi skrivalo dejstvo, da je arhivirana kopija bila spremenjena, kar je ravno tisto, česar arhiv nikoli ne sme storiti.

Ob obnavi se shranjen original prebere in doda prek odjemnika ponudnika, tako da nabiralnik prejme originalne glave in MIME strukturo. Pri IMAP odjemnik sporočilo ponovno serijalizira, zato natančen pretok bajtov na vezi ni zagotovljen. Pri Microsoft 365 se arhivirani bajti prevozijo nespremenjeni, ker Graph sprejme sporočilo v MIME obliki. Sama arhivirana kopija se nikoli ne spreminja.

## ⚙️ Nastavitve {#settings}

Vse nastavitve se nahajajo v razdelku `RawMessages` ali pa kot okoljske spremenljivke z predvojem `RawMessages__`.

| Nastavitev | Privzeto | Opis |
| --- | --- | --- |
| `RawMessages:Enabled` | `false` | Shranite originalno sporočilo vsakega novega arhiviranega e-poštnega sporočila. Sporočila, arhivirana pred vklopitvijo te funkcije, nimajo originala. |
| `RawMessages:MaxMessageSizeMb` | `50` | Sporočila, večja od te vrednosti, se arhivirajo brez svojega originala. `0` = brez omejitve. |
| `RawMessages:IncludeGraph` | `true` | Prav tako shranite original za Microsoft 365 (Graph) račune. To zahteva en dodatni Graph zahtevek na sporočilo, kar vpliva na omejitev (throttling budget). |
| `RawMessages:Storage` | `postgres` | Kje so shranjeni bajti sporočila: `postgres` (v bazi podatkov) ali `filesystem` (gzip datoteka poleg arhive). Poglejte [Storage backend](#storage-backend). |
| `RawMessages:FileSystem:BasePath` | `RawMessages` | Direktorij, kamor se pišejo datoteke sporočil, v odnosu na korensko območje vsebine aplikacije. To usmerite na montiran volumen v Dockerju. |
| `RawMessages:FileSystem:ShardDepth` | `2` | Število direktorijskih ravni z dvočustnimi imeni, na katere je razporejeno ID e-poštnega sporočila. `2` zagotavlja 10.000 direktorijev, `0` je razen. To ohranja nizko število datotek na direktorij pri velikih arhivih. |
| `RawMessages:FileSystem:VerifyChecksumOnRead` | `true` | Ponovno izračunaj SHA-256 datoteke ob vsem prenosu in ga primerjaj s kontrolo sume, zabeleženo ob času arhiviranja. Če se vrednosti ne ujemajo, prenos ne uspe s številko HTTP 500 namesto serviranja spremenjenih bajtov. |

### Velikost {#sizing}

Shranišče raste približno za velikost vsakega e-poštnega sporočila, vključno z njegovimi prilogami, v obliki gzip stlašnjena. Priloge **niso** deduplicirane znotraj shranjenega originala, zato e-poštno sporočilo z veliko prilogo stane to prilogo dvosedenj: enkrat v deduplicirani shranišču prilog in enkrat znotraj originala. Planirajte približno **dveč** večjo bazo podatkov kot pri arhivu brez originalov.

Omogočanje nastavitve ne dopolnjuje obstoječih sporočil. Le nova arhivirana e-poštna sporočila dobijo original.

## 💾 Shindlerji za shranjevanje {#storage-backend}

Nastavitev `Storage` določa, kje se nahajajo bajti. **Metadata vrstica vedno ostane v
bazi podatkov**, ne glede na to, kateri shindlerji je konfiguriran, in vsebuje SHA-256, velikost, vir zajema in (za datoteke) relativno pot. Ta vrstica omogoča arhivu, da dokaže, kaj bi posčuvano sporočilo moralo vsebovati.

### postgres (default) {#postgres-default}

Stisnjeno sporočilo se nahaja v stolpcu `Content` v `mail_archiver."RawMessages"`.
To je vedenje, ki ga je arhiv vedno imel, in ne potrebuje dodatnega prostora.

Izberite to, če je baza podatkov že vaša enota za varnostno kopiranje in želite imeti en stavež za varnostno kopiranje in obnovo.

### filesystem {#filesystem}

Sporočilo je zapisano v `{BasePath}/{xx}/{yy}/{id}.eml.gz`, kjer sta `xx`/`yy` izvedena
iz e-poštnega id. Vrstica v bazi podatkov ohranja le metapodatke.

Izberite to, ko je arhiv dovolj velik, da bi originali prevladali nad velikostjo baze podatkov, ali ko želite poslovočilne datoteke položiti na cenejš tr storage ali ločen shindlerji.

!!! danger "Montirajte volumen v Docker"
    Privzeti `BasePath` (`RawMessages`) se razširi v `/app/RawMessages` **znotraj
    kontejnerja**. Brez vezanega montiranja (bind mount) ta katalog pripada zapisljivemu sloju kontejnerja, zato vsak ponovno ustvarjeni kontejner - vključno s `docker compose down && docker compose
    up -d`, posodobitvijo slike ali ponštartanjem gostitelja z začasnim slojem - odnese ves shranjeni
    original, medtem ko vrstice v bazi podatkov preživijo.

    Vedno montirajte katalog na gostitelja, ko uporabljate shindlerji tip filesystem:

    ```yaml
    services:
      mailarchive-app:
        volumes:
          - ./raw-messages:/app/RawMessages
    ```

    Pot do gostitelja (`./raw-messages` tukaj) je tisto, kar varnostno kopirate. Pot v kontejnerju se mora
    ujemati s `RawMessages:FileSystem:BasePath`, ali pa nastavite `RawMessages:FileSystem:BasePath` na
    točko montiranja, ki ste jo izbrali. Če premaknete montažo, ohranite `BasePath`, ki na njo kaže:
    shranjene vrednosti `StoragePath` so relativne, zato se bodo še naprej pravilno razširale.

### Spretiti shindlerje {#switching-backends}

Brreadenja sledijo shindlerju, zabeleženemu na vsaki vrstici, ne pa konfigurirani nastavitvi. Po
prostitvi `Storage`, sporočila, arhivirana prej, ostanejo prevozljiva od koli Schre.
Nastavitev vpliva le na **novo** arhivirano pošto.

Za premikanje že shranjenih podatkov zaženite migracijo shindlerja. Za celovit pregled poglejte
[CLI povesti](CLI.md#moving-stored-original-messages):

```bash
# database -> filesystem
docker compose exec mailarchiver dotnet MailArchiver.dll \
  --migrate-raw-storage --from postgres --to filesystem

# filesystem -> database
docker compose exec mailarchiver dotnet MailArchiver.dll \
  --migrate-raw-storage --from filesystem --to postgres
```

Kaj migracija zagotavlja:

- Vsako sporočilo se pred kopiranjem preveri glede na njegov zabeležen kontrolni zглоž (checksum). Sporočilo,
  ki ne uspe, ostane tam, kjer je, in je poročeno: poškodovan original nikoli ne zamenja drugega in
  njegova edina preostala kopija nikoli ne biti izbrisan.
- Datoteka je izbrisan le po tem, ko je transakcija baze podatkov, ki jo je premaknila, potrdila (committed), tako da
  prekinjena izvedba ne lahko izbriše edine kopije.
- Izvedba je lahko nadalčana. Delo je izbrano s stolpcem `StorageType`, zato z ponovnim zagonom
  ukazov nadaljuje z neobdelanimi podatki.
- Izhodna koda je `1`, če katero sporočilo ne uspe, v otherwise pa `0`.

Migracija ni zahtevana za delovanje arhiva. Potrebna je le za premikanje obstoječih
bajt na drugi shindlerji.

## 🛟 Varnovano kopiranje in obnavljanje {#backup-and-restore}

=== "postgres backend"
    Ni nič dodatnega. Originali so del baze podatkov in so zajeti s standardnim
    izvozem (dump), poglejte [Backup and Restore](BackupRestore.md).

=== "filesystem backend"
    Izvozite direktorij `BasePath` **skupaj z** izvozom baze podatkov.

    Obnova baze podatkov brez datotek povzroči, da arhiv vsebuje vrstice, čes whose vsebina
    ni na voljo. Prenos v tem primeru vrne HTTP 404 namesto napačnih podatkov, samo e-poštne
    spese pa ostanejo čitljive iz svojih razčlenjenih polj.

## 🗑️ Brisanje e-pošte {#deleting-an-email}

Brisanje e-pošte z njenim izbrisanjem odstrani tudi original: pravila o shranjevanju, ročno pojedinačno in množično brisanje ter brisanje celotnega e-poštnega računa vsi odstranijo datoteko kot del iste operacije. S `postgres` backendom ni treba početi nič dodatnega, saj bajti potujejo znotraj vrstice, ki jo kaskadna operacija že odstrani.

Datoteka je izbrisana **šele po tem**, ko je vrstica e-pošte potrditev (committed), nikoli prej. Ta dve stopnji ne smeta biti ena transakcija, saj datoteka ni del transakcije baze podatkov, zato mora ena od njiju priti druga. Ta vrstno red je varen: brisanje, ki ne uspe ali se prekliče (roll back), na primer pri zaklenjenem zapisu, pusti original neposredno, neuspešno brisanje med obema stopnjama pa pusti datoteko brez vrstice, ki jo spodnji čistilni proces (sweep) povrne. Nasprotni vrstni red bi uničil original e-pošte, ki še vedno obstaja.

**Osamljene datoteke se zberejo.** Vse, kar je ušlo, vključno s datotekami, ki jih je pustilo brisanje pred uvedbo tega čiščenja, odstrani periodično čiščenje `BasePath`, ki primerja vsako datoteko z vrsticami in odstrani tiste, na katere se nobena e-pošta ne nanaša:

| Nastavitev | Z умолчанию | Pomen |
| --- | --- | --- |
| `RawMessages__FileSystem__OrphanCleanupEnabled` | `true` | Vklopi ali izklopi čiščenje |
| `RawMessages__FileSystem__OrphanCleanupIntervalHours` | `24` | Kako pogosto se izvaja |
| `RawMessages__FileSystem__OrphanCleanupGraceHours` | `24` | Datotek, mlajših od tega, se nikoli ne moti |
| `RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds` | `300` | Zamika pred prvim zagonom, da se najprej zaključi tekoča migracija shranjevanja |

Čas grace period je tisto, kar čiščenje naredi varnim: uvoz zapiše datoteko, preden potrdi vrstico, ki na njo kaže, datoteka, zapisana pred trenutkom, pa ne sme biti zamenjana za osamljeno. Polovično zapisane `.tmp` datoteke zaradi prekinjenega zapisa se zberejo po istem pravilu. S `postgres` backendom čiščenje nič ne naredi in celo ne preišlje direktorija.

## 🔍 Preverjanje arhive {#verifying-an-archive}

Kontrolna vrednost (checksum), zabeležena ob arhiviranju, omogoča preverjanje.

- **Ob prenosu** (`VerifyChecksumOnRead=true`, privzeto) se datoteka izračuna (hashed) in
  primerja. Če se vrednosti ne skladajo, se prenos zavrne z napako HTTP 500.
- **Pri migraciji shrambe** se vsako sporočilo preveri, preden je kopirano, v obeh
  smerih.
- **Po urniku** (`RawMessages:IntegrityCheck:Enabled`, privzeto izključeno) opravi proces v ozadju, ki prečeše celoten arhiv: vsak shranjen original se izračuna in primerja s
  kontrolno vrednostjo, zabeleženo ob arhiviranju, na obeh sistemskih zmogljivostih (backends). Ta proces je razdeljen na pakete in odporen na ponovni zagon: kazalec nad identifikatorji sporočil (message ids) in štejalniki tekočega procesa
  so shranjeni v enem vrstici stanja, zato se ponovni zagon aplikacije nadaljuje točno tam,
  kjer se je prejšnji zagon ustavil, dokončan proces pa se po `IntegrityCheck:IntervalHours` začne znova. Vsako neskladje, vsaka manjkajoča datoteka in vsak original, ki se
  ne more brati ali dekomprimirati, se zabeleži na
  stopnji hroščanja (error level) z identifikatorjem e-pošte in razlogom.

| Nastavitev | Privzeto | Pomen |
| --- | --- | --- |
| `RawMessages__IntegrityCheck__Enabled` | `false` | Vklopi ali izklopi načrtovano preverjanje |
| `RawMessages__IntegrityCheck__IntervalHours` | `168` | Kako pogosto se izvede celoten preklop |
| `RawMessages__IntegrityCheck__BatchSize` | `200` | Vrstice preverjene v paketu; kontrolna točka se premakne po vsakem paketu |
| `RawMessages__IntegrityCheck__StartupDelaySeconds` | `300` | Zamika pred prvim preklopom, da se najprej dokonča zagon |

Ker se vrstica metapodatkov nahaja v bazi podatkov, bajti pa so lahko na disku, je primerjava kontrolnih vrednosti edini način, da ugotovimo, da je bila datoteka spremenjena zunaj aplikacije.

## ⚠️ Vesč, ki jih morate vedeti {#things-to-know}

- **Omogočanje ne povrne preteklih podatkov.** Le pošte, arhivirane po preklopu, se pridobi original.
- **Manjkajoč original je zabeležen kot napaka.** Ko je zajem zavrnjen (spretno nad `MaxMessageSizeMb`, ni uporabnega zajema) ali ko zapis v konfigurirano kolesničko komponento (backend) ne uspe, log vsebuje napako z identifikatorjem e-pošte in razlogom. E-pošta ostane v arhivu brez svojega originala; ni samodejnega povračila podatkov in ni ponovnih poskusov.
- **Stran s podrobnostmi označi manjkajoč original.** Z `RawMessages:Enabled` stran s podrobnostmi prikazuje obvestilo nad glavami. Vpraša kolesničko komponento za shranjevanje, zato je označena tudi datoteka v datoteka sistemu, ki je izginila. Seznam e-pošte nima oznake za vsak vrstnik; to bi zahtevalo preveč prostora v stolpcu stanja.
- **Rekonstrukcija ni sporočilo.** Za e-pošto brez shranjenega originala vsaka pot prenosu vrne ponovno zgrajeno sporočilo in to navede prek `X-Raw-Message-Reconstructed: true`.
- **Datoteka sistem pomeni dve enoti za varnostno kopiranje.** Bazo podatkov in direktorij s sporočili je treba obnoviti skupaj, sicer vrstniki preživijo brez vsebine.
- **`VerifyChecksumOnRead` porablja CPU.** Vsak prenos velike e-pošte se dekomprimira in izračuna hash. Naj გადა ostane vklopljeno, razen če ste izmerili težavo; to je edina zaščita pred tiho spremembo na disku.
- **Shranjeni original ni dedupliciran.** Priloga, ki se pojavi v številnih e-poštnih sporočilih, je v shrambi prilog shranjena enkrat, vendar enkrat za vsako e-poštno sporočilo znotraj originala.
- **Brisanje odstrani tudi original.** E-pošta, izbrisana zaradi politike zadrževanja ali ročno, odvzame tudi svoj shranjeni original, datoteko in vrstnik. Nič ne ostane v arhivu, če ga arhiv ne navaja več.

## 🔗 Poglejte tudi {#see-also}

- [CLI Commands](CLI.md#moving-stored-original-messages) - celotna migracija shranjevanja
- [Setup and Parameters](Setup.md) - vsi konfiguracijski parametri
- [REST API](API.md#download-original-message) - `/raw` končnica
- [MCP Server](MCP.md#get_email_raw) - orodje `get_email_raw`
- [Backup and Restore](BackupRestore.md) - kaj z amounts kopirati
- [Attachment Deduplication](AttachmentDeduplication.md) - kako so shranjene priloge
