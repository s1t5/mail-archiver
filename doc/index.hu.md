# 📧 Mail Archiver Dokumentáció {#mail-archiver-documentation}

<div class="docs-lead" markdown>
**Sajátুপ্তos e-mail archiválás — archiváljon, keressen és exportáljon e-maileket bármely szolgáltatóról.**
Állítsa be egyszer, őrizze meg minden üzenetet, és találja meg újra évekkel később.
</div>

<div class="grid cards" markdown>

-   :material-rocket-launch:{ .lg .middle } __Kezdés__

    ---

    Telepítse a Mail Archivert Docker Compose segítségével, és csatolja az első postafiókját.

    [:octicons-arrow-right-24: Beállítások és paraméterek](Setup.md)

-   :material-magnify:{ .lg .middle } __Bármit megtaláljon__

    ---

    Teljes szövegvadászat minden fiókban, szűrőkkel, rendezéssel és tömeges műveletekkel.

    [:octicons-arrow-right-24: E-mail keresés](Search.md)

-   :material-api:{ .lg .middle } __Automatizálja__

    ---

    Olvasson az archívumból szkriptek és AI ügynökök segítségével — csak olvasható, korlátozott API kulcsokkal.

    [:octicons-arrow-right-24: REST API](API.md) · [:octicons-arrow-right-24: MCP server](MCP.md)

-   :material-shield-lock:{ .lg .middle } __Biztonságosítatlan__

    ---

    Kétfaktoros hitelesítés, SSO, hozzáférési naplózás és megőrzési irányelvek.

    [:octicons-arrow-right-24: Kétfaktoros hitelesítés](TwoFactor.md) · [:octicons-arrow-right-24: OIDC / SSO](OIDC_Implementation.md)

</div>

## 🛠️ Telepítés és karbantartás {#installation-maintenance}

<div class="grid cards" markdown>

-   :material-cog:{ .lg .middle } __Beállítások és paraméterek__

    ---

    Minden környezeti változó, Kestrel HTTPS és a titkok (secrets) kezelése.

    [:octicons-arrow-right-24: Olvasás](Setup.md)

-   :material-server-network:{ .lg .middle } __Reverse proxy__

    ---

    Helyezze a Mail Archivert egy nginx vagy Caddy mögé TLS terminálással.

    [:octicons-arrow-right-24: Olvasás](ReverseProxy.md)

-   :material-database-arrow-up:{ .lg .middle } __PostgreSQL frissítés__

    ---

    Áll transition egy újabb fő PostgreSQL verzióra adatvesztés nélkül.

    [:octicons-arrow-right-24: Olvasás](PostgreSQLUpgrade.md)

-   :material-database-cog:{ .lg .middle } __Adatbázis karbantartás__

    ---

    VACUUM, ANALYZE és az archívum válaszkészségének fenntartása idő:])

    [:octicons-arrow-right-24: Olvasás](DatabaseMaintenance.md)

-   :material-backup-restore:{ .lg .middle } __Mentés és visszaállítás__

    ---

    Adatbázis mentése és visszaállítása — beleértve a Proxmox konfigurációkat is.

    [:octicons-arrow-right-24: Olvasás](BackupRestore.md)

-   :material-flask:{ .lg .middle } __Helyi tesztkörnyezet__

    ---

    Futtasson egy ideiglenes példányt helyileg, mielőtt a termeléshez nyúlna.

    [:octicons-arrow-right-24: Olvasás](LocalTestEnvironment.md)

</div>

## 📥 E-mailek bevitele {#getting-mail-in}

<div class="grid cards" markdown>

-   :material-account-plus:{ .lg .middle } __Fiók importálás__

    ---

    Több fiókot egyszerre hozzáadása CSV fájlból.

    [:octicons-arrow-right-24: Olvasás](Account-Import.md)

-   :material-email-sync:{ .lg .middle } __Szinkronizálás__

    ---

    Gyors vs. teljes szinkronizálás, ellenőrzőpontok (checkpoints), és mi történik, ha megszakad a szinkron.

    [:octicons-arrow-right-24: Olvasás](Synchronization.md)

-   :material-console:{ .lg .middle } __CLI parancsok__

    ---

    Létező archívumok importálása parancssorból, és a tárolt eredeti üzenetek mozgatása az adatbázis és a fájlrendszer között.

    [:octicons-arrow-right-24: Olvasás](CLI.md)

-   :material-upload:{ .lg .middle } __Webes importálás (EML / MBox)__

    ---

    MBox fájl vagy EML fájlokból álló ZIP feltöltése a böngészőn keresztül.

    [:octicons-arrow-right-24: Olvasás](Import-EML-MBox.md)

