# 📬 SMTP Ingest {#smtp-ingest}

[← Terug naar de Documentatie Index](index.md)

## 📋 Overzicht {#overview}

SMTP ingest stelt een upstream mailserver (Postfix, Mailcow, Exchange, ...) in staat om mail naar Mail Archiver te **pushen** via SMTP, in plaats van dat Mail Archiver postbussen controleert via IMAP. Het is een ingebouwde SMTP-listener die berichten accepteert, de envelope-ontvangers koppelt aan archive accounts en het bericht archiveert via hetzelfde pad dat de IMAP- en Microsoft Graph-synchronisatie gebruiken.

De listener **verstuurt nooit mail**. Het heeft geen uitgaande wachtrij en geen relay. Berichten zonder een overeenkomend account en berichten die niet geparsed kunnen worden, worden geaccepteerd met `250` en weggegooid, zodat een BCC-kopie nooit kan terugbouncen naar de oorspronkelijke verzender of een mail-loop kan starten. Alleen bij een tijdelijke databasefout wordt `451` geantwoord, waardoor de upstream server later opnieuw probeert.

SMTP ingest staat **standaard uitgeschakeld**.

## ⚙️ Configuratie {#configuration}

Voeg de sectie toe aan `appsettings.json` of stel de omgevingsvariabelen in in je compose-bestand. Endpoints zijn een lijst; herhaal de `Endpoints__N__...`-sleutels voor meer dan één luisterende socket.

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

