# 📧 Dokumentacija za Mail Archiver {#mail-archiver-documentation}

<div class="docs-lead" markdown>
**Samostojno glejte email arhiviranje — arhivirajte, poiščite in izvozite pošto iz kakršnega koli ponudnika.**
Namestite ga enkrat, shranite vsako sporočilo in ga znova poiščite čez leta.
</div>

<div class="grid cards" markdown>

-   :material-rocket-launch:{ .lg .middle } __Začetek uporabe__

    ---

    Namestite Mail Archiver z Docker Compose in povežite svoj prvi poštanski predal.

    [:octicons-arrow-right-24: Nastavitev in parametri](Setup.md)

-   :material-magnify:{ .lg .middle } __Poiščite karkoli__

    ---

    Iskanje besedila po vseh računih z filtri, razvrščanjem in množinskimi dejanji.

    [:octicons-arrow-right-24: Iskanje pošte](Search.md)

-   :material-api:{ .lg .middle } __Avtomatizirajte ga__

    ---

    Berite svojo arhiv iz skript in AI agentov — API ključi z omejenimi pravicami samo za branje.

    [:octicons-arrow-right-24: REST API](API.md) · [:octicons-arrow-right-24: MCP server](MCP.md)

-   :material-shield-lock:{ .lg .middle } __Zagotovite varnost__

    ---

Dvajček vezana avtentikacija, SSO, beleženje dostopa in politike shranjevanja.

    [:octicons-arrow-right-24: Dvajček vezana avtentikacija](TwoFactor.md) · [:octicons-arrow-right-24: OIDC / SSO](OIDC_Implementation.md)

</div>

## 🛠️ Namestitev in vzdrževanje {#installation-maintenance}

<div class="grid cards" markdown>

-   :material-cog:{ .lg .middle } __Nastavitev in parametri__

    ---

    Vsaka okoljska spremenljivka, Kestrel HTTPS in upravljanje tajnosti.

    [:octicons-arrow-right-24: Preberi](Setup.md)

-   :material-server-network:{ .lg .middle } __Reverse proxy__

    ---

    Postavite Mail Archiver za nginx ali Caddy z TLS terminacijo.

    [:octicons-arrow-right-24: Preberi](ReverseProxy.md)

-   :material-database-arrow-up:{ .lg .middle } __Nadgradnja PostgreSQL__

    ---

    Prehod na novo glavno različico PostgreSQL brez izgube podatkov.

    [:octicons-arrow-right-24: Preberi](PostgreSQLUpgrade.md)

-   :material-database-cog:{ .lg .middle } __Vzdrževanje baze podatkov__

    ---

    VACUUM, ANALYZE in zagotavljanje odzivnosti arhiva čez čas.

    [:octicons-arrow-right-24: Preberi](DatabaseMaintenance.md)

-   :material-backup-restore:{ .lg .middle } __Privetovanje in obnova__

    ---

    Privetirajte bazo podatkov in jo obnovite — vključno z nastavitvami za Proxmox.

    [:octicons-arrow-right-24: Preberi](BackupRestore.md)

-   :material-flask:{ .lg .middle } __Lokalno testno okolje__

    ---

    Zaženite začasno različico lokalno, preden začnete delati na produkciji.

    [:octicons-arrow-right-24: Preberi](LocalTestEnvironment.md)

</div>

## 📥 Uvoz pošte {#getting-mail-in}

<div class="grid cards" markdown>

-   :material-account-plus:{ .lg .middle } __Uvoz računov__

    ---

    Dodajte več računov hkrati iz CSV datoteke.

    [:octicons-arrow-right-24: Preberi](Account-Import.md)

-   :material-email-sync:{ .lg .middle } __Sinhronizacija__

    ---

    Hitra proti polni sinhronizaciji, kontrolne točke in kaj se zgodi, ko sinhronizacija ne uspe.

    [:octicons-arrow-right-24: Preberi](Synchronization.md)

-   :material-console:{ .lg .middle } __CLI pov 命令__

    ---

Uvoz obstoječih arhivov iz ukazov in premikanje shranjenih originalnih sporočil med bazo podatkov in datoteko.

    [:octicons-arrow-right-24: Preberi](CLI.md)

-   :material-upload:{ .lg .middle } __Web uvoz (EML / MBox)__

    ---

    Nalaga MBox datoteko ali ZIP arhiv EML datotek prek brskalnika.

    [:octicons-arrow-right-24: Preberi](Import-EML-MBox.md)

