Seite: 📤 Date-Windowed Offload

# 📤 Date-Windowed Offload {#date-windowed-offload}

[← Zurück zum Dokumentationsindex](index.md)

## 📋 Übersicht {#overview}

Ein Offload hängt archivierte E-Mails, die neuer als ein Stichtag sind, an ein anderes Postfach an und lässt alles, was älter ist, im Archiv. Es dient für Migrationen, bei denen das neue Postfach nur aktuelle E-Mails enthalten soll, während die vollständige Historie über Mail Archiver erreichbar bleibt.

Es unterscheidet sich in fünf Punkten von [Alle E-Mails in ein anderes Postfach kopieren](MailboxMigration.md):

| | Alle E-Mails kopieren | Offload |
|---|---|---|
| Datumsfilter | keine, alles oder nichts | Stichtag, mit optionaler Obergrenze |
| Wiederholbar | nein, hängt alles erneut an | ja, überspringt, was das Ziel bereits enthält |
| Ordner-Ausschlüsse | nein | ja, konfigurierbar |
| Ordner-Umbenennung | nein | ja, konfigurierbar |
| Vorschau | nein | Dry Run Berichte pro Ordner ohne Schreiben |

Der Offload hängt immer nur an das Ziel an. Er löscht niemals etwas aus dem Archiv und berührt niemals das Quell-Postfach.

## 🔁 Wiederholtes Ausführen ist sicher {#repeating-a-run-is-safe}

Vor dem ersten Anhängen wird das gesamte Ziel-Postfach indiziert und jede Nachricht dagegen geprüft. Ein wiederholter Durchlauf hängt daher nichts an, was bereits angekommen ist, sondern meldet stattdessen, dass es bereits vorhanden ist. Das hat drei praktische Konsequenzen:

- Ein unterbrochener Durchlauf kann einfach durch erneutes Ausführen wiederhergestellt werden.
- Ein abgeschlossener Durchlauf kann als Verifizierungsdurchgang wiederholt werden. Ein korrektes Ergebnis ist: nichts angehängt und alles bereits vorhanden.
- Nachrichten, die im Ziel gelöscht wurden, kehren beim nächsten Durchlauf zurück, da sie nicht mehr im Index sind.

Zwei Kriterien entscheiden darüber, ob eine Nachricht bereits vorhanden ist, in dieser Reihenfolge:

1. **Message-ID**, normalisiert, zusammen mit dem Betreff und dem Sendedatum. Das Datum muss innerhalb eines Tages übereinstimmen; wenn eine Seite kein nutzbares Datum hat, wird nur der Betreff verglichen. Dies erledigt fast die gesamte Arbeit. Wie beim Sync kann ein Absender, der eine `MessageId` für einen unveränderten Betreff häufiger als einmal pro Tag wiederverwendet, dennoch als vorhanden gezählt werden, in diesem Fall wird die Mail nicht an das Ziel-Postfach angehängt.
2. **Ein Fingerabdruck** über Absender, Empfänger, Betreff und Sendezeit innerhalb von zwei Sekunden. Dies deckt Nachrichten ab, deren gespeicherte Message-ID fehlt oder fehlerhaft ist. Solche Nachrichten können überhaupt nicht mit ihrer ursprünglichen Message-ID wiederhergestellt werden, daher würden sie ohne dieses zweite Kriterium bei jedem einzelnen Durchlauf dupliziert werden.

Der Job meldet separat, wie viele Treffer durch den Fingerabdruck erzielt wurden, da dies das Kriterium ist, das stillschweigend fehlschlagen könnte.

## ⚙️ Konfiguration {#configuration}

Ein neuer `Offload`-Abschnitt mit Standardwerten, die das vorherige Verhalten reproduzieren:

```json
"Offload": {
  "MaxConcurrentJobs": 1,
  "PrefetchMaxMessages": 500000,
  "ExcludedSourceFolders": [],
  "FolderRenameMap": {},
  "MarkAsSeen": true
}
```

