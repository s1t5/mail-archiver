# 📧 Mail Archiver Documentatie {#mail-archiver-documentation}

<div class="docs-lead" markdown>
**Zelf-gehost e-mailarchiveren — archiveer, zoek en exporteer e-mail van elke provider.**
Stel het eenmalig in, bewaar elke bericht en vind het jaren later weer terug.
</div>

<div class="grid cards" markdown>

-   :material-rocket-launch:{ .lg .middle } __Aan de slag__

    ---

    Installeer Mail Archiver met Docker Compose en verbind je eerste Postbus.

    [:octicons-arrow-right-24: Setup en parameters](Setup.md)

-   :material-magnify:{ .lg .middle } __Alles vinden__

    ---

    Volledige tekstzoekopdrachten over elk Account, met filters, sortering en bulkacties.

    [:octicons-arrow-right-24: Mail zoeken](Search.md)

-   :material-api:{ .lg .middle } __Automatiseer het__

    ---

    Lees je Archief uit scripts en AI-agenten — alleen-lezen, beperkte API-sleutels.

    [:octicons-arrow-right-24: REST API](API.md) · [:octicons-arrow-right-24: MCP server](MCP.md)

-   :material-shield-lock:{ .lg .middle } __Beveilig het__

    ---

    Twee-factor authenticatie, SSO, toegang-logging en Bewaring-beleid.

    [:octicons-arrow-right-24: Twee-factor auth](TwoFactor.md) · [:octicons-arrow-right-24: OIDC / SSO](OIDC_Implementation.md)

</div>

## 🛠️ Installatie & Onderhoud {#installation-maintenance}

<div class="grid cards" markdown>

-   :material-cog:{ .lg .middle } __Setup en parameters__

    ---

    Elke omgevingsvariabele, Kestrel HTTPS en secrets management.

    [:octicons-arrow-right-24: Lezen](Setup.md)

-   :material-server-network:{ .lg .middle } __Reverse proxy__

    ---

    Plaats Mail Archiver achter nginx of Caddy met TLS-terminatie.

    [:octicons-arrow-right-24: Lezen](ReverseProxy.md)

-   :material-database-arrow-up:{ .lg .middle } __PostgreSQL upgrade__

    ---

    Ga over naar een nieuwe belangrijke PostgreSQL-versie zonder gegevens te verliezen.

    [:octicons-arrow-right-24: Lezen](PostgreSQLUpgrade.md)

-   :material-database-cog:{ .lg .middle } __Database onderhoud__

    ---

    VACUUM, ANALYZE en het Archief responsief houden over de tijd.

    [:octicons-arrow-right-24: Lezen](DatabaseMaintenance.md)

-   :material-backup-restore:{ .lg .middle } __Back-up en herstel__

    ---

    Maak een Back-up van de database en voer een Herstel uit — inclusief Proxmox-opstellingen.

    [:octicons-arrow-right-24: Lezen](BackupRestore.md)

-   :material-flask:{ .lg .middle } __Lokale testomgeving__

    ---

    Draai lokaal een tijdelijke instantie voordat je de productie aanraakt.

    [:octicons-arrow-right-24: Lezen](LocalTestEnvironment.md)

</div>

## 📥 E-mail binnenhalen {#getting-mail-in}

<div class="grid cards" markdown>

-   :material-account-plus:{ .lg .middle } __Account import__

    ---

    Voeg veel Accounts tegelijk toe vanuit een CSV-bestand.

    [:octicons-arrow-right-24: Lezen](Account-Import.md)

-   :material-email-sync:{ .lg .middle } __Synchronisatie__

    ---

    Snelle vs. volledige synchronisatie, checkpoints, en wat er gebeurt als een synchronisatie mislukt.

    [:octicons-arrow-right-24: Lezen](Synchronization.md)

-   :material-console:{ .lg .middle } __CLI commando's__

    ---

    Importeer bestaande Archieven via de command line, en verplaats opgeslagen originele
    berichten tussen de database en het bestandssysteem.

    [:octicons-arrow-right-24: Lezen](CLI.md)

-   :material-upload:{ .lg .middle } __Web import (EML / MBox)__

    ---

    Upload een MBox-bestand of een ZIP met EML-bestanden via de browser.

    [:octicons-arrow-right-24: Lezen](Import-EML-MBox.md)

