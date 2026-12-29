# 📬 SMTP Ingest {#smtp-ingest}

[← Zur Dokumentationsübersicht](index.md)

## 📋 Übersicht {#overview}

SMTP Ingest ermöglicht es einem Upstream-Mailserver (Postfix, Mailcow, Exchange, ...) E-Mails per SMTP in den Mail Archiver zu **pushen**, anstatt dass der Mail Archiver Postfächer über IMAP abfragt. Es handelt sich um einen integrierten SMTP-Listener, der Nachrichten entgegennimmt, die Envelope-Empfänger auf Archiv-Konten abbildet und die Nachricht über denselben Pfad archiviert, den auch die IMAP- und Microsoft Graph-Synchronisierung nutzen.

Der Listener **versendet niemals E-Mails**. Er verfügt über keine Outbound-Queue und keinen Relay. Nachrichten ohne passendes Konto sowie Nachrichten, die nicht geparst werden können, werden mit `250` angenommen und verworfen, sodass eine BCC-Kopie niemals an den ursprünglichen Absender zurückbounce kann oder eine Mail-Schleife startet. Nur ein temporärer Datenbankfehler wird mit `451` beantwortet, was den Upstream-Server dazu veranlasst, es später erneut zu versuchen.

SMTP Ingest ist **standardmäßig deaktiviert**.

## ⚙️ Konfiguration {#configuration}

Fügen Sie den Abschnitt zu `appsettings.json` hinzu oder legen Sie die Umgebungsvariablen in Ihrer compose-Datei fest. Endpunkte sind eine Liste; wiederholen Sie die `Endpoints__N__...`-Schlüssel für mehr als einen zuhörenden Socket.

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