-   :material-inbox:{ .lg .middle } __SMTP vnos__

    ---

    Naj povislji MTA pošlje pošto na vgrajenega SMTP poslušalca in presmeri prejemnike na obstoječe ali samodejno ustvarjene račune.

    [:octicons-arrow-right-24: Preberi](SmtpIngest.md)

-   :material-timer-sand:{ .lg .middle } __Obvladovanje omejitev hitrosti__

    ---

Spremljanje pasovnega širjenja in način, kako se pauzirane sinhronizacije same nadaljujejo.

    [:octicons-arrow-right-24: Preberi](RateLimitHandling.md)

</div>

## 🔍 Delo z arhivom {#working-with-the-archive}

<div class="grid cards" markdown>

-   :material-magnify:{ .lg .middle } __Iskanje pošte__

    ---

    Sintaksa poizvedb, filtri, razvrščanje, straničenje in množinska dejanja.

    [:octicons-arrow-right-24: Preberi](Search.md)

-   :material-progress-clock:{ .lg .middle } __Poslovanja v ozadju__

    ---

    Spremljanje sinhronizacij, uvozov, obnov in izvozov — ter njihovo varno prekličanje.

    [:octicons-arrow-right-24: Preberi](BackgroundJobs.md)

-   :material-swap-horizontal:{ .lg .middle } __Migracija poštanskega predala__

    ---

    Kopiranje pošte med poštanskimi predali ob ohranjanju strukture map.

    [:octicons-arrow-right-24: Preberi](MailboxMigration.md)

-   :material-download:{ .lg .middle } __Izvoz računa (EML / MBox)__

    ---

    Izvoz celotnega računa nazaj kot prenosljivo EML ali MBox arhiv.

    [:octicons-arrow-right-24: Preberi](Export-Account.md)

-   :material-email-lock:{ .lg .middle } __Shranjevanje originalnih sporočil__

    ---

    Sporilo shranite v pridobljeni obliki, da DKIM še vedno potrjuje, izvozi pa so bitno točni.

    [:octicons-arrow-right-24: Preberi](RawMessages.md)

-   :material-content-duplicate:{ .lg .middle } __Deduplikacija prilog__

    ---

Kako se identične priloge shranijo enkrat namesto večkrat.

    [:octicons-arrow-right-24: Preberi](AttachmentDeduplication.md)

-   :material-file-pdf-box:{ .lg .middle } __Predogled XRechnung računov__

    ---

    Berite XML priloge XRechnung kot PDF neposredno v arhivu.

    [:octicons-arrow-right-24: Preberi](EInvoicing.md)

-   :material-calendar-arrow-right:{ .lg .middle } __Preusmerjanje po časovnem oknu__

    ---

    Premikajte starejšo pošto na drug račun, skozi časovna okna.

    [:octicons-arrow-right-24: Preberi](Offload.md)

-   :material-harddisk:{ .lg .middle } __Shranjevanje na račun__

    ---

    Preverite, koliko prostora zaseda vsak poštanski predal.

    [:octicons-arrow-right-24: Preberi](AccountStorage.md)

</div>

## 🔐 Administracija in varnost {#administration-security}

<div class="grid cards" markdown>

-   :material-account-group:{ .lg .middle } __Upravljanje uporabnikov__

    ---

Ustvarjanje uporabnikov, dodeljevanje administrativnih pravic, dodeljevanje dovoljenin za poštanske predale in sprememba lastne gesla.

    [:octicons-arrow-right-24: Preberi](UserManagement.md)

-   :material-two-factor-authentication:{ .lg .middle } __Dvajček vezana avtentikacija__

    ---

Nastavitev TOTP, rezervne kode in postopek v primeru izgube naprave.

    [:octicons-arrow-right-24: Preberi](TwoFactor.md)

-   :material-key-chain:{ .lg .middle } __OIDC / SSO__

    ---

    Prijava prek Entra ID, Authelia ali drugega ponudnika identitete.

    [:octicons-arrow-right-24: Preberi](OIDC_Implementation.md)

-   :material-text-box-search:{ .lg .middle } __Beleženje dostopa__

    ---

    Kdo je odprl, iskal, izvozil ali izbrisal kaj.

    [:octicons-arrow-right-24: Preberi](Logs.md)

-   :material-file-export:{ .lg .middle } __Izvoz revizijskih podatkov__

    ---