-   :material-inbox:{ .lg .middle } __SMTP ingest__

    ---

    Laat een upstream MTA e-mail pushen naar een ingebouwde SMTP-listener en koppel ontvangers
    aan bestaande of automatisch aangemaakte Accounts.

    [:octicons-arrow-right-24: Lezen](SmtpIngest.md)

-   :material-timer-sand:{ .lg .middle } __Rate limit afhandeling__

    ---

    Bandbreedte-tracking, en hoe gepauzeerde synchronisaties vanzelf hervatten.

    [:octicons-arrow-right-24: Lezen](RateLimitHandling.md)

</div>

## 🔍 Werken met het Archief {#working-with-the-archive}

<div class="grid cards" markdown>

-   :material-magnify:{ .lg .middle } __Mail zoeken__

    ---

    Query-syntaxis, filters, sortering, paginering en bulkacties.

    [:octicons-arrow-right-24: Lezen](Search.md)

-   :material-progress-clock:{ .lg .middle } __Achtergrondtaken__

    ---

    Houd synchronisaties, imports, herstels en exports in de gaten — en annuleer ze veilig.

    [:octicons-arrow-right-24: Lezen](BackgroundJobs.md)

-   :material-swap-horizontal:{ .lg .middle } __Postbus migratie__

    ---

    Kopieer e-mail tussen Postbussen terwijl de Map-structuur behouden blijft.

    [:octicons-arrow-right-24: Lezen](MailboxMigration.md)

-   :material-download:{ .lg .middle } __Account export (EML / MBox)__

    ---

    Schrijf een heel Account weg als een draagbaar EML- of MBox-Archief.

    [:octicons-arrow-right-24: Lezen](Export-Account.md)

-   :material-email-lock:{ .lg .middle } __Originele berichtopslag__

    ---

    Bewaar het bericht zoals ontvangen, zodat DKIM nog steeds valideert en exports byte-exact zijn.

    [:octicons-arrow-right-24: Lezen](RawMessages.md)

-   :material-content-duplicate:{ .lg .middle } __Bijlage Deduplicatie__

    ---

    Hoe identieke Bijlagen één keer in plaats van meerdere keren worden opgeslagen.

    [:octicons-arrow-right-24: Lezen](AttachmentDeduplication.md)

-   :material-file-pdf-box:{ .lg .middle } __XRechnung factuurvoorbeeld__

    ---

    Lees XRechnung XML Bijlagen als een PDF direct in het Archief.

    [:octicons-arrow-right-24: Lezen](EInvoicing.md)

-   :material-calendar-arrow-right:{ .lg .middle } __Datum-venster offload__

    ---

    Verplaats oudere e-mail naar een ander Account, venster voor venster.

    [:octicons-arrow-right-24: Lezen](Offload.md)

-   :material-harddisk:{ .lg .middle } __Opslag per Account__

    ---

    Zie hoeveel ruimte elke Postbus inneemt.

    [:octicons-arrow-right-24: Lezen](AccountStorage.md)

</div>

## 🔐 Administratie & Beveiliging {#administration-security}

<div class="grid cards" markdown>

-   :material-account-group:{ .lg .middle } __Gebruikersbeheer__

    ---

    Maak gebruikers aan, verleen admin-rechten, wijs Postbus machtigingen toe en wijzig je
    eigen wachtwoord.

    [:octicons-arrow-right-24: Lezen](UserManagement.md)

-   :material-two-factor-authentication:{ .lg .middle } __Twee-factor authenticatie__

    ---

    TOTP-instelling, reservecodes, en wat te doen als een apparaat verloren gaat.

    [:octicons-arrow-right-24: Lezen](TwoFactor.md)

-   :material-key-chain:{ .lg .middle } __OIDC / SSO__

    ---

    Inloggen via Entra ID, Authelia of een andere identity provider.

    [:octicons-arrow-right-24: Lezen](OIDC_Implementation.md)

-   :material-text-box-search:{ .lg .middle } __Toegang-logging__

    ---

    Wie heeft wat geopend, gezocht, geëxporteerd of verwijderd.

    [:octicons-arrow-right-24: Lezen](Logs.md)

