# 📬 SMTP Ingest {#smtp-ingest}

[← Nazaj na indeks dokumentacije](index.md)

## 📋 Pregled {#overview}

SMTP ingest omogoča, da strežnik pošte v zgornjem sloju (Postfix, Mailcow, Exchange, ...) **prek SMTP pošlje** pošto v Mail Archiver, namesto da bi Mail Archiver prešteval poštne predalnike prek IMAP. Gre za vgrajen SMTP poslušalec, ki sprejema sporočila, presloži prejemnike v ovojnici na arhivske račune in arhivira sporočilo po isti poti, ki jo uporabljata sinhronizacija IMAP in Microsoft Graph.

Poslušalec **nikoli ne pošilja pošte**. Nima izhodne vrstice in ni relé. Sporočila brez ustreznih računov in sporočila, ki jih ni mogoče razvrstiti, so sprejeta s `250` in zavržena, tako da se BCC kopija nikoli ne vrne k izvirnemu pošiljatelju ali sproži zanko pošiljanja pošte. Le pri začasni napaki baze podatkov se odgovori s `451`, kar povzroči, da strežnik v zgornjem sloju poskusi ponovno pozneje.

SMTP ingest je **privzeto onemogočen**.

## ⚙️ Konfiguracija {#configuration}

Dodajte razdelek v `appsettings.json` ali nastavite okoljske spremenljivke v svoji datoteki compose. Končne točke (endpoints) so seznam; ponovite ključe `Endpoints__N__...` za več kot eno poslušajočo vtičnico.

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