| Instelling | Standaard | Betekenis |
|---------|---------|---------|
| `SmtpIngest__Enabled` | `false` | Schakelt de listener in. |
| `SmtpIngest__Endpoints__N__Address` | `127.0.0.1` | Interface om aan te binden. Gebruik `0.0.0.0` wanneer de MTA in een andere container draait. |
| `SmtpIngest__Endpoints__N__Port` | `2525` | Luisterpoort. |
| `SmtpIngest__Endpoints__N__ImplicitTls` | `false` | `false` met een certificaat biedt **STARTTLS**; `true` verwacht TLS vanaf de eerste byte (SMTPS). |
| `SmtpIngest__Endpoints__N__CertificatePath` | leeg | Pad naar een PFX/PKCS#12-certificaat. Zonder dit is de poort plain text. |
| `SmtpIngest__Endpoints__N__CertificatePassword` | leeg | Wachtwoord van het PFX-bestand. |
| `SmtpIngest__MaxMessageSizeMb` | `100` | Grootste geaccepteerde bericht. Grotere berichten worden geweigerd tijdens de SMTP-transactie. |
| `SmtpIngest__DefaultFolder` | `INBOX` | Mapnaam opgeslagen op de gearchiveerde e-mail. |
| `SmtpIngest__AcceptUnknownRecipients` | `true` | `true`: accepteer en laat een niet-gemapte ontvanger vallen met `250`. `false`: weiger deze bij RCPT met `550`. |
| `SmtpIngest__RequireAuthentication` | `false` | Vereist AUTH met de onderstaande inloggegevens. **Vereist een certificaat op elk endpoint**, zie [Authentication needs TLS](#authentication-needs-tls). |
| `SmtpIngest__Username` / `SmtpIngest__Password` | leeg | Enkele inloggegevens geaccepteerd wanneer authenticatie vereist is. |
| `SmtpIngest__DeliveryLogRetentionDays` | `30` | Leeftijd waarbij rijen in het leveringslogboek worden verwijderd door de dagelijkse database-onderhoudsbeurt. `0` houdt ze voor altijd vast. |

Voor TLS, mount het certificaat in de container en wijs `CertificatePath` ernaar, bijvoorbeeld `SmtpIngest__Endpoints__0__CertificatePath: /app/certs/smtp.pfx`.
Het certificaat wordt één keer geladen wanneer de listener start.

## 🧭 Adminpagina {#admin-page}

Admins bereiken de pagina via de **SMTP Ingest** knop op de accountspagina
(`/SmtpIngest`). Het
toont:

- **Status**: of de listener draait, de geconfigureerde endpoints en
  tellers voor geaccepteerde, opgeslagen, dubbele, niet-gemapte en mislukte leveringen, plus
  de laatste ontvangen tijd en de laatste listener-fout.
- **Recipient mappings**: de regels die hieronder worden beschreven. Voeg ze hier toe, bewerk ze, schakel ze uit of verwijder ze.
- **Recent deliveries**: de laatste 100 transacties met envelope sender,
  ontvangers, resultaat, target account en foutdetails.

De pagina is alleen-lezen met betrekking tot de listener zelf; het inschakelen of uitschakelen
hiervan vereist een wijziging in de configuratie en een herstart.

## 🗺️ Recipient Mappings {#recipient-mappings}

Een mappingregel koppelt een envelope-ontvanger aan één of meerdere Archief-accounts.
Patronen zijn niet hoofdlettergevoelig en worden genormaliseerd opgeslagen in kleine letters.

| Soort | Patroon | Wat het doet |
|------|---------|--------------|
| **Deliver to account** | exact adres (`alice@example.org`) of `@domain` | Archiveert in het geselecteerde bestaande account. Een `@domain`-regel stuurt elk adres van dat domein naar hetzelfde account. |
| **Auto-provision account** | `@domain` alleen | Voor elk ontvangeradres wordt het account met dat e-mailadres hergebruikt of wordt er een aangemaakt (`Provider = IMPORT`) en krijgt optioneel een gebruiker toegang. Alleen de envelope-ontvanger triggert de aanmaak; zie resolstiestap 5 voor header-kandidaten. |
| **Route by headers** | exact adres | Gebruikt de message headers (`To`, `Cc`, `Bcc`, `Delivered-To`, `X-Original-To`, `X-Envelope-To`, `Envelope-To`, `X-Rcpt-To`) als kandidaten, lost elke kandidaat opnieuw op en archiveert één kopie per resulterend account. Een optioneel fallback-account ontvangt het bericht wanneer geen enkele kandidaat wordt opgelost. |

Resolutievolgorde per ontvanger:

1. Een regel voor een exact adres gaat voor op een `@domain`-regel.
2. Uitgeschakelde regels worden genegeerd.
3. Auto-provisioning controleert eerst `lower("EmailAddress")` over alle providers. Een
   bestaand account (bijvoorbeeld een IMAP-account van hetzelfde adres) wordt hergebruikt,
   nooit gedupliceerd. De lookup en de insert zijn geserialiseerd met een PostgreSQL
   advisory lock, zodat twee gelijktijdige leveringen naar een nieuw adres één
   account aanmaken.
4. Meerdere envelope-ontvangers die naar hetzelfde account leiden, worden onderworpen aan Deduplicatie;
   het bericht wordt één keer in dat account gearchiveerd.
5. Auto-provisioning maakt alleen accounts aan voor envelope-ontvangers. Een kandidaat die wordt
   overgenomen uit de message headers door een **Route by headers**-regel wordt door de verzender verstrekt, dus een
   **Auto-provision account**-regel levert aan het overeenkomstige account wanneer dit al bestaat
   en maakt nooit een account aan voor een header-adres.

Auto-geprovisioneerde accounts hebben geen IMAP-gegevens, zijn gemarkeerd als **Import Only** en
worden overgeslagen door de scheduler en handmatige Synchronisatie-acties. Hun `LastSync` blijft op
de Unix epoch staan. Als een regel een **Owner** heeft, wordt de gebruiker aan het account gekoppeld via
`UserMailAccount`; zonder eigenaar kunnen alleen admins het nieuwe account zien totdat het
is toegewezen in user management.

## 📬 Mailcow Journaling {#mailcow-journaling}

Mailcow heeft geen ingebouwde archive push, dus journaling is opgebouwd uit twee van zijn
eigen functies: een **BCC map** kopieert elk bericht naar een specifiek journal-adres, en een
**transport map** stuurt dat adres door naar de listener. Het journal-domein heeft geen Postbus nodig; het dient alleen als doorstuurdoel.
De onderstaande handleiding komt overeen met een geverifieerde testopstelling: mailcow op een bare IP
zonder DNS en zonder TLS, journal-domein `archive.mailcow.local`.

### Doelscenario {#target-scenario}

Elk bericht van de mailcow-instantie, zowel inkomend als uitgaand, komt terecht in zijn
eigen specifieke archive Account in Mail Archiver, zonder gaten:

- Elke Postbus van een gejournaliseerd domein krijgt zijn eigen BCC-regels (één inkomend, één
  uitgaand) naar `localpart@archive.mailcow.local`.
- De Auto-provision regel op het journal-domein maakt van elk afzonderlijk journal-
  adres een eigen archive Account (`Provider = IMPORT`), zodat het Archief
  de Postbus-lijst één-op-één spiegelt.
- De kopieën zijn blind en de listener stuurt nooit mail, dus geen kopie-bounces
  en geen mail-loops; een onbereikbaar archiver betekent een wachtrij-retry, geen
  verlies.
- Een bericht dat meerdere Accounts bereikt, wordt één keer per Account opgeslagen, en
  duplicaten per Account worden herkend via Message-ID.

### Vereisten {#prerequisites}

- Mailcow draait.
  `MAILCOW_HOSTNAME` moet een niet-numerieke FQDN zijn, zelfs als er geen DNS-record
  bestaat: postfix wijst een numerieke `myhostname` af en start niet op.
- Mail Archiver met `SmtpIngest__Enabled: "true"`, listener gebonden aan
  `0.0.0.0` en het poortnummer gepubliceerd (bijvoorbeeld `2525:2525`). De volgende hop
  moet bereikbaar zijn vanuit de postfix-container: `127.0.0.1` binnen de
  container is de container zelf, dus gebruik het IP van de host.

### 1. Route het journal-domein naar de listener {#1-route-the-journal-domain-to-the-listener}

Admin UI: System > Configuration > Routing > Transport Maps, één vermelding per
mailcow-installatie:

- Destination: `archive.mailcow.local` (een dummy-domein naar keuze, niet gebruikt door een Postbus)
- Next Hop: `[mail-archiver-host]:2525` (host en poort van de listener, host tussen vierkante haken)

### 2. Kopieer mail naar het journal-adres {#2-copy-mail-to-the-journal-address}

Admin UI: Email > Configuration > Address Rewriting > BCC Maps. Per domein dat u
wilt journaliseren, maximaal één inkomende en één uitgaande regel:

- Local Destination: het domein in mailcow, bijv. `your-domain.com`
- BCC Type: Recipient-dependent (inkomende mail)
- BCC Destination: `journal@archive.mailcow.local`
- Active: enabled
- Tweede regel met BCC Type Sender-dependent voor uitgaande mail

Er bestaat slechts één inkomende en één uitgaande regel per domein; pas bestaande
regels aan in plaats van een tweede toe te voegen. De kopieën zijn blind, de oorspronkelijke
ontvangers zien ze niet.

### 3. Eén archive Account per Postbus (optioneel) {#3-one-archive-account-per-mailbox-optional}

Eén enkel journal-adres plaatst alle journal-mail in één Account. Om elke Postbus
in een eigen Account te journaliseren, geeft u elke Postbus een eigen BCC-regel met
Local Destination ingesteld op het Postbus-adres en BCC Destination ingesteld op
`localpart@archive.mailcow.local`. Een regel met een specifiek adres als Local
Destination wordt alleen geaccepteerd als dat adres bestaat als een Postbus of alias in
mailcow. De domeinregel uit stap 4 blijft van kracht.

### 4. Map het journal-domein in de archiver {#4-map-the-journal-domain-in-the-archiver}

Maak op de SMTP Ingest-pagina (gelinkt vanaf de accounts-pagina) een regel aan voor
`@archive.mailcow.local` met het type **Auto-provision account**. Elk afzonderlijk
journal-adres zorgt vervolgens voor zijn eigen Account (`Provider = IMPORT`).

### 5. Verifiëren {#5-verify}

Stuur een mail naar een adres van het domein en één vanuit het domein, en controleer dan het
leveringslogboek op de SMTP Ingest-pagina en de accounts-pagina voor de
auto-geprovisioneerde Accounts. Vanuit de mailcow-stack:

```bash
printf 'From: test1@mailcow.test\nTo: test2@mailcow.test\nSubject: test\n\n' \
  | docker exec -i mailcowdockerized-postfix-mailcow-1 sendmail -t
```

De tellers op de SMTP Ingest-pagina zijn in-memory en worden gereset bij een herstart;
het leveringslogboek zelf wordt in de database opgeslagen en blijft behouden.

### Opmerkingen {#notes}

- Als de archiver onbereikbaar is, houdt Postfix de BCC-kopie in de wachtrij en
  probeert het opnieuw; normale levering wordt niet geblokkeerd.
- De listener antwoordt `250` voor niet-gemapte of niet-parseerbare kopieën, dus een journal-
  kopie kan niet terugbouncen naar de oorspronkelijke verzender.
- Gebruik voor versleuteling een STARTTLS-endpoint met een certificaat en stel
  `smtp_tls_security_level = encrypt` in voor de volgende hop, of houd de poort
  achter een firewall. Een implicit TLS-endpoint heeft wrapper mode nodig en wordt niet
  gedekt door een gewone transport-vermelding.

## 📦 Wat wordt opgeslagen {#what-gets-stored}

- Elk doel-Account ontvangt zijn eigen `ArchivedEmail`-rij met dezelfde
  Message-ID, de geconfigureerde standaard Map en de normale duplicatieverwerking.
  Een bericht dat twee Accounts bereikt, wordt twee keer opgeslagen, één keer per Account.
- Duplicatiedetectie vindt plaats per Account. Als een Account ook via IMAP wordt gesynchroniseerd en
  de Archiefkopie bestaat al, dan herkent de volgende IMAP-synchronisatie de Message-ID
  en wordt het bericht overgeslagen.
- Wanneer **Original Message Storage** is ingeschakeld, worden de exacte SMTP `DATA` bytes
  opgeslagen met bron `smtp`, zodat `X-Raw-Message-Source: smtp` ze kan identificeren.
  Bijlagen nemen deel aan de normale bijlage deduplicatie.
- Het leveringslogboek registreert één rij per doel-Account, plus rijen voor niet-gemapte
  en mislukte berichten. Een opgeslagen e-mail waarvan het origineel niet kon worden geschreven, wordt
  gelogd als **Stored** met een detailtekst. Rijen ouder dan `DeliveryLogRetentionDays` worden verwijderd door
  databaseonderhoud.

## 🔒 Beveiligingsnotities {#security-notes}

- Koppel de listener aan `127.0.0.1` of een interne interface. De listener
  stelt geen externe IP-allowlist beschikbaar, dus het omliggende netwerk vormt de toegangscontrole.
- Voeg een firewall toe voor de applicatie als een tweede laag: beperk de
  luisterpoort tot het adres of netwerk van de MTA met een host-firewall, een container
  netwerkbeleid of een firewallregel op het pad, zodat geen andere host erbij kan.
- Gebruik een certificaat (STARTTLS of impliciete TLS) en schakel
  `RequireAuthentication` in wanneer de MTA verbinding maakt over een onbetrouwbaar netwerk.
  Authenticatie werkt alleen via TLS, zie [Authentication needs TLS](#authentication-needs-tls).
- De listener accepteert alleen e-mail. Het opent nooit uitgaande verbindingen en stuurt nooit
  meldingen, bounces of bezorgstatusrapporten.

### Authentication needs TLS {#authentication-needs-tls}

`RequireAuthentication` werkt alleen op een endpoint met een certificaat
(`CertificatePath`). De SMTP-bibliotheek biedt `AUTH` alleen op TLS-sessies, nooit op een
onversleutelde verbinding. Stel `RequireAuthentication` in zonder certificaat en geen enkele client kan
authenticeren, maar elke `MAIL FROM` wordt nog steeds afgewezen met `530 authentication required`.
Een `530` is een permanente fout, dus de upstream MTA stuurt de journal-kopie met een bounce terug naar de verzender.
De applicatie geeft bij het opstarten geen waarschuwing voor deze combinatie.

Om authenticatie te gebruiken:

- Stel `SmtpIngest__Endpoints__N__CertificatePath` (en `CertificatePassword`) in voor **elk**
  endpoint. `RequireAuthentication` is van toepassing op alle endpoints, inclusief die zonder
  certificaat.
- Stel `SmtpIngest__ImplicitTls` in op `true` voor impliciete TLS, of laat de MTA STARTTLS gebruiken
  op het endpoint.
- Configureer de MTA om STARTTLS of impliciete TLS te gebruiken voor deze volgende hop. Een verbinding die
  onversleuteld blijft, kan niet authenticeren en wordt afgewezen.

## 🛠️ Probleemoplossing {#troubleshooting}

- De statuskaart geeft **Not listening** en de laatste foutmelding weer wanneer de poort
  al in gebruik is of het certificaat niet geladen kan worden. De listener probeert het elke
  30 seconden opnieuw; herstel de configuratie en start opnieuw op of wacht op de volgende poging.
- Een bericht met het resultaat **Unmapped** heeft de listener bereikt, maar er is geen regel overeengekomen.
  Voeg een mapping toe of schakel `AcceptUnknownRecipients` uit om onbekende ontvangers af te wijzen
  op het moment van RCPT.
- De MTA rapporteert `530 authentication required` voor elk bericht, hoewel de
  gegevens correct zijn: het eindpunt heeft geen certificaat, waardoor `AUTH` nooit wordt aangeboden.
  Zie [Authentication needs TLS](#authentication-needs-tls).
- Een **Stored** rij met de details *Archived, but the original message could not be
  stored* is een nieuwe e-mail waarvan het origineel niet kon worden weggeschreven, bijvoorbeeld omdat de
  schijf vol is. De e-mail zelf is gearchiveerd.
- Een **Failed** rij bevat de uitzonderingsmelding in de kolom details. Een
  tijdelijke databasefout geeft `451` terug aan de MTA, die het bericht in
  de wachtrij houdt en het opnieuw probeert.