Izvoz revizijske zgodovine za potrebe skladnosti.

    [:octicons-arrow-right-24: Preberi](AuditExport.md)

-   :material-lifebuoy:{ .lg .middle } __Nujna okrevanje računa__

    ---

    Ponovno pridobitev dostopa, ko je račun blokiran.

    [:octicons-arrow-right-24: Preberi](EmergencyAccountRecovery.md)

-   :material-delete-sweep:{ .lg .middle } __Politiike shranjevanja__

    ---    Avtomatsko branje s poštn worthega strežnika ali lokalnega arhiva.

    [:octicons-arrow-right-24: Preberi](RetentionPolicies.md)

</div>

## ☁️ Navodila za ponudnike {#provider-guides}

<div class="grid cards" markdown>

-   :material-microsoft:{ .lg .middle } __Registracija aplikacije Azure (M365)__

    ---

    Registrirajte aplikacijo in nastavite politiko shranjevanja za Microsoft 365.

    [:octicons-arrow-right-24: Preberi](AZURE_APP_REGISTRATION_M365.md)

-   :material-domain:{ .lg .middle } __Uvoz poštanskih predalov M365 tenant__

    ---    Bulk-uvoz vseh poštanskih predalov enega tenanta iz enega obrazca.

    [:octicons-arrow-right-24: Preberi](M365TenantImport.md)

-   :material-email-multiple:{ .lg .middle } __Mailcow instance__

    ---

    Centralno izberite poštanske predale in dodelite namenske IMAP gesli za aplikacije.

    [:octicons-arrow-right-24: Preberi](Mailcow.md)

-   :material-account-key:{ .lg .middle } __Osebni Microsoft računi__

    ---

    Outlook.com, Hotmail in M365 Family prek device code flow.

    [:octicons-arrow-right-24: Preberi](MSA_Outlook_Setup.md)

-   :material-google:{ .lg .middle } __Gmail najboljše prakse__

    ---

    Gesla za aplikacije, oznake, izbris (expunge) in Gmailove omejitve hitrosti.

    [:octicons-arrow-right-24: Preberi](GmailBestPractices.md)

-   :material-email-off:{ .lg .middle } __Omejitve Yahoo pošte__

    ---

Kaj Yahoo-jev IMAP in izvozni končni č точки (endpoints) ne bodo naredili.

    [:octicons-arrow-right-24: Preberi](YahooMailExportLimitations.md)

</div>

## 🔌 Programski dostop {#programmatic-access}

<div class="grid cards" markdown>

-   :material-api:{ .lg .middle } __REST API__

    ---    Dostop do arhiva samo za branje z omejenimi API ključi na uporabnika.

    [:octicons-arrow-right-24: Preberi](API.md)

-   :material-robot:{ .lg .middle } __MCP server__

    ---    Razpoložljivost arhiva za AI agente kot odkritih orodij.

    [:octicons-arrow-right-24: Preberi](MCP.md)

</div>

## 🧰 Operacije in razvoj {#operations-development}

<div class="grid cards" markdown>

-   :material-translate:{ .lg .middle } __Jezik in lokalizacija__

    ---

    Sprememba jezika v uporabniškem vmesniku in način dodajanja prevoda.

    [:octicons-arrow-right-24: Preberi](Localization.md)

-   :material-docker:{ .lg .middle } __Docker Compose dnevniki__

    ---

    Branje dnevnikov kontejnerja in sprememba stopnje beleženja (log level).

    [:octicons-arrow-right-24: Preberi](DockerComposeLogs.md)

-   :material-heart-pulse:{ .lg .middle } __Zdravje in metrike__

    ---

    Spremljanje operativnosti (liveness, readiness) in metrik arhiva iz Prometheus ali drugega sistema za spremljanje.

    [:octicons-arrow-right-24: Preberi](Monitoring.md)

-   :material-tag:{ .lg .middle } __Razvojne različice__

    ---

Prehod na razvojno oznako (dev tag) za testiranje prihajajočih sprememb.

    [:octicons-arrow-right-24: Preberi](DevTag.md)

</div>

---

<div class="docs-footer-note" markdown>
:material-pencil: **Ta dokumentacija se nenehno razširja.**
Če opazite napako ali imate predlog, prosimo
[odprite težavo (issue)](https://github.com/s1t5/mail-archiver/issues) ali pošljite pull request.
</div>