-   :material-inbox:{ .lg .middle } __SMTP ingest__

    ---

    Engedje, hogy egy upstream MTA küldjön e-maileket egy beépített SMTP listenerhez, és térképezze a címzetteket a létező vagy automatikusan létrehozott fiókokhoz.

    [:octicons-arrow-right-24: Olvasás](SmtpIngest.md)

-   :material-timer-sand:{ .lg .middle } __Sebességkorlát kezelése__

    ---

    Sávszélesség nyomon követése, és a szüneteltetett szinkronizálások automatikus folytatása.

    [:octicons-arrow-right-24: Olvasás](RateLimitHandling.md)

</div>

## 🔍 Az archívummal való munka {#working-with-the-archive}

<div class="grid cards" markdown>

-   :material-magnify:{ .lg .middle } __E-mail keresés__

    ---

    Keresési szintaxis, szűrők, rendezés, oldaltörlés és tömeges műveletek.

    [:octicons-arrow-right-24: Olvasás](Search.md)

-   :material-progress-clock:{ .lg .middle } __Háttérfolyamatok__

    ---

    Szinkronizálások, importálások, visszaállítások és exportok figyelése — és azok biztonságos leállítása.

    [:octicons-arrow-right-24: Olvasás](BackgroundJobs.md)

-   :material-swap-horizontal:{ .lg .middle } __Postafiók migráció__

    ---

    E-mailek másolása postafiókok között a mappastruktúra megőrzésével.

    [:octicons-arrow-right-24: Olvasás](MailboxMigration.md)

-   :material-download:{ .lg .middle } __Fiók exportálás (EML / MBox)__

    ---

    Egy teljes fiók kiírása portábil EML vagy MBox archívumként.

    [:octicons-arrow-right-24: Olvasás](Export-Account.md)

-   :material-email-lock:{ .lg .middle } __Eredeti üzenetek tárolása__

    ---

Az üzenet megőrzése úgy, ahogy megérkezett, hogy a DKIM továbbra is hitelesítsen, és az exportok byte-szinten pontosak legyenek.

    [:octicons-arrow-right-24: Olvasás](RawMessages.md)

-   :material-content-duplicate:{ .lg .middle } __Mellékleteket duplikációmentesen tárolás__

    ---

Hogyan tárolódnak az azonos mellékletek egyszer, nem pedig többször.

    [:octicons-arrow-right-24: Olvasás](AttachmentDeduplication.md)

-   :material-file-pdf-box:{ .lg .middle } __XRechnung számla előnézet__

    ---

    XRechnung XML mellékletek PDF-ként való megtekintése közvetlenül az archívumban.

    [:octicons-arrow-right-24: Olvasás](EInvoicing.md)

-   :material-calendar-arrow-right:{ .lg .middle } __Dátumal alapozott leterhelés__

    ---

    Régebbi e-mailek mozgatása egy másik fiókba, időintervallumokonként.

    [:octicons-arrow-right-24: Olvasás](Offload.md)

-   :material-harddisk:{ .lg .middle } __Fiókonkénti tárolás__

    ---

    Lásd, mennyi helyet foglal elfog minden postafiók.

    [:octicons-arrow-right-24: Olvasás](AccountStorage.md)

</div>

## 🔐 Adminisztráció és biztonság {#administration-security}

<div class="grid cards" markdown>

-   :material-account-group:{ .lg .middle } __Felhasználók kezelése__

    ---

Felhasználók létrehozása, admin jogok megadása, postafiók jogosultságok kiosztása és a saját jelszó megváltoztatása.

    [:octicons-arrow-right-24: Olvasás](UserManagement.md)

-   :material-two-factor-authentication:{ .lg .middle } __Kétfaktoros hitelesítés__

    ---

    TOTP beállítás, mentési kódok, és mit tegyünk, ha egy eszköz elveszik.

    [:octicons-arrow-right-24: Olvasás](TwoFactor.md)

-   :material-key-chain:{ .lg .middle } __OIDC / SSO__

    ---

    Bejelentkezés Entra ID, Authelia vagy más azonosító szolgáltatón keresztül.

    [:octicons-arrow-right-24: Olvasás](OIDC_Implementation.md)

-   :material-text-box-search:{ .lg .middle } __Hozzáférési naplózás__

    ---

    Ki nyitott, keresett, exportált vagy törölt mit.

    [:octicons-arrow-right-24: Olvasás](Logs.md)

-   :material-file-export:{ .lg .middle } __Audit adatok exportálása__

    ---