-   :material-file-export:{ .lg .middle } __Auditdata export__

    ---

    Exporteer het auditspoor voor compliance-beoordelingen.

    [:octicons-arrow-right-24: Lezen](AuditExport.md)

-   :material-lifebuoy:{ .lg .middle } __Noodgeval Account herstel__

    ---

    Krijg weer toegang wanneer een Account is buitengesloten.

    [:octicons-arrow-right-24: Lezen](EmergencyAccountRecovery.md)

-   :material-delete-sweep:{ .lg .middle } __Bewaring-beleid__

    ---

    Automatische verwijdering van de e-mailserver of het lokale Archief.

    [:octicons-arrow-right-24: Lezen](RetentionPolicies.md)

</div>

## ☁️ Provider Gidsen {#provider-guides}

<div class="grid cards" markdown>

-   :material-microsoft:{ .lg .middle } __Azure app registratie (M365)__

    ---

    Registreer een app en configureer Bewaring voor Microsoft 365.

    [:octicons-arrow-right-24: Lezen](AZURE_APP_REGISTRATION_M365.md)

-   :material-domain:{ .lg .middle } __M365 tenant Postbus import__

    ---

    Bulk-importeer elke Postbus van een tenant vanuit één enkel formulier.

    [:octicons-arrow-right-24: Lezen](M365TenantImport.md)

-   :material-email-multiple:{ .lg .middle } __Mailcow instanties__

    ---

    Selecteer Postbussen centraal en wijs toegewijde IMAP app-wachtwoorden toe.

    [:octicons-arrow-right-24: Lezen](Mailcow.md)

-   :material-account-key:{ .lg .middle } __Persoonlijke Microsoft Accounts__

    ---

    Outlook.com, Hotmail en M365 Family via device code flow.

    [:octicons-arrow-right-24: Lezen](MSA_Outlook_Setup.md)

-   :material-google:{ .lg .middle } __Gmail best practices__

    ---

    App-wachtwoorden, labels, expunge en de rate limits van Gmail.

    [:octicons-arrow-right-24: Lezen](GmailBestPractices.md)

-   :material-email-off:{ .lg .middle } __Yahoo mail beperkingen__

    ---

    Wat de IMAP- en export-endpoints van Yahoo niet zullen doen.

    [:octicons-arrow-right-24: Lezen](YahooMailExportLimitations.md)

</div>

## 🔌 Programmatische Toegang {#programmatic-access}

<div class="grid cards" markdown>

-   :material-api:{ .lg .middle } __REST API__

    ---

    Alleen-lezen toegang tot het Archief met beperkte per-gebruiker API-sleutels.

    [:octicons-arrow-right-24: Lezen](API.md)

-   :material-robot:{ .lg .middle } __MCP server__

    ---

    Stel het Archief beschikbaar voor AI-agenten als ontdekbare tools.

    [:octicons-arrow-right-24: Lezen](MCP.md)

</div>

## 🧰 Operaties & Ontwikkeling {#operations-development}

<div class="grid cards" markdown>

-   :material-translate:{ .lg .middle } __Taal en lokalisatie__

    ---

    Schakel de taal van de interface en hoe je een vertaling toevoegt.

    [:octicons-arrow-right-24: Lezen](Localization.md)

-   :material-docker:{ .lg .middle } __Docker Compose logs__

    ---

    Lees container-logs en wijzig het log-niveau.

    [:octicons-arrow-right-24: Lezen](DockerComposeLogs.md)

-   :material-heart-pulse:{ .lg .middle } __Gezondheid en metrieken__

    ---

    Houd liveness, readiness en Archief-metrieken in de gaten via Prometheus of een ander monitoringsysteem.

    [:octicons-arrow-right-24: Lezen](Monitoring.md)

-   :material-tag:{ .lg .middle } __Ontwikkelingsversies__

    ---

    Schakel over naar een dev-tag om aankomende wijzigingen te testen.

    [:octicons-arrow-right-24: Lezen](DevTag.md)

</div>

---

<div class="docs-footer-note" markdown>
:material-pencil: **Deze documentatie wordt continu uitgebreid.**
Als je een fout ziet of een suggestie hebt, [open dan een issue](https://github.com/s1t5/mail-archiver/issues) of dien een pull request in.
</div>