| Einstellung | Standard | Bedeutung |
|---------|---------|---------|
| `SmtpIngest__Enabled` | `false` | Schaltet den Listener ein. |
| `SmtpIngest__Endpoints__N__Address` | `127.0.0.1` | Zu bindendes Interface. Verwenden Sie `0.0.0.0`, wenn der MTA in einem anderen Container läuft. |
| `SmtpIngest__Endpoints__N__Port` | `2525` | Zuhörender Port. |
| `SmtpIngest__Endpoints__N__ImplicitTls` | `false` | `false` mit einem Zertifikat bietet **STARTTLS**; `true` erwartet TLS ab dem ersten Byte (SMTPS). |
| `SmtpIngest__Endpoints__N__CertificatePath` | leer | Pfad zu einem PFX/PKCS#12-Zertifikat. Ohne dieses ist der Port im Klartext. |
| `SmtpIngest__Endpoints__N__CertificatePassword` | leer | Passwort der PFX-Datei. |
| `SmtpIngest__MaxMessageSizeMb` | `100` | Größte akzeptierte Nachricht. Größere Nachrichten werden während der SMTP-Transaktion abgelehnt. |
| `SmtpIngest__DefaultFolder` | `INBOX` | Ordnername, der in der archivierten E-Mail gespeichert wird. |
| `SmtpIngest__AcceptUnknownRecipients` | `true` | `true`: Einen nicht zugeordneten Empfänger mit `250` akzeptieren und verwerfen. `false`: Ihn bei RCPT mit `550` ablehnen. |
| `SmtpIngest__RequireAuthentication` | `false` | Erfordert AUTH mit den unten stehenden Anmeldedaten. **Benötigt ein Zertifikat auf jedem Endpunkt**, siehe [Authentication needs TLS](#authentication-needs-tls). |
| `SmtpIngest__Username` / `SmtpIngest__Password` | leer | Einzelne Anmeldedaten, die akzeptiert werden, wenn eine Authentifizierung erforderlich ist. |
| `SmtpIngest__DeliveryLogRetentionDays` | `30` | Alter, ab dem Zeilen im Delivery-Log durch die tägliche Datenbankwartung entfernt werden. `0` behält sie für immer. |

Um TLS zu verwenden, mounten Sie das Zertifikat in den Container und verweisen Sie `CertificatePath` darauf, zum Beispiel `SmtpIngest__Endpoints__0__CertificatePath: /app/certs/smtp.pfx`.
Das Zertifikat wird einmalig beim Start des Listeners geladen.

## 🧭 Admin-Seite {#admin-page}

Admins erreichen die Seite über die Schaltfläche **SMTP Ingest** auf der Kontoseite
(`/SmtpIngest`). Sie
zeigt:

- **Status**: ob der Listener läuft, die konfigurierten Endpunkte und
  Zähler für akzeptierte, gespeicherte, doppelte, nicht zugeordnete und fehlgeschlagene Zustellungen, plus
  den Zeitpunkt des letzten Empfangs und den letzten Listener-Fehler.
- **Empfänger-Mappings**: die unten beschriebenen Regeln. Fügen Sie diese hier hinzu, bearbeiten, deaktivieren oder löschen Sie diese.
- **Letzte Zustellungen**: die letzten 100 Transaktionen mit Envelope-Sender,
  Empfängern, Ergebnis, Zielkonto und Fehlerdetails.

Die Seite ist in Bezug auf den Listener selbst schreibgeschützt; das Aktivieren oder Deaktivieren
erfordert eine Konfigurationsänderung und einen Neustart.

## 🗺️ Empfänger-Mappings {#recipient-mappings}

Eine Mapping-Regel ordnet einen Envelope-Empfänger einem oder mehreren Archiv-Konten zu.
Muster sind nicht fallsensitiv und werden normalisiert in Kleinschreibung gespeichert.

| Art | Muster | Funktion |
|------|---------|--------------|
| **An Konto liefern** | exakte Adresse (`alice@example.org`) oder `@domain` | Archiviert in das ausgewählte bestehende Konto. Eine `@domain`-Regel sendet jede Adresse dieser Domain an dasselbe Konto. |
| **Konto automatisch bereitstellen** | nur `@domain` | Verwendet für jede Empfängeradresse das Konto mit dieser E-Mail-Adresse oder erstellt eines (`Provider = IMPORT`) und gewährt optional einem Benutzer Zugriff darauf. Nur der Envelope-Empfänger löst die Erstellung aus; siehe Auflösungsschritt 5 für Header-Kandidaten. |
| **Nach Headern routen** | exakte Adresse | Verwendet die Nachrichten-Header (`To`, `Cc`, `Bcc`, `Delivered-To`, `X-Original-To`, `X-Envelope-To`, `Envelope-To`, `X-Rcpt-To`) als Kandidaten, löst jeden Kandidaten erneut auf und archiviert eine Kopie pro resultierendem Konto. Ein optionales Fallback-Konto erhält die Nachricht, wenn kein Kandidat aufgelöst werden kann. |

Auflösungsreihenfolge pro Empfänger:

1. Eine Regel für eine exakte Adresse gewinnt gegenüber einer `@domain`-Regel.
2. Deaktivierte Regeln werden ignoriert.
3. Die automatische Bereitstellung prüft zuerst `lower("EmailAddress")` über alle Provider hinweg. Ein
   bestehendes Konto (zum Beispiel ein IMAP-Konto mit derselben Adresse) wird wiederverwendet,
   niemals dupliziert. Die Suche und das Einfügen werden mit einem PostgreSQL
   Advisory Lock serialisiert, sodass zwei gleichzeitige Lieferungen an eine neue Adresse ein
   Konto erstellen.
4. Mehrere Envelope-Empfänger, die zum selben Konto aufgelöst werden, werden dedupliziert;
   die Nachricht wird einmal in diesem Konto archiviert.
5. Die automatische Bereitstellung erstellt Konten nur für Envelope-Empfänger. Ein Kandidat, der
   durch eine **Nach Headern routen**-Regel aus den Nachrichten-Headern entnommen wurde, wird vom Absender bereitgestellt, daher liefert eine
   **Konto automatisch bereitstellen**-Regel an das passende Konto, falls dieses bereits existiert,
   und erstellt niemals eines für eine Header-Adresse.


Automatisch bereitgestellte Konten haben keine IMAP-Anmeldedaten, sind als **Nur Import** markiert und
werden vom Scheduler sowie von manuellen Synchronisierungsaktionen übersprungen. Ihr `LastSync` bleibt beim
Unix-Epoch. Wenn eine Regel einen **Owner** hat, wird der Benutzer über `UserMailAccount` mit dem Konto verknüpft; ohne Owner können nur Admins das neue Konto sehen, bis es in der Benutzerverwaltung zugewiesen wird.

## 📬 Mailcow Journaling {#mailcow-journaling}

Mailcow verfügt über kein integriertes Archiv-Push, daher wird das Journaling aus zwei seiner eigenen Funktionen aufgebaut: Eine **BCC-Map** kopiert jede Nachricht an eine dedizierte Journal-Adresse, und eine **Transport-Map** leitet diese Adresse an den Listener weiter. Die Journal-Domain benötigt kein Postfach; sie dient nur als Weiterleitungsziel. Der folgende Leitfaden entspricht einem verifizierten Testaufbau: Mailcow auf einer nackten IP ohne DNS und ohne TLS, Journal-Domain `archive.mailcow.local`.

### Ziel-Szenario {#target-scenario}

Jede Nachricht der Mailcow-Instanz, sowohl eingehend als auch ausgehend, landet ohne Lücken in ihrem eigenen dedizierten Archiv-Konto im Mail Archiver:

- Jedes Postfach einer journalisierten Domain erhält seine eigenen BCC-Regeln (eine eingehend, eine ausgehend) an `localpart@archive.mailcow.local`.
- Die Auto-provision-Regel auf der Journal-Domain wandelt jede einzelne Journal-Adresse in ihr eigenes Archiv-Konto (`Provider = IMPORT`) um, sodass das Archiv die Postfachliste eins zu eins spiegelt.
- Die Kopien sind blind und der Listener sendet niemals E-Mails, sodass keine Kopie zurückspringt (Bounce) und keine Mail-Schleife entsteht; ein nicht erreichbarer Archiver bedeutet einen Warteschlangen-Wiederholungsversuch, keinen Verlust.
- Eine Nachricht, die mehrere Konten erreicht, wird pro Konto einmal gespeichert, und Duplikate pro Konto werden anhand der Message-ID erkannt.

### Voraussetzungen {#prerequisites}

- Mailcow läuft.
  `MAILCOW_HOSTNAME` muss eine nicht-numerische FQDN sein, selbst wenn kein DNS-Eintrag existiert: Postfix lehnt eine numerische `myhostname` ab und startet nicht.
- Mail Archiver mit `SmtpIngest__Enabled: "true"`, Listener gebunden an `0.0.0.0` und der Port veröffentlicht (zum Beispiel `2525:2525`). Der nächste Hop muss vom Postfix-Container aus erreichbar sein: `127.0.0.1` innerhalb des Containers ist der Container selbst, verwenden Sie daher die IP des Hosts.

### 1. Die Journal-Domain an den Listener leiten {#1-route-the-journal-domain-to-the-listener}

Admin UI: System > Configuration > Routing > Transport Maps, ein Eintrag pro Mailcow-Installation:

- Destination: `archive.mailcow.local` (eine Dummy-Domain Ihrer Wahl, die von keinem Postfach verwendet wird)
- Next Hop: `[mail-archiver-host]:2525` (Host und Port des Listeners, Host in eckigen Klammern)

### 2. E-Mails an die Journal-Adresse kopieren {#2-copy-mail-to-the-journal-address}

Admin UI: Email > Configuration > Address Rewriting > BCC Maps. Pro Domain, die Sie journalisieren möchten, höchstens eine eingehende und eine ausgehende Regel:

- Local Destination: die Domain in Mailcow, z. B. `your-domain.com`
- BCC Type: Recipient-dependent (eingehende Mail)
- BCC Destination: `journal@archive.mailcow.local`
- Active: aktiviert
- Zweite Regel mit BCC Type Sender-dependent für ausgehende Mails

Es existiert nur eine eingehende und eine ausgehende Regel pro Domain; passen Sie bestehende Regeln an, anstatt eine zweite hinzuzufügen. Die Kopien sind blind, die ursprünglichen Empfänger sehen sie nicht.

### 3. Ein Archiv-Konto pro Postfach (optional) {#3-one-archive-account-per-mailbox-optional}

Eine einzige Journal-Adresse legt alle Journal-Mails in ein einziges Konto. Um jedes Postfach in sein eigenes Konto zu journalisieren, geben Sie jedem Postfach seine eigene BCC-Regel mit der Local Destination auf die Postfachadresse und der BCC Destination auf `localpart@archive.mailcow.local`. Eine Regel mit einer spezifischen Adresse als Local Destination wird nur akzeptiert, wenn diese Adresse als Postfach oder Alias in Mailcow existiert. Die Domain-Regel aus Schritt 4 bleibt bestehen.

### 4. Die Journal-Domain im Archiver mappen {#4-map-the-journal-domain-in-the-archiver}

Erstellen Sie auf der SMTP Ingest Seite (verlinkt von der Konten-Seite) eine Regel für `@archive.mailcow.local` vom Typ **Auto-provision account**. Jede einzelne Journal-Adresse stellt dann ihr eigenes Konto (`Provider = IMPORT`) bereit.

### 5. Verifizieren {#5-verify}

Senden Sie eine Mail an eine Adresse der Domain und eine von ihr aus, und prüfen Sie dann das Zustellungslog auf der SMTP Ingest Seite und auf der Konten-Seite für die automatisch bereitgestellten Konten. Von innerhalb des Mailcow-Stacks:

```bash
printf 'From: test1@mailcow.test\nTo: test2@mailcow.test\nSubject: test\n\n' \
  | docker exec -i mailcowdockerized-postfix-mailcow-1 sendmail -t
```

Die Zähler auf der SMTP Ingest Seite befinden sich im Arbeitsspeicher und werden bei einem Neustart zurückgesetzt; das Zustellungslog selbst wird in der Datenbank gespeichert und bleibt davon unberührt.

### Hinweise {#notes}

- Wenn der Archiver nicht erreichbar ist, behält Postfix die BCC-Kopie in der Warteschlange und versucht es erneut; die normale Zustellung wird nicht blockiert.
- Der Listener antwortet mit `250` auf nicht gemappte oder nicht parsbare Kopien, sodass eine Journal-Kopie nicht an den ursprünglichen Absender zurückspringen kann.
- Verwenden Sie zur Verschlüsselung einen STARTTLS-Endpunkt mit einem Zertifikat und setzen Sie `smtp_tls_security_level = encrypt` für den nächsten Hop, oder halten Sie den Port hinter einer Firewall. Ein impliziter TLS-Endpunkt benötigt den Wrapper-Modus und wird nicht durch einen einfachen Transport-Eintrag abgedeckt.

## 📦 Was gespeichert wird {#what-gets-stored}

- Jedes Zielkonto erhält seine eigene `ArchivedEmail`-Zeile mit derselben
  Message-ID, dem konfigurierten Standardordner und der normalen Duplikatbehandlung.
  Eine Nachricht, die zwei Konten erreicht, wird zweimal gespeichert, einmal pro Konto.
- Die Duplikatprüfung erfolgt pro Konto. Wenn ein Konto auch über IMAP synchronisiert wird und
  die Archivkopie bereits existiert, erkennt die nächste IMAP-Synchronisierung die Message-ID
  und überspringt die Nachricht.
- Wenn die **Original Message Storage** aktiviert ist, werden die exakten SMTP `DATA`-Bytes
  mit der Quelle `smtp` gespeichert, sodass `X-Raw-Message-Source: smtp` sie identifiziert.
  Anhänge nehmen an der normalen Anhang-Deduplizierung teil.
- Das Zustellungsprotokoll zeichnet eine Zeile pro Zielkonto auf, plus Zeilen für nicht zugeordnete
  und fehlgeschlagene Nachrichten. Eine gespeicherte E-Mail, deren Original nicht geschrieben werden konnte, wird
  als **Stored** mit einem Detailtext protokolliert. Zeilen, die älter als `DeliveryLogRetentionDays` sind, werden durch
  Datenbankwartung entfernt.

## 🔒 Sicherheitsnotizen {#security-notes}

- Binden Sie den Listener an `127.0.0.1` oder eine interne Schnittstelle. Der Listener
  bietet keine Remote-IP-Allowlist an, daher ist das umgebende Netzwerk die Zugriffskontrolle.
- Fügen Sie als zweite Ebene eine Firewall vor der Anwendung hinzu: Beschränken Sie den
  Listening-Port mittels einer Host-Firewall, einer Container-Netzwerkrichtlinie oder einer
  Firewall-Regel auf dem Pfad auf die Adresse oder das Netzwerk des MTA, sodass kein anderer Host darauf zugreifen kann.
- Verwenden Sie ein Zertifikat (STARTTLS oder implizites TLS) und aktivieren Sie
  `RequireAuthentication`, wenn der MTA über ein nicht vertrauenswürdiges Netzwerk verbindet.
  Die Authentifizierung funktioniert nur über TLS, siehe [Authentifizierung benötigt TLS](#authentication-needs-tls).
- Der Listener akzeptiert nur E-Mails. Er öffnet niemals ausgehende Verbindungen und
  sendet niemals Benachrichtigungen, Bounces oder Zustellungsberichte.

### Authentifizierung benötigt TLS {#authentication-needs-tls}

`RequireAuthentication` funktioniert nur auf einem Endpunkt mit einem Zertifikat
(`CertificatePath`). Die SMTP-Bibliothek bietet `AUTH` nur bei TLS-Sitzungen an, niemals bei einer
Verbindung im Klartext. Wenn Sie `RequireAuthentication` ohne ein Zertifikat einstellen, kann sich kein Client
authentifizieren, aber jede `MAIL FROM` wird dennoch mit `530 authentication required` abgelehnt.
Ein `530` ist ein permanenter Fehler, sodass der vorgeschaltete MTA die Journal-Kopie an den Absender zurückweist (Bounce).
Die Anwendung warnt beim Start nicht vor dieser Kombination.

Um die Authentifizierung zu verwenden:

- Setzen Sie `SmtpIngest__Endpoints__N__CertificatePath` (und `CertificatePassword`) für **jeden**
  Endpunkt. `RequireAuthentication` gilt für alle Endpunkte, einschließlich derer ohne
  Zertifikat.
- Setzen Sie `SmtpIngest__ImplicitTls` auf `true` für implizites TLS, oder lassen Sie den MTA STARTTLS
  am Endpunkt verwenden.
- Konfigurieren Sie den MTA so, dass er STARTTLS oder implizites TLS für diesen nächsten Hop verwendet. Eine Verbindung, die
  im Klartext bleibt, kann sich nicht authentifizieren und wird abgelehnt.

## 🛠️ Fehlerbehebung {#troubleshooting}

- Die Statuskarte zeigt **Not listening** und den letzten Fehler an, wenn der Port bereits belegt ist oder das Zertifikat nicht geladen werden kann. Der Listener versucht es alle 30 Sekunden erneut; korrigieren Sie die Konfiguration und starten Sie neu oder warten Sie auf den nächsten Versuch.
- Eine Nachricht mit dem Ergebnis **Unmapped** hat den Listener erreicht, aber keine Regel hat übereingestimmt. Fügen Sie ein Mapping hinzu oder deaktivieren Sie `AcceptUnknownRecipients`, um unbekannte Empfänger zum Zeitpunkt von RCPT abzulehnen.
- Das MTA meldet `530 authentication required` für jede Nachricht, obwohl die Anmeldedaten korrekt sind: Der Endpunkt verfügt über kein Zertifikat, daher wird `AUTH` nie angeboten. Siehe [Authentication needs TLS](#authentication-needs-tls).
- Eine Zeile mit dem Status **Stored** und dem Detail *Archived, but the original message could not be stored* ist eine neue E-Mail, deren Original nicht geschrieben werden konnte, zum Beispiel weil die Festplatte voll ist. Die E-Mail selbst ist archiviert.
- Eine Zeile mit dem Status **Failed** enthält die Ausnahmelachricht in der Detailspalte. Ein temporärer Datenbankfehler gibt `451` an das MTA zurück, welches die Nachricht in seiner Warteschlange behält und es erneut versucht.