Az audit nyomvétel exportálása a megfelelőségi ellenőrzésekhez.

    [:octicons-arrow-right-24: Olvasás](AuditExport.md)

-   :material-lifebuoy:{ .lg .middle } __Vészhelyzeti fiókhelyreállítás__

    ---

    Hozzáférés visszaszerzése, ha egy fiók kitiltódott.

    [:octicons-arrow-right-24: Olvasás](EmergencyAccountRecovery.md)

-   :material-delete-sweep:{ .lg .middle } __Megőrzési irányelvek__

    ---

    Automatikus törlés az e-mail szerverről vagy a helyi archívumból.

    [:octicons-arrow-right-24: Olvasás](RetentionPolicies.md)

</div>

## ☁️ Szolgáltatói útmutatók {#provider-guides}

<div class="grid cards" markdown>

-   :material-microsoft:{ .lg .middle } __Azure app regisztráció (M365)__

    ---

Alkalmazás regisztrálása és a Microsoft 365 megőrzési szabályainak konfigurálása.

    [:octicons-arrow-right-24: Olvasás](AZURE_APP_REGISTRATION_M365.md)

-   :material-domain:{ .lg .middle } __M365 tenant postafiók importálás__

    ---

    Egy tenant összes postafiókjának tömeges importálása egyetlen űrlapból.

    [:octicons-arrow-right-24: Olvasás](M365TenantImport.md)

-   :material-email-multiple:{ .lg .middle } __Mailcow példányok__

    ---

    Postafiókok központilag történő kiválasztása és dedikált IMAP alkalmazási jelszavak kiosztása.

    [:octicons-arrow-right-24: Olvasás](Mailcow.md)

-   :material-account-key:{ .lg .middle } __Személyes Microsoft fiókok__

    ---

    Outlook.com, Hotmail és M365 Family a device code flow segítségével.

    [:octicons-arrow-right-24: Olvasás](MSA_Outlook_Setup.md)

-   :material-google:{ .lg .middle } __Gmail legjobb gyakorlatok__

    ---

    Alkalmazási jelszavak, címkék, expunge és a Gmail sebességkorlátai.

    [:octicons-arrow-right-24: Olvasás](GmailBestPractices.md)

-   :material-email-off:{ .lg .middle } __Yahoo mail korlátozások__

    ---

Amit a Yahoo IMAP és export végpontjai nem tesznek meg.

    [:octicons-arrow-right-24: Olvasás](YahooMailExportLimitations.md)

</div>

## 🔌 Programprogramozható hozzáférés {#programmatic-access}

<div class="grid cards" markdown>

-   :material-api:{ .lg .middle } __REST API__

    ---

    Csak olvasható hozzáférés az archívumhoz, korlátozott felhasználónkénti API kulcsokkal.

    [:octicons-arrow-right-24: Olvasás](API.md)

-   :material-robot:{ .lg .middle } __MCP server__

    ---

    Az archívum tesztelhető eszközökként való megjelenítése az AI ügynökök számára.

    [:octicons-arrow-right-24: Olvasás](MCP.md)

</div>

## 🧰 Üzemeltetés és fejlesztés {#operations-development}

<div class="grid cards" markdown>

-   :material-translate:{ .lg .middle } __Nyelv és lokalizáció__

    ---

    A felület nyelvének váltása, és hogyan adjon hozzá fordítást.

    [:octicons-arrow-right-24: Olvasás](Localization.md)

-   :material-docker:{ .lg .middle } __Docker Compose naplók__

    ---

Konténer naplók olvasása és a log szint módosítása.

    [:octicons-arrow-right-24: Olvasás](DockerComposeLogs.md)

-   :material-heart-pulse:{ .lg .middle } __Egészségállapot és metrikák__

    ---

    Liveness, readiness és archívum metrikák figyelése a Prometheus-ból vagy más monitorozó rendszerből.

    [:octicons-arrow-right-24: Olvasás](Monitoring.md)

-   :material-tag:{ .lg .middle } __Fejlesztői verziók__

    ---

    Váltás fejlesztői (dev) tagre a közelgő változások teszteléséhez.

    [:octicons-arrow-right-24: Olvasás](DevTag.md)

</div>

---

<div class="docs-footer-note" markdown>
:material-pencil: **Ezt a dokumentációt folyamatosan bővítjük.**
Ha hibát talál, vagy javaslatát szeretné megosztani, kérjük,
[nyisson meg egy issue-t](https://github.com/s1t5/mail-archiver/issues) vagy küldjön egy pull requestet.
</div>