| Key | Default | Zweck |
|---|---|---|
| `MaxConcurrentJobs` | `1` | Wie viele Wiederherstellungs- oder Offload-Jobs gleichzeitig laufen dürfen. Ein Wert von 1 behält das streng serielle Verhalten bei, das die Warteschlange immer hatte. Maximal ein Job pro Ziel-Postfach läuft unabhängig von diesem Wert. |
| `PrefetchMaxMessages` | `500000` | Obergrenze für die Anzahl der Nachrichten, die aus einem Ziel-Postfach indiziert werden. Darüber hinaus wird die Deduplizierung auf einen einzelnen Ordner eingeschränkt und protokolliert dies. |
| `ExcludedSourceFolders` | empty | Quell-Ordner, die nie offgeload werden. Wird vor der Umbenennung geprüft und deckt Unterordner ab. |
| `FolderRenameMap` | empty | Schreibt die führenden Segmente eines Quell-Ordnerpfads um. |
| `MarkAsSeen` | `true` | Ob angehängte E-Mails als gelesen markiert werden. |

Beide Ordner-Einstellungen werden absichtlich leer ausgeliefert. Das Umbenennen oder Verwerfen von Ordnern ohne Aufforderung würde jeden überraschen, der bereits den Wiederherstellungs-Pfad nutzt. Ein Durchlauf ohne Konfiguration migriert daher alles, einschließlich Spam-Ordner, und erstellt ein zweites Set an speziellen Ordnern neben den eigenen des Ziels.

### Ordner-Ausschlüsse und Umbenennung {#folder-exclusions-and-renaming}

Für eine Exchange-zu-Dovecot-Migration sehen die beiden Einstellungen normalerweise so aus:

```json
"ExcludedSourceFolders": ["Junk E-Mail", "Deleted Items"],
"FolderRenameMap": {
  "Sent Items": "Sent",
  "Deleted Items": "Trash",
  "Junk E-Mail": "Junk"
}
```

Ohne die Umbenennungs-Map endet jedes migrierte Postfach mit sowohl `Sent` als auch `Sent Items`, da Dovecot seine eigenen Special-Use-Ordner vorab erstellt.

Vier Dinge über die Anwendung sind nennenswert zu wissen, da jedes davon eine Quelle für Überraschungen sein kann:

1. **Ausschlüsse werden zuerst abgeglichen**, gegen den Quellnamen. Wenn die Umbenennung zuerst erfolgt wäre, würde ein Ausschluss für `Deleted Items` niemals greifen, sobald dieser bereits zu `Trash` umbenannt wurde.
2. **Die Umbenennung schreibt den längsten passenden Pfad-Präfix um**, an Segmentgrenzen. `Sent Items` wird zu `Sent`, was auch `Sent Items/2019` in `Sent/2019` umwandelt und `Sent Items Archive` unverändert lässt.
3. **Der Abgleich ist nicht case-sensitiv**, und sowohl `/` als auch `\` zählen als Trennzeichen.
4. **Zwei Quell-Ordner können auf ein Ziel zusammenfallen.** `Sent Items` und `Sent` beide zu `Sent` zu machen, ist in Ordnung und öffnet den Ziel-Ordner nicht doppelt.

Das Ändern der Umbenennungs-Map zwischen zwei Durchläufen dupliziert nichts, da die Deduplizierung das gesamte Ziel-Postfach abdeckt und nicht nur einen aufgelösten Ordner.

## 🖥️ Ausführung über die Benutzeroberfläche {#running-it-from-the-interface}

Auf der Detailseite eines Kontos öffnet **Offload to Another Mailbox** ein Formular mit dem Ziel-Postfach, dem Ziel-Stammordner, der Option zum Beibehalten der Ordnerstruktur, dem Datumsfenster, einem Dry-Run-Schalter und der Option, angehängte E-Mails als gelesen zu markieren. Die konfigurierten Ausschlüsse und die Umbenennungs-Map werden schreibgeschützt angezeigt, sodass ein Durchlauf niemals eine Überraschung ist.

Der Job wird in die Warteschlange gestellt, und sein Fortschritt sowie der pro-Ordner-Bericht erscheinen auf der Job-Statusseite und unter **Jobs**. Der pro-Ordner-Bericht nennt die Quell-Ordner, daher wird er nur dem Benutzer angezeigt, der den Job gestartet hat, und den Administratoren.

Das Ziel-Postfach kann ein deaktiviertes IMAP-Konto sein, z. B. um ein Migrationsziel bereitzustellen, bevor es live geht; der Durchlauf schlägt beim Verbindungsaufbau lautstark fehl, wenn das Ziel nicht erreichbar ist. Microsoft 365 Konten können keine Offload-Ziele sein; der Graph-Wiederherstellungs-Pfad bleibt unverändert.

### Wer darf es ausführen {#who-may-run-it}

Administratoren können zwischen beliebigen zwei Konten offloaden. Ein Self-Manager kann **nur zwischen den Konten offloaden, die ihm zugewiesen sind**, an beiden Enden: der Quelle, da die Kontoseite bereits so eingeschränkt ist, und dem Ziel, da die Zielliste auf denselben Satz eingeschränkt ist und die Anfrage beim Start des Jobs erneut dagegen geprüft wird. Ein Self-Manager mit einem einzigen zugewiesenen Konto hat daher kein geeignetes Ziel und wird darüber informiert.

Die Einschränkung (Scoping) stammt von `IAccountAccessResolver`, demselben Resolver, den die REST API und der MCP-Server verwenden, sodass es eine Definition davon gibt, wer welches Postfach nutzen darf. Die Entscheidung selbst liegt in `OffloadTargetEligibility`, das sowohl die Zielliste als auch die Anfrageprüfung aufruft, sodass das Angebot des Formulars und das, was der Server akzeptiert, nicht auseinanderdriften können.

## ⌨️ Ausführung über die Befehlszeile {#running-it-from-the-command-line}

```bash
docker compose exec mailarchive-app dotnet MailArchiver.dll \
  --offload --source-account-id 3 --target-account-id 7 \
  --since 2025-08-01 \
  [--until 2026-08-01] [--target-folder INBOX] \
  [--preserve-folders] [--dry-run] [--no-mark-seen]
