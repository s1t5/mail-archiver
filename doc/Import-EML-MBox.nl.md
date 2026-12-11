# 📥 Mail importeren in de Web UI (EML / MBox) {#importing-mail-in-the-web-ui-eml-mbox}

[← Terug naar de documentatie-index](index.md)

## 📋 Overzicht {#overview}

Naast de [command line interface](CLI.md) en de
[CSV account import](Account-Import.md), kan Mail Archiver een bestaand
mail-archief **via de webinterface** importeren. Er zijn twee uploadformulieren:

| Formulier | Geaccepteerd bestand | Resultaat |
|------|---------------|--------|
| **Import MBox** | `.mbox`, `.mbx` | Elke bericht in het bestand wordt geïmporteerd in **één** map die u kiest |
| **Import EML** | `.zip` met `.eml` bestanden | De **mapstructuur binnen de ZIP** bepaalt waar elk bericht terechtkomt |

Beide formulieren archiveren de berichten in een bestaand Mail Archiver account, beide draaien
als **achtergrondtaken**, en beide **slaan duplicaten automatisch over** — het twee keer
importeren van hetzelfde bestand maakt geen tweede kopie aan.

> 💡 **Tip**: Als uw archief al als bestand op de server staat, heeft de
> [CLI](CLI.md) de voorkeur. Dit voorkomt de upload via de browser en is de
> betere keuze voor archieven van meerdere gigabytes.

## 🧭 Toegang {#access}

1. Open **Mail Accounts** in het hoofdmenu.
2. Gebruik het vervolgkeuzemenu **Import** boven de accountlijst en kies
   **Import MBox** of **Import EML**.