| Nastavitev | Z умолчанию | Pomen |
|---------|---------|---------|
| `SmtpIngest__Enabled` | `false` | Vklopi poslušalca. |
| `SmtpIngest__Endpoints__N__Address` | `127.0.0.1` | Vmesnik za vezavo. Uporabite `0.0.0.0`, ko MTA teče v drugem kontejnerju. |
| `SmtpIngest__Endpoints__N__Port` | `2525` | Poslušajoča vrata. |
| `SmtpIngest__Endpoints__N__ImplicitTls` | `false` | `false` s certifikatom ponuja **STARTTLS**; `true` pričakuje TLS že od prvega bajta (SMTPS). |
| `SmtpIngest__Endpoints__N__CertificatePath` | empty | Pot do PFX/PKCS#12 certifikata. Brez njega so vrata v besedilni obliki. |
| `SmtpIngest__Endpoints__N__CertificatePassword` | empty | Geslo PFX datoteke. |
| `SmtpIngest__MaxMessageSizeMb` | `100` | Največje sprejeto sporočilo. Večja sporočila bodo zavrnjena med SMTP transakcijo. |
| `SmtpIngest__DefaultFolder` | `INBOX` | Ime mnenika, ki je shranjen pri arhiviranem e-poštnem sporočilu. |
| `SmtpIngest__AcceptUnknownRecipients` | `true` | `true`: sprejmi in zavrni nezemljičen prejemnika s `250`. `false`: zavrni ga pri RCPT s `550`. |
| `SmtpIngest__RequireAuthentication` | `false` | Zahteva AUTH s spodnimi poverilnicami. **Potrebuje certifikat na vsaki končni točki**, poglejte [Authentication needs TLS](#authentication-needs-tls). |
| `SmtpIngest__Username` / `SmtpIngest__Password` | empty | Ena poverilnica, ko je zahtevana avtentikacija. |
| `SmtpIngest__DeliveryLogRetentionDays` | `30` | Starost, pri kateri jih dnevno vzdrževanje baze podatkov odstrani iz dnevnika dostave. `0` jih shrani za vedno. |

Za TLS prepovejte certifikat v kontejner in usmerite `CertificatePath` nanj, na primer `SmtpIngest__Endpoints__0__CertificatePath: /app/certs/smtp.pfx`.
Certifikat se naloži enkrat ob zagonu poslušalca.

## 🧭 Admin Page {#admin-page}

Administratorji dostopajo do strani prek gumba **SMTP Ingest** na strani računov (`/SmtpIngest`).
Strani prikazuje:

- **Status**: ali posluševalec (listener) deluje, konfigurirane končne točke in
  števalnike za sprejete, shranjene, podvojene, neoznačene in neuspešne dostave, poleg
  zadnjega časa prejema in zadnje napake posluševalca.
- **Zasnovanja prejemnikov (Recipient mappings)**: pravila, opisana spodaj. Dodajte,
  urejajte, onemogočite ali izbrišite pravila tukaj.
- **Zadnje dostave (Recent deliveries)**: zadnjih 100 transakcij s pošiljateljem ovojnice,
  prejemniki, rezultat, ciljni račun in podrobnosti o napaki.

Stran je glede na samega posluševalca samo za branje; njegovo omogočanje ali onemogočanje
zahteva spremembo konfiguracije in ponovni zagon.

## 🗺️ Preslikavanja prejemnikov {#recipient-mappings}

Pravilo preslikavanja preslika prejemnika ovojnice na eno ali več arhivskih računov.
Obligi niso občutljive na velike in male črke ter so shranjene kot normalizirane v malih črkah.

| Vrsta | Oblik | Kaj naredi |
|------|---------|--------------|
| **Deliver to account** | natančen naslov (`alice@example.org`) ali `@domain` | Arhivira v izbrani obstoječi račun. Pravilo `@domain` pošlje vsak naslov te domene v isti račun. |
| **Auto-provision account** | le `@domain` | Za vsak naslov prejemnika ponovno uporabi račun z tem e-poštnim naslovom ali ga ustvari (`Provider = IMPORT`) in po želji uporabniku podeli dostop do njega. Le prejemnik ovojnice sproži ustvarjanje; za kandidate v zaglavkih poglejte korak razpoložljivosti 5. |
| **Route by headers** | natančen naslov | Kot kandidate uporablja zaglavja sporočila (`To`, `Cc`, `Bcc`, `Delivered-To`, `X-Original-To`, `X-Envelope-To`, `Envelope-To`, `X-Rcpt-To`), vsakega kandidata ponovno razpoloži in arhivira eno kopijo na vsak rezultatni račun. Izbirni rezervni račun prejme sporočilo, ko nobenn kandidat ne uspe razpoložiti. |

Red razpoložljivosti na prejemnika:

1. Pravilo za natančen naslov ima prednost pred pravilom `@domain`.
2. onemogojena pravila so prezrta.
3. Samodejno zagotavljanje (Auto-provisioning) najprej preveri `lower("EmailAddress")` pri vseh ponudnikih. Obstoječi račun (na primer IMAP račun istega naslova) se ponovno uporabi, nikoli ne ustvari dvojnika. Iskanje in vstavljanje sta serijalizirana z PostgreSQL advisory lock, zato dve hkrati izvedeni dostavi na nov naslov ustvarita en račun.
4. Več prejemnikov ovojnice, ki se razpoloži v isti račun, je deduplicirano; sporočilo je v tistem računu arhivirano enkrat.
5. Samodejno zagotavljanje ustvari račune le za prejemnike ovojnice. Kandidat, pridobljen iz zaglavij sporočila z rule **Route by headers**, ga zagotavlja pošiljatelj, zato pravilo **Auto-provision account** dostavi v ustrezen račun, če ta že obstaja, in nikoli ne ustvari novega za naslov v zaglavju.


Samodejno zagotovljeni računi nimajo IMAP pooblaščenih podatkov, so označeni kot **Import Only** in jih načrtovalec ter ročne akcije sinhronizacije preskočijo. Njihov `LastSync` ostane pri Unix epoch. Če ima pravilo **Owner**, je uporabnik povezan z računom preko `UserMailAccount`; brez lastnika lahko novega računa vidijo le administratorji, dokler ni dodeljen v upravljanju uporabnikov.

## 📬 Mailcow Journaling {#mailcow-journaling}

Mailcow nima vgrajenega arhivskega pusha, zato je journaling sestavljen iz dveh njegovih lastnih funkcij: **BCC map** kopira vsako sporočilo na namenski naslov dnevnika, **transport map** pa usmeri ta naslov na poslušalca (listener). Domena dnevnika ne potrebuje nabiralnika; služi le kot cilj za preusmeritev. Spodnji postopek ustreza preverjenemu testnem vzorcu: mailcow na goli IP brez DNS in brez TLS, domena dnevnika `archive.mailcow.local`.

### Ciljni scenarij {#target-scenario}

Vsako sporočilo v mailcow inštalaciji, tako prihodno kot odhodno, konča v svojem namenskem arhivskem računu v Mail Archiver, brez luken:

- Vsak nabiralnik v domaini dnevnika dobi svoje BCC pravilo (eno prihodno, eno odhodno) na `localpart@archive.mailcow.local`.
- Pravilo Auto-provision na domeni dnevnika vsak poseben naslov dnevnika spremeni v njegov lastni arhivski račun (`Provider = IMPORT`), tako da arhiv en-na-en odraža seznam nabiralnikov.
- Kopije so slepe in poslušalec nikoli ne pošilja pošte, zato kopije ne zavržejo in ne nastane zanka pošte; nedostopen arhiv pomeni ponovni poskus v vrsti (queue retry), ne pa izgubo.
- Sporočilo, ki doseže več računov, je shranjeno enkrat na račun, medtem ko se dvolniki na račun prepoznajo s strani Message-ID.

### Predpogoj {#prerequisites}

- Mailcow je v delu.
  `MAILCOW_HOSTNAME` mora biti nenumerični FQDN, tudi ko ne obstaja DNS zapis: postfix zavrne numerični `myhostname` in se ne zažene.
- Mail Archiver z `SmtpIngest__Enabled: "true"`, poslušalec vezan na `0.0.0.0` in objavljen port (na primer `2525:2525`). Naslednji skok (next hop) mora biti dosegljiv iz postfix kontejnerja: `127.0.0.1` znotraj kontejnerja je sam kontejner, zato uporabite IP gostitelja.

### 1. Usmerite domeno dnevnika na poslušalca {#1-route-the-journal-domain-to-the-listener}

Admin UI: System > Configuration > Routing > Transport Maps, en zapis za vsako mailcow inštalacijo:

- Destination: `archive.mailcow.local` (polni domen po vašem izboru, ki ga nobena poštarna lahko ne uporablja)
- Next Hop: `[mail-archiver-host]:2525` (gostitelj in port poslušalca, gostitelj v oklepajih)

### 2. Kopirajte pošto na naslov dnevnika {#2-copy-mail-to-the-journal-address}

Admin UI: Email > Configuration > Address Rewriting > BCC Maps. Za vsako domeno, ki jo želite beležiti (journaling), največ en prihodni in en odhodni pravilo:

- Local Destination: domena v mailcow, npr. `your-domain.com`
- BCC Type: Recipient-dependent (incoming mail)
- BCC Destination: `journal@archive.mailcow.local`
- Active: enabled
- Drugo pravilo z BCC Type Sender-dependent za odhajajočo pošto

Za domeno obstaja le en prihodni in en odhodni pravilo; namesto dodajanja drugega prilagodite obstoječa pravila. Kopije so slepe, originalni prejemniki jih ne vidijo.

### 3. Ena arhivska conta na nabiralnik (opcijsko) {#3-one-archive-account-per-mailbox-optional}

En naslov dnevnika postavi vsa poštna sporočila dnevnika v en račun. Če želite beležiti vsak nabiralnik v njegov lastni račun, dodelite vsakemu nabiralniku njegovo BCC pravilo z Local Destination nastavljenim na naslov nabiralnika in BCC Destination nastavljenim na `localpart@archive.mailcow.local`. Pravilo z določenim naslovom kot Local Destination je sprejeto le, če ta naslov obstaja kot nabiralnik ali alias v mailcow. Pravilo domene iz koraka 4 ostane veljavno.

### 4. Mapirajte domeno dnevnika v arhivatorju {#4-map-the-journal-domain-in-the-archiver}

Na strani SMTP Ingest (povezana iz strani računov) ustvarite pravilo za `@archive.mailcow.local` z vrsto **Auto-provision account**. Vsak poseben naslov dnevnika nato pripravi svoj račun (`Provider = IMPORT`).

### 5. Preverjanje {#5-verify}

Pošljite pošto na naslov domene in eno iz nje, nato preverite dnevnik dostave na strani SMTP Ingest in na strani računov za samodejno pripravljene račune. Iznotraj mailcow steka:

```bash
printf 'From: test1@mailcow.test\nTo: test2@mailcow.test\nSubject: test\n\n' \
  | docker exec -i mailcowdockerized-postfix-mailcow-1 sendmail -t
```

Števalci na strani SMTP Ingest so v pomembnosti (in-memory) in se ponastavijo ob ponovnem zagonu; sam dnevnik dostave je shranjen v bazi podatkov in preživi ponovni zagon.

### Opombe {#notes}

- Če je arhivator nedosegljiv, Postfix obdrži BCC kopijo v vrsti (queue) in poskuša ponovno; običajna dostava ni blokirana.
- Poslušalec odgovori z `250` za nemappirane ali neanalizirali kopije, zato se BCC kopija dnevnika ne more vrniti k originalnemu pošiljatelju.
- Za šifriranje uporabite STARTTLS končališče s certifikatom in nastavite `smtp_tls_security_level = encrypt` za naslednji skok, ali pa ohranite port za zunaj požarni zid. Implicitno TLS končališče zahteva wrapper mode in ni pokrito z navadnim transport entry zapisom.

## 📦 Kaj se shrani {#what-gets-stored}

- Vsaka ciljna conta prejme svojo vrstico `ArchivedEmail` z isto
  Message-ID, z nastavljenim privzetnim mapo in običajnim postopkom odstranjeve podvojenih sporočil.
  Sporočilo, ki doseže dve konti, se shrani dvakrat, enkrat za vsako konto.
- Zaznavanje podvojenih sporočil poteka na nivoju posameznega konta. Če je konto hkrati sinhroniziran prek IMAP in
  arhivska kopija že obstaja, naslednja IMAP sinhronizacija prepozna Message-ID
  in sporočilo preskoči.
- Ko je vklopljeno **Original Message Storage**, se natančni SMTP `DATA` bajti
  shranijo s virom `smtp`, tako da jih `X-Raw-Message-Source: smtp` prepozna.
  Priloge so vključene v običajno deduplikacijo prilog.
- Dnevnik dostave zabeleži eno vrstico na ciljno konto, poleg vrstic za neprepoznana
  in neuspešna sporočila. Shranjeno e-poštno sporočilo, katerega izvornika ni bilo mogoče zapisati, je zabeleženo
  kot **Stored** s podrobno besedilo. Vrstice, starejše od `DeliveryLogRetentionDays`, odstrani
  vzdrževanje baze podatkov.

## 🔒 Varnostni opombe {#security-notes}

- Zvezžite poslušalca na `127.0.0.1` ali notranje vmesniško. Poslušalec ne
  razkriva seznamu dovoljenih oddaljenih IP naslovov, zato je omrežje okoli njega kontrola dostopa.
- Pred aplikacijo dodajte požarni zid kot drugo plast: omejite
  poslušalni port na naslov ali omrežje MTA z gostiteljskim požarnim zidom, omrežno politiko posojem (container network policy) ali pravilo požarnega zidov na poti, tako da mu ne more doseči nobena druga gostiteljska naprava.
- Uporabite certifikat (STARTTLS ali implicit TLS) in omogočite
  `RequireAuthentication`, ko se MTA povezuje prek nezaupanja vrednega omrežja.
  Avtentikacija deluje le prek TLS, poglejte [Authentication needs TLS](#authentication-needs-tls).
- Poslušalec sprejema le pošto. Nikoli ne odpre odhodnih povezav in nikoli ne
  pošilja obvestil, odbojev ali poročil o statusu dostave.

### Authentication needs TLS {#authentication-needs-tls}

`RequireAuthentication` deluje le na konališču z certifikatom
(`CertificatePath`). Knjižnica SMTP ponuja `AUTH` le na TLS seznahih, nikoli pa na
prostega besedila povezavi. Če nastavite `RequireAuthentication` brez certifikata, se nobena klijentska naprava ne more avtentikirati, vendar je vsak `MAIL FROM` še vedno zavrnjeno z `530 authentication required`.
`530` je trajna napaka, zato zgornji MTA odboji kopijo dnevnika pošiljatelju.
Aplikacija ob zagonu ne opozarja na to kombinacijo.

Za uporabo avtentikacije:

- Nastavite `SmtpIngest__Endpoints__N__CertificatePath` (in `CertificatePassword`) za **vsako**
  konališče. `RequireAuthentication` velja za vsa konališča, vključno s tistimi brez
  certifikata.
- Nastavite `SmtpIngest__ImplicitTls` na `true` za implicitni TLS ali pa naj MTA uporabi STARTTLS
  na konališču.
- Konfigurirajte MTA, da za to naslednjo skok (next hop) uporabi STARTTLS ali implicitni TLS. Povezava, ki
  ostane v obliki prostega besedila, se ne more avtentikirati in je zavrnjen.

## 🛠️ Reševanje težav {#troubleshooting}

- Kartica stanja prikazuje **Not listening** in zadnjo napako, ko je vrata (port)
  že v uporabi ali ko ni mogoče naložiti certifikata. Posluševalec (listener) poskuša
  ponovno vsakih 30 sekund; popravite konfiguracijo in ponovno zaženite ali počakajte na naslednji poskus.
- Sporočilo z rezultatom **Unmapped** je doseglo posluševalca, vendar nobena pravilo ni bilo ujemajoče.
  Dodajte preslikavo (mapping) ali onemogočite `AcceptUnknownRecipients`, da zavrnete neznane prejemnike
  v času RCPT.
- MTA prijavlja `530 authentication required` za vsako sporočilo, čeprav so njegove pooblaševalne informacije (credentials)
  pravilne: končališče (endpoint) nima certifikata, zato `AUTH` nikoli ni ponudeno.
  Poglejte [Authentication needs TLS](#authentication-needs-tls).
- Vrstica **Stored** z podrobnostjo *Archived, but the original message could not be
  stored* je novo e-poštno sporočilo, katerega izvornika ni bilo mogoče zapisati, na primer, ker je
  disk poln. Samo e-poštno sporočilo je arhivirano.
- Vrstica **Failed** vsebuje sporočilo izjema v stolpcu podrobnosti.
  Začasna napaka baze podatkov vrne `451` k MTA, ki sporočilo obdrži v svoji vrstici (queue) in poskuša ponovno.