```

| Argument | Bedeutung |
|---|---|
| `--source-account-id` | Konto, von dem archivierte E-Mails gelesen werden sollen. Erforderlich. |
| `--target-account-id` | IMAP-Konto, an das angehängt werden soll. Erforderlich und muss sich von der Quelle unterscheiden. |
| `--since` | Inklusive Untergrenze für das Sendedatum, `YYYY-MM-DD`. Erforderlich. |
| `--until` | Optionale inklusive Obergrenze. |
| `--target-folder` | Stammordner im Ziel-Postfach. Standard ist `INBOX`. |
| `--preserve-folders` | Erstellt die Quell-Ordnerstruktur unter dem Stammordner nach. |
| `--dry-run` | Berichtet, was passieren würde, hängt aber nichts an. |
| `--no-mark-seen` | Anhängen ohne das Seen-Flag. |

Exit-Codes:

| Code | Bedeutung |
|---|---|
| `0` | Alles wurde angehängt oder war bereits vorhanden. |
| `1` | Mindestens eine Nachricht ist fehlgeschlagen oder der Durchlauf selbst ist fehlgeschlagen. |
| `2` | Der Aufruf war falsch: ungültige oder fehlende Argumente, unbekanntes Konto, Ziel ist kein IMAP, Quelle ist gleich Ziel. |

Ein Aufruf bearbeitet ein Postfach, was eine Flotte von Postfächern über eine CSV mit Quelle, Ziel und Stichtag skriptbar macht.

> **Mehrere gleichzeitig ausführen.** Die Regel "ein Job pro Ziel" existiert nur innerhalb eines einzelnen Prozesses, daher könnten zwei gleichzeitige Befehlszeilen-Aufrufe gegen dasselbe Ziel-Postfach jeweils ihren Deduplizierungs-Index nehmen, bevor der andere mit dem Schreiben beginnt, und könnten dann beide dieselbe Mail anhängen. Teilen Sie die Arbeit so auf, dass jeder gleichzeitige Aufruf ein anderes Ziel hat, was der Normalfall ist, wenn jede Zeile einer CSV ein anderes Postfach ist.

## 🗓️ Wie der Stichtag interpretiert wird {#how-the-cutoff-is-interpreted}

- Der Filter bezieht sich auf **das Sendedatum**, nicht darauf, wann eine Nachricht archiviert wurde. Der Zeitstempel "archiviert am" ist die Zeit des Archivierungs-Durchlaufs und hat keine Bedeutung für einen Stichtag.
- Ein relatives Fenster wie "die letzten zwölf Monate" wird **zu einem festen Datum aufgelöst, wenn der Job erstellt wird**. Ein Job kann lange laufen und danach wiederholt werden, und er muss jedes Mal dieselbe Mail auswählen; ein gespeichertes relatives Fenster würde driften.
- Stichtage werden in der **konfigurierten Zeitzone der Anzeige** interpretiert, der gleichen, die der Suchbildschirm anzeigt, und die Untergrenze ist inklusive ab 00:00 Uhr dieses Tages. Eine Obergrenze schließt den gesamten Tag ein. Relative Fenster ("die letzten N Monate") werden ebenfalls in dieser Zeitzone der Anzeige aufgelöst, passend dazu, wie `SentDate` gespeichert wird.

### Bekannte Einschränkung {#known-limitation}

- Wenn der Deduplizierungs-Index `Offload:PrefetchMaxMessages` erreicht, wird der Umfang reduziert und protokolliert, anstatt es gegen einen einzelnen Ordner erneut zu versuchen. Der `restrictToFolder`-Fallback, den der Index-Builder bietet, wird derzeit vom Offload-Pfad nicht verwendet; das Erhöhen des Limits ist das unterstützte Heilmittel.

## 📋 Eine Migration, von Anfang bis Ende {#a-migration-end-to-end}

1. Erstellen Sie die Ziel-Postfächer. Für viele gleichzeitig siehe den CSV-Bulk-Import in [Konten-Import](Account-Import.md).
2. Konfigurieren Sie `Offload:ExcludedSourceFolders` und `Offload:FolderRenameMap`. Beide sind standardmäßig leer, daher migriert das Überspringen Spam-Ordner und erstellt duplizierte spezielle Ordner.
3. Bestätigen Sie, dass jedes Quell-Postfach vollständig archiviert ist, bevor Sie es offloaden.
4. **Führen Sie für alles einen Dry Run durch.** Überprüfen Sie die Zählungen und die aufgelösten Ziel-Ordnernamen, bevor etwas geschrieben wird.
5. Realer Durchlauf. Beginnen Sie mit `MaxConcurrentJobs` bei 2 und erhöhen Sie diesen erst, nachdem Sie beobachtet haben, wie der Ziel-Server damit umgeht; Dovecot begrenzt gleichzeitige Verbindungen pro Benutzer und pro IP.
6. Wiederholen Sie den Durchlauf zur Verifizierung. Erwarten Sie, dass nichts angehängt wurde und alles bereits vorhanden ist.
7. Deaktivieren Sie die Quell-Konten.

Der Durchsatz wird durch `BatchOperation:PauseBetweenEmailsMs` begrenzt, der standardmäßig 50 ms beträgt und somit maximal zwanzig Anhänge pro Sekunde erlaubt, bevor die Server-Latenz mitgezählt wird.

## 🔍 Was die Zähler bedeuten {#what-the-counters-mean}

| Zähler | Bedeutung |
|---|---|
| Angehängt | An das Ziel geschrieben. Bei einem Dry Run: was geschrieben worden wäre. |
| Bereits vorhanden | Das Ziel enthielt es bereits, basierend auf einem der Kriterien. |
| davon durch Fingerabdruck | Wie viele durch das zweite Kriterium statt durch die Message-ID erkannt wurden. |
| Ausgeschlossener Ordner | Übersprungen, weil der Quell-Ordner ausgeschlossen ist. |
| Fehlgeschlagen | Konnte nicht angehängt werden. |

Eine Warnung wird gemeldet, wenn der Deduplizierungs-Index nicht das gesamte Ziel-Postfach abdeckt, was oberhalb von `PrefetchMaxMessages` oder wenn ein Ordner nicht gelesen werden konnte, passiert. In diesem Zustand kann ein wiederholter Durchlauf E-Mails anhängen, die in den Teilen, die nicht indiziert wurden, bereits vorhanden sind.

## ⚠️ Hinweise und Limits {#notes-and-limits}

- Wiederhergestellte Mails tragen nun ihr **ursprüngliches Lieferdatum** als IMAP-internes Datum, entnommen aus der `Received`-Kette der Nachricht, und fallen auf das Sendedatum zurück. Zuvor trugen sie das Datum des Archivierungs-Durchlaufs, was die serverseitige Sortierung nach Ankunft und jede altersbasierte Regel im Ziel unterbrach.
- Da ein wiederholter Durchlauf überspringt, was bereits vorhanden ist, kann ein falsches internes Datum nicht durch erneutes Ausführen korrigiert werden: Die Nachrichten werden erkannt und übersprungen. Stellen Sie dies vor einem produktiven Durchlauf korrekt ein, oder löschen Sie die betroffenen Nachrichten im Ziel und führen Sie den Prozess erneut aus.
- Microsoft 365 wird nicht als Offload-Ziel unterstützt.
- Die Deduplizierung kann nur erkennen, was sie im Ziel-Postfach sehen kann. Mails, die das Ziel über einen anderen Weg erreicht haben, werden nur insoweit erfasst, wie die beiden Kriterien zufällig darauf passen.
