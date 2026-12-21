# 📧 Shranjevanje originalnega sporočila {#original-message-storage}

[← Nazaj na indeks dokumentacije](index.md)

## 📋 Pregled {#overview}

Arhiv po privzetih nastavitvah shranjuje **razčlenjene dele** e-poštnega sporočila: glave, besedilno in HTML telo ter priloge. Iz teh polj se znova sestavi izvoženo `.eml`.

To je dovolj za branje e-poštnega sporočila, vendar to ni sporočilo **v obliki, v kateri je bilo prejeto**. Prenosni kodiranja, MIME meje in prepogibanje glav se razlikujejo od originala, zato ponovno sestavljeno sporočilo ne potrdi več svoje DKIM podpisa in ga filtri za spam ocenijo drugače.

Z vklopljenim shranjevanjem originalnega sporočila arhiv poleg razčlenjenih polj shranjuje celotno sporočilo v obliki, v kateri je prišlo. Shranjeni original je tisto, za kar lahko arhiv dokaže, da je bilo dostavljeno.

| | Le razčlenjena polja | S shranjenim originalom |
| --- | --- | --- |
| Glave, telo, priloge | ✅ | ✅ |
| Sporočilo z natančnim bajtovnim zapisom | ❌ | ✅ |
| DKIM podpis se potrdi | ❌ | ✅ |
| Forenzična uporaba (sodišče, revizija) | omejena | ✅ |

## 🎯 Kje se posluži original {#where-the-original-is-served}

Ko je original shranjen, se vrne kjerkoli, kjer se pričakuje celovito sporočilo:

| Kraj | Kaj se zgodi |
| --- | --- |
| gumb **Export EML** na strani s podrobnostmi e-pošte | Posluži shranjeni original, če obstaja; če ga ni (pri e-pošti, ki je bila arhivirana brez njega), se uporabi rekonstrukcija. |
| **Restore to a mailbox** | Dodaja shranjeni original, če obstaja; če ga ni (pri e-pošti, ki je bila arhivirana brez njega), se uporabi rekonstrukcija. |
| `GET /api/v1/emails/{id}/raw` | Prenos prek REST API, poglejte [REST API guide](API.md#download-original-message). |
| `get_email_raw` | MCP orodje, poglejte [MCP guide](MCP.md#get_email_raw). |

Odgovor vam pove, katero obliko ste prejeli, tako da lahko klicatelj brez pregledovanja bajt razlikuje pristojen original od rekonstrukcije:

| Signal | Pomen |
| --- | --- |
| `X-Raw-Message-Source: imap` | Natančna kopija z IMAP strežnika (`BODY[]`, kot je bilo dostavljeno). |
| `X-Raw-Message-Source: graph` | Natančna kopija, ki jo je vrnil Exchange z MIME vsebino. |
| `X-Raw-Message-Source: eml-file` | Natančna kopija vsebine uvoženega 파일 `.eml`. |
| `X-Raw-Message-Source: smtp` | Natančna kopija SMTP `DATA` bajt, ki jih je prejel poslušalec [SMTP ingest](SmtpIngest.md). |
| `X-Raw-Message-Source: serialized` | Parsirano sporočilo, ki je bilo ponovno zapisano. Identično, razen ker so končnice vrst CRLF (uvoz MBox, pridobitev pri IMAP recovery). |
| `X-Raw-Message-Sha256` | SHA-256 shranjenega originala. |
| `X-Raw-Message-Reconstructed: true` | Original ni shranjen; sporočilo je bilo zgrajeno ponovno. Brez kontrolne vrednosti v glavi. |
| `X-Raw-Message-Storage` | Backend, iz katerega je bil original prebran (`postgres` ali `filesystem`). |

Tudi ime datoteke to pove: `email-{id}-original-...eml` za shranjen original, `email-{id}-...eml` za rekonstrukcijo.

Ko shranjen original **ne opravi kontrole checksum**, se izvoz in ponovno vzpostavitev (restore) zavrne z besedilom o napaki. Namesto tega bi vrnitev rekonstrukcije prikrila dejstvo, da je bila arhivirana kopija spremenjena, kar je pravzaprav nekaj, česar arhiv nikoli ne sme storiti.

Postopek restore prebere shranjeni original in ga doda prek ponudnikjeve klijente, tako da poštanski predal prejme originalne glave in MIME strukturo. Pri IMAP klijent sporočilo ponovno serijalizira, zato natančen pretok bajt preko omrežja ni zagotovljen. Pri Microsoft 365 arhivirane bajte potujejo nespremenjene, ker Graph sprejme sporočilo v MIME obliki. Sama arhivirana kopija nikoli ni spremenjena.

## ⚙️ Nastavitve {#settings}

Vse nastavitve se nahajajo v razdelku `RawMessages` ali pa kot okoljske spremenljivke z prefixedom `RawMessages__`.

| Nastavitev | Z умолчанию | Opis |
| --- | --- | --- |
| `RawMessages:Enabled` | `false` | Shranite originalno sporočilo vsakega novega arhiviranega e-poštnega sporočila. Sporočila, arhivirana pred vклюitvijo te nastavitve, nimajo originala. |
| `RawMessages:MaxMessageSizeMb` | `50` | Sporočila, večja od te vrednosti, se arhivirajo brez svojega originala. `0` = brez omejitve. |
| `RawMessages:IncludeGraph` | `true` | Prav tako shranite original za Microsoft 365 (Graph) račune. To zahteva en dodatni Graph zahtev na sporočilo, kar vpliva na omejitev (throttling budget). |
| `RawMessages:Storage` | `postgres` | Kje se shranijo bajti sporočila: `postgres` (v bazi podatkov) ali `filesystem` (gzip datoteka poleg arhive). Poglejte [Storage backend](#storage-backend). |
| `RawMessages:FileSystem:BasePath` | `RawMessages` | Naddirektorij, kam se pišejo datoteke sporočil, relativno do korenine vsebine aplikacije. To usmerite na montiran volumen v Dockerju. |
| `RawMessages:FileSystem:ShardDepth` | `2` | Število dve črkičnimi naddirektorij, na katere je razdeljena ID-ja e-poštnega sporočila. `2` zagotavlja 10.000 direktorijev, `0` je ravn (flat). To ohranja nizko število datotek na direktorij pri velikih arhivih. |
| `RawMessages:FileSystem:VerifyChecksumOnRead` | `true` | Ponovno izračunaj SHA-256 datoteke ob vsakem prenosu in ga primerjaj s kontrolo (checksum), zabeleženo ob arhiviranju. Če se vrednosti ne ujemajo, prenos ne uspe z napako HTTP 500 namesto serviranja spremenjenih bajtov. |

### Velikost {#sizing}

Shranišče raste približno za velikost vsakega e-poštnega sporočila vključno z njegovimi prilogami, v gzip stisnjeni obliki. Priloge **niso** deduplicirane znotraj shranjenega originala, zato e-poštno sporočilo z veliko prilogo stane to prilogo dvakrat: enkrat v dedupliciranem skladišču prilog in enkrat znotraj originala. Planirajte približno **dveč** večjo bazo podatkov kot pri arhivu brez originalov.

Omogočanje nastavitve ne popolni obstoječih sporočil. Le nove arhivirana e-poštna sporočila dobijo original.

## 💾 Shranjevalni backend {#storage-backend}

Nastavitev `Storage` določa, kje se nahajajo bajti. **Zapis metadata vedno ostane v
bazi podatkov**, ne glede na to, kateri backend je konfiguriran, in vsebuje SHA-256, velikost, vir
zmobilitve in (za datoteke) relativno pot. Ta zapis omogoča arhivu, da dokaže, kaj bi
shranjeno sporočilo moralo vsebovati.

### postgres (default) {#postgres-default}

Komprimirano sporočilo se nahaja v stolpcu `Content` v `mail_archiver."RawMessages"`.
To je vedenje, ki ga je arhiv vedno imel, in ne zahteva dodatnega volumena.

Izberite to, ko je baza podatkov že vaša enota za varnostno kopiranje in želite imeti le
eno stvar za varnostno kopiranje in obnavljanje.

### filesystem {#filesystem}

Sporočilo je zapisano v `{BasePath}/{xx}/{yy}/{id}.eml.gz`, kjer sta `xx`/`yy` izvedena
iz id-ja e-pošte. Zapis v bazi podatkov ohranja le metadata.

Izberite to, ko je arhiv dovolj velik, da bi originali prevladali nad velikostjo baze podatkov,
ali ko želite datoteke sporočil shraniti na cenejšem ali ločenem shranjevanju.

!!! danger "Montirajte volumen v Docker"
    Privzeto `BasePath` (`RawMessages`) se razreši v `/app/RawMessages` **znotraj
    kontejnerja**. Brez bind mounta ta direktorij pripada primenljivemu sloju (writable layer)
    kontejnerja, zato vsak ponovno ustvarjen kontejner - vključno s `docker compose down && docker compose
    up -d`, posodobitvijo slike ali ponovnim zagonom gostitelja z začasnim slojem - odnese vse shranjene
    originale s seboj, medtem ko zapisi v bazi podatkov preživijo.

    Pri uporabi backendov filesystem vedno montirajte direktorij na gostitelja:

    ```yaml
    services:
      mailarchive-app:
        volumes:
          - ./raw-messages:/app/RawMessages
    ```

    Pot na gostitelju (tukaj `./raw-messages`) je tisto, kar varnostno kopirate. Pot v kontejnerju se mora
    ujemati s `RawMessages:FileSystem:BasePath` ali pa nastavite `RawMessages:FileSystem:BasePath` na
    točno to točko montiranja, ki ste jo izbrali. Če premaknete mount, poskrbite, da `BasePath` še vedno
    kazuje nanj: shranjene vrednosti `StoragePath` so relativne, zato ostanejo razrešljive.

### Preklop nazaj na druge backende {#switching-backends}

Brandenje sledi shranjenju, zabeleženemu v vsakem zapisu, ne pa konfigurirani nastavitvi. Ko
spremenite `Storage`, ostanejo sporočila, arhivirana prej, prenosljiva od koderkoli so.
Nastavitev vpliva le na **novo** arhivirano pošto.

Za premikanje že shranjenih podatkov zaženite migracijo shranjevanja. Za celoten pregled
poglejte [CLI commands](CLI.md#moving-stored-original-messages):

```bash
# database -> filesystem
docker compose exec mailarchiver dotnet MailArchiver.dll \
  --migrate-raw-storage --from postgres --to filesystem

# filesystem -> database
docker compose exec mailarchiver dotnet MailArchiver.dll \
  --migrate-raw-storage --from filesystem --to postgres
```

Kaj migracija zagotavlja:

- Vsako sporočilo se pred kopiranjem preveri glede na njegov zabeležen kontrolni zmisl (checksum). Sporočilo,
  ki ne uspe, ostane tam, kjer je, in je prijavljeno: poškodovan original nikoli ne pride do širjenja in
  njegova edina preostala kopija nikoli ne biti izbrisana.
- Datoteka se izbriše šele po tem, ko je transakcija baze podatkov, ki jo je premaknila, potrdila (committed),
  tako da prekinjen zagon ne lahko izgubi edine kopije.
- Zagon je lahko nadalčeval. Delo je izbrano s stolpcem `StorageType`, zato z ponovnim zagonom
  ukazov nadaljuje s tistim, kar še ni bilo obdelano.
- Izstopna koda je `1`, če katero sporočilo ne uspe, v otherwise je `0`.

Migracija ni zahtevna za delovanje arhiva. Potrebna je le za premikanje obstoječih
bajt na drugi backend.

## 🛟 Varnovanje in obnovitev {#backup-and-restore}

=== "postgres backend"
    Ni nič dodatnega. Originali so del baze podatkov in so zajeti s standardnim
    izvozom (dump), poglejte [Backup and Restore](BackupRestore.md).

=== "filesystem backend"
    Zaradi varnosti izvezite direktorij `BasePath` **skupaj z** izvozom baze podatkov.

    Obnova baze podatkov brez datotek povzroči, da arhiv vsebuje vrstice, čwartorih,
    vsebina katerih ni na voljo. Prenos bo v tem primeru vrnil napako HTTP 404 namesto
    napačnih podatkov, samo e-poštni sporočili pa bodo še vedno berljiva iz svojih razčlenjenih polj.

## 🗑️ Branje e-pošte {#deleting-an-email}

Brisanje e-pošte z njenim izvirnikom odstrani vse skupaj: pravila o zadrževanju, ročno pojedinačno in množinsko branje ter brisanje celotnega e-poštnega računa vsi odstranijo datoteko kot del iste operacije. S strežniško komponento `postgres` ni treba početi nič dodatnega, saj bajti potujejo znotraj vrstice, ki jo kaskadno brisanje že odstrani.

Datoteka je izbrisana **po tem**, ko je vrstica e-pošte potrdjena (committed), nikoli prej. Ta dva koraka ne smeta biti ena transakcija, ker datoteka ni del transakcije baze podatkov, zato mora eden od njima priti drug v redu. Ta vrtenec je varen: brisanje, ki ne uspe ali se prekliče (roll back), na primer pri zaklenjenem zapisu, pusti izvirnik nedotiknjen, nesreča med obema korakoma pa pusti datoteko brez vrstice, ki jo spodnji proces čiščenja (sweep) povrne. Nasprotni vrtenec bi uničil izvirnik e-pošte, ki še vedno obstaja.

**Osamljene datoteke se zberejo.** Vse, kar je ušlo, vključno z datotekami, ki so jih pustila branja pred uvedbo tega čiščenja, odstrani periodično čiščenje `BasePath`, ki primerja vsako datoteko z vrsticami in izbriše tiste, na katere se nobena e-pošta ne nanaša:

| Nastavitev | Z умолчанию | Pomen |
| --- | --- | --- |
| `RawMessages__FileSystem__OrphanCleanupEnabled` | `true` | Vklopi ali izklopi čiščenje |
| `RawMessages__FileSystem__OrphanCleanupIntervalHours` | `24` | Kako pogosto se izvaja |
| `RawMessages__FileSystem__OrphanCleanupGraceHours` | `24` | Datotek, mlajših od tega, se nikoli ne dotikne |
| `RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds` | `300` | Zamika pred prvim zagonom, da se najprej zaključi čakajoča migracija shrambe |

Grace period (obdobje grace) je tisto, kar naredi čiščenje varnim: uvoz zapiše datoteko, preden potrdi vrstico, ki na njo kaže, datoteko, zapisano pred trenutkom, pa ni treba zmotiti z osamljenimi datotekami. Poloviženo `.tmp` datoteke zaradi prekinjenega zapisa se zberejo po istem pravilu. S strežniško komponento `postgres` čiščenje nič ne naredi in celo ne pregleduje direktorija.

## 🔍 Preverjanje arhive {#verifying-an-archive}

Kontrolna vrednost (checksum), zabeležena ob ustvarjanju arhive, omogoča opravljanje preverjanja.

- **Ob prenosu** (`VerifyChecksumOnRead=true`, privzeto) se datoteka izračuna in primerja. Če se vrednosti ne ujemajo, se prenos zavrne z napako HTTP 500.
- **Pri migraciji shranjevanja** se vsaka sporočilo preveri pred kopiranjem, v obeh smerah.

Ker se vrstica metapodatkov nahaja v bazi podatkov, bitov pa lahko so na disku, je primerjava kontrolnih vrednosti edini način, da ugotovimo, da je bila datoteka spremenjena zunaj aplikacije.

## ⚠️ Vesč, ki jo morate vedeti {#things-to-know}

- **Omogočanje ne vključuje preteklih podatkov.** Le poštni arhiv, ki je arhiviran po preklopu, dobi original.
- **Manjka original, kar se zabeleži kot napaka.** Ko zajem zavrne (v sporočilu zgoraj `MaxMessageSizeMb`, brez uporabnega zajema) ali ko zapis v konfigurirano pomembno shranjevalno enoto (backend) ne uspe, log vsebuje napako z identifikatorjem e-pošte in razlogom. E-pošta ostane v arhivu brez svojega originala; ni samodejnega vključevanja preteklih podatkov in ni ponovnih poskusov.
- **Stran s podrobnostmi označi manjkajoč original.** S `RawMessages:Enabled` stran s podrobnostmi prikazuje obvestilo nad glavami (headers). Vpraša shranjevalno enoto, zato je označena tudi datoteka v datotečni sistemi, ki je izginila. Seznam e-pošte nima oznake za vsak vrstec; to bi zavzel preveč prostora v stolpcu statusa.
- **Rekonstrukcija ni sporočilo.** Pri e-pošti brez shranjenega originala vsaka pot prenosu vrne zgrajeno sporočilo in to navede prek `X-Raw-Message-Reconstructed: true`.
- **Datotečni sistem pomeni dve enoti za varnostno kopiranje.** Bazo podatkov in direktorij s sporočili je treba obnoviti skupaj, sicer vrstci preživijo brez vsebine.
- **`VerifyChecksumOnRead` porabi CPU.** Vsak prenos velike e-pošte se dekomprimira in hashira. Funkcijo pustite vklopljeno, razen če ste izmerili težavo; to je edina zaščita pred tiho spremembo na disku.
- **Shranjeni original ni dedupliciran.** Priloga, ki se pojavi v številnih e-poštnih sporočilih, je shranjena enkrat v shrambi prilog, vendar enkrat za vsako e-poštno sporočilo znotraj originala.
- **Brisanje odstrani tudi original.** E-poštno sporočilo, ki ga izbriše politika zadržanja ali ročno, odvzame tudi svoj shranjeni original, datoteko in vrstec. Nič ne ostane v shranjenih podatkih, če ga arhiv ne navaja več.

## 🔗 Poglejte tudi {#see-also}

- [CLI Commands](CLI.md#moving-stored-original-messages) - celoten postopek migracije shranjevanja
- [Setup and Parameters](Setup.md) - vse parametre konfiguracije
- [REST API](API.md#download-original-message) - `/raw` končališče
- [MCP Server](MCP.md#get_email_raw) - orodje `get_email_raw`
- [Backup and Restore](BackupRestore.md) - kaj z amounts kopirati
- [Attachment Deduplication](AttachmentDeduplication.md) - kako so shranjene priloge