De formulieren zijn beschikbaar voor **admins** (alle accounts) en **self managers**
(de accounts die aan hen zijn toegewezen); zie
[User Management](UserManagement.md#-user-account-permissions). Alleen **ingeschakelde**
accounts worden aangeboden als importdoelen — een uitgeschakeld account kan niet worden geselecteerd.

## 📨 Import MBox {#import-mbox}

MBox is het formaat dat door de meeste mailclients wordt gebruikt voor geëxporteerde mappen, en door
`mbox`-stijl back-ups.

| Veld | Betekenis |
|-------|---------|
| **MBox File** | Het `.mbox` / `.mbx` bestand om te uploaden |
| **Target Account** | Het Mail Archiver account dat de berichten ontvangt |
| **Target Folder** | De map waarin de berichten worden geïmporteerd. Kies één uit de bestaande mappenlijst van het account, of typ een nieuwe naam — een map die nog niet bestaat, wordt **automatisch aangemaakt** tijdens de import. Standaard is `INBOX`. |

Alle berichten in het bestand worden geïmporteerd in die enkele doelmap. Het MBox-
bestand zelf bevat geen mapinformatie, dus de structuur van de oorspronkelijke
postbus wordt niet gereconstrueerd — als u dat nodig heeft, gebruik dan de EML/ZIP-route.

## 🗂️ Import EML {#import-eml}

EML-import verwacht een **ZIP-archief** waarvan de items `.eml`-bestanden zijn.

- `.eml`-bestanden in de **root** van de ZIP worden geïmporteerd in `INBOX`.
- `.eml`-bestanden in een **submap** worden geïmporteerd in een map met de **dezelfde
  naam** als die submap.

Een ZIP die als volgt is opgebouwd:

```
mailbox.zip
├── 2024-invoice.eml            → INBOX
├── Archive/
│   └── old-message.eml         → Archive
└── Projects/
    └── 2026/
        └── kickoff.eml         → Projects/2026
```

herstelt de mappenboom samen met de berichten. Individuele `.eml`-bestanden kunnen
worden geüpload door ze eerst in een ZIP te verpakken (`zip emails.zip *.eml`).

## ⚙️ Gedeeld gedrag {#shared-behaviour}

Beide formulieren gedragen zich op dezelfde manier zodra u op **Start Import** drukt:

- **Bestandsgrootte limiet** — geconfigureerd met `Upload__MaxFileSizeGB` (standaard **10 GB**).
  Het formulier toont de huidige limiet naast de bestandsselectie.
- **Achtergrondverwerking** — de upload wordt in de wachtrij geplaatst als een taak; u hoeft
  de browser niet open te houden.
- **Afhandeling van duplicaten** — berichten die al in het archief staan, worden overgeslagen
  en apart geteld. Duplicaten worden gematcht op de `Message-ID` header,
  de onderwerpregel en de verzenddatum (binnen één dag). Wanneer de inkomende
  bericht of de gearchiveerde kopie geen bruikbare `Message-ID` heeft, matcht de importer
  ook op afzender, ontvangers, onderwerp en verzendtijd binnen twee seconden. Twee
  echte maar verschillende Message-IDs worden altijd behandeld als twee verschillende mails.
- **Ongeldige invoer** — onleesbare bestanden worden individueel overgeslagen en gerapporteerd op
  de statuspagina in plaats van de hele import af te breken.
- **Voortgang** — u wordt rechtstreeks naar de statuspagina van de taak geleid, die de
  taak-ID, bestandsnaam, bestandsgrootte, status, verwerkte/totale berichten en de lopende
  tellingen toont. Dezelfde taak verschijnt ook op de [Jobs](BackgroundJobs.md) pagina.
- **Annuleren** — een lopende import kan worden geannuleerd vanaf de statuspagina. De
  berichten die tot dat moment zijn geïmporteerd, blijven in het archief.
- **Audit trail** — de import wordt geschreven naar het [access log](Logs.md), en de
  opslagwaarde per account wordt daarna bijgewerkt (zie
  [Per-Account Storage](AccountStorage.md)).

### Taakstatussen {#job-statuses}

`Queued` → `Running` → `Completed` / `Failed` / `Cancelled`

Een voltooide taak rapporteert hoeveel berichten zijn geïmporteerd, hoeveel zijn mislukt en hoeveel
zijn overgeslagen als duplicaten — bijvoorbeeld
*"1420 geïmporteerd, 3 mislukt, 87 duplicaten"*. Bij een succesvolle import wordt het geüploade
bestand van de server verwijderd; mislukte items worden bewaard voor de levensduur van de
taak, zodat u kunt zien wat er is afgewezen.

## ⚠️ Aandachtspunten {#things-to-watch-out-for}

- **Verkeerd bestandstype** — de upload wordt geweigerd, tenzij de extensie een van
  `.mbox`, `.eml` of `.zip` is. De selector van het EML-formulier accepteert alleen `.zip`, de MBox-
  formulier alleen `.mbox` en `.mbx`.
- **"0 geïmporteerd, N duplicaten"** — dit is geen fout. De berichten staan al
  in het archief, waarschijnlijk door een eerdere import of synchronisatie van dezelfde bron.
- **Zeer grote archieven** — een MBox-bestand wordt bericht voor bericht gelezen, dus een
  bestand van meerdere gigabytes duurt even, zelfs op de achtergrond. Houd de voortgang in de
  gaten op de statuspagina in plaats van opnieuw te uploaden.
- **Beschikbare schijfruimte** — het geüploade bestand wordt tijdelijk op de server opgeslagen en
  heeft ruimte nodig naast uw archiefdatabase.
- **Mapnamen met speciale tekens** — mapnamen worden overgenomen uit de ZIP-
  paden of uw invoer; controleer de mappenlijst van het account na de import als u
  ongebruikelijke tekens heeft gebruikt.

## 🔗 Gerelateerde documentatie {#related-documentation}

- [CLI commands](CLI.md) — importeren vanuit een gemounte directory
- [Account Import (CSV)](Account-Import.md) — veel accounts tegelijk toevoegen
- [Background Jobs](BackgroundJobs.md) — het monitoren en annuleren van importtaken
- [Exporting a Mail Account](Export-Account.md) — de omgekeerde richting
- [Setup and Parameters](Setup.md) — `Upload__*` instellingen
