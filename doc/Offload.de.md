# 📤 Date-Windowed Offload {#date-windowed-offload}

[← Zurück zum Dokumentationsindex](index.md)

## 📋 Übersicht {#overview}

Ein Offload hängt archivierte E-Mails, die neuer als ein Grenzwert sind, an ein anderes Postfach an und lässt alles, was älter ist, im Archiv. Er dient für Migrationen, bei denen das neue Postfach nur aktuelle E-Mails enthalten soll, während die vollständige Historie über den Mail Archiver weiterhin erreichbar bleibt.

Er unterscheidet sich in fünf Punkten von [Copy All Emails to Another Mailbox](MailboxMigration.md):

| | Copy All Emails | Offload |
|---|---|---|
| Datumsfilter | keiner, alles oder nichts | Grenzwert, mit optionaler Obergrenze |
| Wiederholbar | nein, hängt alles erneut an | ja, überspringt, was das Ziel bereits enthält |
| Ordner-Ausschlüsse | nein | ja, konfigurierbar |
| Ordner-Umbenennung | nein | ja, konfigurierbar |
| Vorschau | nein | Dry Run berichtet pro Ordner, ohne zu schreiben |

Der Offload hängt ausschließlich an das Ziel an. Er löscht niemals etwas aus dem Archiv und berührt niemals das Quell-Postfach.

## 🔁 Ein wiederholter Durchlauf ist sicher {#repeating-a-run-is-safe}

Vor dem ersten Anhängen wird das gesamte Ziel-Postfach indiziert und jede Nachricht gegen dieses geprüft. Ein wiederholter Durchlauf hängt daher nichts an, was bereits angekommen ist, sondern meldet dies stattdessen als bereits vorhanden. Dies hat drei praktische Konsequenzen:

- Ein unterbrochener Durchlauf kann durch einfaches erneutes Ausführen wiederhergestellt werden.
- Ein abgeschlossener Durchlauf kann als Verifizierungsdurchgang wiederholt werden. Ein korrektes Ergebnis bedeutet: nichts wurde angehängt und alles ist bereits vorhanden.
- Nachrichten, die im Ziel gelöscht wurden, kehren beim nächsten Durchlauf zurück, da sie nicht mehr im Index enthalten sind.

Zwei Kriterien entscheiden in dieser Reihenfolge, ob eine Nachricht bereits vorhanden ist:

1. **Message-ID**, normalisiert, zusammen mit dem Betreff und dem Sendedatum. Das Datum muss innerhalb eines Tages übereinstimmen; wenn eine Seite kein nutzbares Datum hat, wird nur der Betreff verglichen. Dies erledigt fast die gesamte Arbeit. Wie beim Sync kann ein Absender, der eine `MessageId` für einen unveränderten Betreff häufiger als einmal pro Tag wiederverwendet, dennoch als vorhanden gezählt werden, in diesem Fall wird die Mail nicht an das Ziel-Postfach angehängt.
2. **Ein Fingerabdruck** über Absender, Empfänger, Betreff und Sendezeit innerhalb von zwei Sekunden. Er wird nur verwendet, wenn die archivierte Zeile oder die Zielnachricht keine nutzbare Message-ID hat. Solche Nachrichten können überhaupt nicht mit ihrer ursprünglichen Message-ID wiederhergestellt werden, sodass sie ohne dieses zweite Kriterium bei jedem einzelnen Durchlauf dupliziert würden. Zwei echte, aber unterschiedliche Message-IDs werden durch den Fingerabdruck niemals gepaart.

Der Job berichtet separat, wie viele Treffer durch den Fingerabdruck erzielt wurden, da dies das Kriterium ist, das stillschweigend fehlschlagen könnte.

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

| Key | Default | Purpose |
|---|---|---|
| `MaxConcurrentJobs` | `1` | Wie viele Wiederherstellungs- oder Offload-Jobs gleichzeitig laufen dürfen. Ein Wert von 1 behält das streng serielle Verhalten bei, das die Job-Warteschlange immer hatte. Unabhängig von diesem Wert läuft maximal ein Job pro Ziel-Postfach. |
| `PrefetchMaxMessages` | `500000` | Obergrenze für die Anzahl der Nachrichten, die aus einem Ziel-Postfach indiziert werden. Darüber hinaus wird die Duplikatprüfung auf einen einzelnen Ordner eingeschränkt und dies protokolliert. |
| `ExcludedSourceFolders` | empty | Quell-Ordner, die nie ausgelagert werden. Wird vor der Umbenennung geprüft und umfasst auch Unterordner. |
| `FolderRenameMap` | empty | Schreibt die führenden Segmente eines Quell-Ordnerpfads um. |
| `MarkAsSeen` | `true` | Ob angehängte E-Mails als gelesen markiert werden sollen. |

Beide Ordner-Einstellungen sind absichtlich leer. Das Umbenennen oder Verwerfen von Ordnern ohne explizite Anweisung würde jeden überraschen, der bereits den Wiederherstellungspfad nutzt; ein Durchlauf ohne Konfiguration migriert daher alles, einschließlich Spam-Ordner, und erstellt ein zweites Set an speziellen Ordnern neben den eigenen des Ziels.

### Ordner-Ausschlüsse und Umbenennung {#folder-exclusions-and-renaming}

Für eine Migration von Exchange zu Dovecot sehen die beiden Einstellungen normalerweise so aus:

```json
"ExcludedSourceFolders": ["Junk E-Mail", "Deleted Items"],
"FolderRenameMap": {
  "Sent Items": "Sent",
  "Deleted Items": "Trash",
  "Junk E-Mail": "Junk"
}
```

Ohne die Rename-Map endet jedes migrierte Postfach mit sowohl `Sent` als auch `Sent Items`, da Dovecot seine eigenen speziellen Ordner vorab erstellt.

Vier Punkte darüber, wie diese angewendet werden, sind wichtig zu wissen, da jeder davon eine potenzielle Überraschung darstellt:

1. **Ausschlüsse werden zuerst abgeglichen**, gegen den Quellnamen. Wenn die Umbenennung zuerst stattgefunden hätte, würde ein Ausschluss für `Deleted Items` niemals greifen, sobald dieser bereits zu `Trash` geworden ist.
2. **Die Umbenennung schreibt den längsten passenden Pfadpräfix um**, an Segmentgrenzen. `Sent Items`, das zu `Sent` wird, macht auch `Sent Items/2019` zu `Sent/2019` und lässt `Sent Items Archive` unverändert.
3. **Der Abgleich ist nicht fallsensitiv**, und sowohl `/` als auch `\` zählen als Trennzeichen.
4. **Zwei Quell-Ordner können auf einen Ziel-Ordner kollabieren.** Wenn `Sent Items` und `Sent` beide zu `Sent` werden, ist das in Ordnung und öffnet den Ziel-Ordner nicht doppelt.

Das Ändern der Rename-Map zwischen zwei Durchläufen dupliziert nichts, da die Duplikatprüfung das gesamte Ziel-Postfach abdeckt und nicht nur einen aufgelösten Ordner.

## 🖥️ Ausführung über die Benutzeroberfläche {#running-it-from-the-interface}

Auf der Detailseite eines Kontos öffnet **Offload to Another Mailbox** ein Formular mit dem Ziel-Postfach, dem Ziel-Stammordner, der Option zum Beibehalten der Ordnerstruktur, dem Datumsfenster, einem Dry-Run-Schalter und der Option, angehängte E-Mails als gelesen zu markieren. Die konfigurierten Ausschlüsse und die Rename-Map werden schreibgeschützt angezeigt, sodass ein Durchlauf nie eine Überraschung ist.

Der Job wird in die Warteschlange gestellt, und sein Fortschritt sowie der Bericht pro Ordner erscheinen auf der Job-Statusseite und unter **Jobs**. Der Bericht pro Ordner nennt die Quell-Ordner, daher wird er nur dem Benutzer angezeigt, der den Job gestartet hat, sowie den Administratoren.

Das Ziel-Postfach kann ein deaktiviertes IMAP-Konto sein, z. B. um ein Migrationsziel bereitzustellen, bevor es live geht; der Durchlauf schlägt beim Verbindungsaufbau lautstark fehl, wenn das Ziel nicht erreichbar ist. Microsoft 365 Konten können keine Offload-Ziele sein; der Graph-Wiederherstellungspfad bleibt unverändert.

### Wer darf es ausführen {#who-may-run-it}

Administratoren können zwischen beliebigen zwei Konten auslagern. Ein Self-Manager kann **nur zwischen den ihm zugewiesenen Konten** auslagern, sowohl am Anfang als auch am Ende: der Quelle, da die Kontoseite bereits so eingeschränkt ist, und dem Ziel, da die Zielliste auf denselben Satz eingegrenzt wird und die Anfrage beim Start des Jobs erneut dagegen geprüft wird. Ein Self-Manager mit nur einem zugewiesenen Konto hat daher kein geeignetes Ziel und wird entsprechend informiert.

Die Einschränkung (Scoping) stammt aus `IAccountAccessResolver`, demselben Resolver, den die REST API und der MCP-Server verwenden, sodass es eine einzige Definition davon gibt, wer welches Postfach nutzen darf. Die Entscheidung selbst liegt in `OffloadTargetEligibility`, die sowohl die Zielliste als auch die Anfrageprüfung aufrufen, sodass das, was das Formular anbietet und was der Server akzeptiert, nicht auseinanderdriften kann.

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
| `--source-account-id` | Konto, von dem die archivierten E-Mails gelesen werden sollen. Erforderlich. |
| `--target-account-id` | IMAP-Konto, in das angehängt werden soll. Erforderlich und muss sich von der Quelle unterscheiden. |
| `--since` | Inklusive Untergrenze für das Sendedatum, `YYYY-MM-DD`. Erforderlich. |
| `--until` | Optionale inklusive Obergrenze. |
| `--target-folder` | Stammordner im Ziel-Postfach. Standardmäßig `INBOX`. |
| `--preserve-folders` | Die Quell-Ordnerstruktur unter dem Stammordner wiederherstellen. |
| `--dry-run` | Berichtet, was passieren würde, ohne etwas anzuhängen. |
| `--no-mark-seen` | Anhängen ohne das Seen-Flag. |

Exit-Codes:

| Code | Bedeutung |
|---|---|
| `0` | Alles wurde angehängt oder war bereits vorhanden. |
| `1` | Mindestens eine Nachricht ist fehlgeschlagen oder der Durchlauf selbst ist fehlgeschlagen. |
| `2` | Der Aufruf war falsch: ungültige oder fehlende Argumente, unbekanntes Konto, Ziel ist kein IMAP, Quelle ist gleich Ziel. |

Ein Aufruf verarbeitet ein Postfach, was eine Flotte von Postfächern über eine CSV mit Quelle, Ziel und Grenzwert automatisierbar macht.

> **Mehrere gleichzeitig ausführen.** Die Regel "ein Job pro Ziel" gilt nur innerhalb eines einzelnen Prozesses. Zwei gleichzeitige Befehlszeilen-Aufrufe gegen dasselbe Ziel-Postfach könnten daher jeweils ihren Duplikat-Index nehmen, bevor der andere mit dem Schreiben beginnt, und könnten dann beide dieselbe Mail anhängen. Teilen Sie die Arbeit so auf, dass jeder gleichzeitige Aufruf ein anderes Ziel hat, was der Normalfall ist, wenn jede Zeile einer CSV ein anderes Postfach darstellt.

## 🗓️ Wie der Grenzwert interpretiert wird {#how-the-cutoff-is-interpreted}

- Der Filter bezieht sich auf **das Sendedatum**, nicht darauf, wann eine Nachricht archiviert wurde. Der Zeitstempel "archiviert am" ist die Zeit des Archivierungsdurchlaufs und hat keine Bedeutung für einen Grenzwert.
- Ein relatives Fenster wie "die letzten zwölf Monate" wird **zu einem festen Datum aufgelöst, wenn der Job erstellt wird**. Ein Job kann lange laufen und danach wiederholt werden, und er muss jedes Mal dieselben Mails auswählen; ein gespeichertes relatives Fenster würde driften.
- Grenzwerte werden in der **konfigurierten Anzeige-Zeitzone** interpretiert, der gleichen, die der Suchbildschirm anzeigt, und die Untergrenze ist inklusive ab 00:00 Uhr dieses Tages. Eine Obergrenze schließt den gesamten Tag ein. Relative Fenster ("die letzten N Monate") werden ebenfalls in dieser Anzeigezeitzone aufgelöst, passend zur Art, wie `SentDate` gespeichert wird.

### Bekannte Einschränkung {#known-limitation}

- Wenn der Duplikat-Index `Offload:PrefetchMaxMessages` erreicht, wird der Umfang reduziert und protokolliert, anstatt es gegen einen einzelnen Ordner erneut zu versuchen. Der `restrictToFolder`-Fallback, den der Index-Builder bietet, wird derzeit vom Offload-Pfad nicht verwendet; das Erhöhen des Limits ist das empfohlene Abhilfemaß.

## 📋 Eine Migration, Ende zu Ende {#a-migration-end-to-end}

1. Erstellen Sie die Ziel-Postfächer. Für viele gleichzeitig siehe den CSV-Massenimport unter [Account Import](Account-Import.md).
2. Konfigurieren Sie `Offload:ExcludedSourceFolders` und `Offload:FolderRenameMap`. Beide sind standardmäßig leer, daher migriert das Überspringen dieser Schritte Spam-Ordner und erstellt duplizierte spezielle Ordner.
3. Bestätigen Sie, dass jedes Quell-Postfach vollständig archiviert ist, bevor Sie es auslagern.
4. **Führen Sie alles als Dry Run aus.** Überprüfen Sie die Zählungen und die aufgelösten Zielordnernamen, bevor etwas geschrieben wird.
5. Echter Durchlauf. Beginnen Sie mit `MaxConcurrentJobs` auf 2 und erhöhen Sie diesen erst, nachdem Sie beobachtet haben, wie der Zielserver damit umgeht; Dovecot begrenzt gleichzeitige Verbindungen pro Benutzer und pro IP.
6. Wiederholen Sie den Durchlauf zur Verifizierung. Erwarten Sie, dass nichts angehängt wurde und alles bereits vorhanden ist.
7. Deaktivieren Sie die Quell-Konten.

Der Durchsatz wird durch `BatchOperation:PauseBetweenEmailsMs` begrenzt, was standardmäßig 50 ms entspricht und somit maximal zwanzig Anhänge pro Sekunde zulässt, bevor die Serverlatenz berücksichtigt wird.

## 🔍 Was die Zähler bedeuten {#what-the-counters-mean}

| Zähler | Bedeutung |
|---|---|
| Angehängt (Appended) | An das Ziel geschrieben. Bei einem Dry Run: was geschrieben worden wäre. |
| Bereits vorhanden (Already present) | Das Ziel enthielt sie bereits, basierend auf einem der beiden Kriterien. |
| davon durch Fingerabdruck | Wie viele durch das zweite Kriterium statt durch die Message-ID erkannt wurden. |
| Ausgeschlossener Ordner | Übersprungen, weil der Quell-Ordner ausgeschlossen ist. |
| Fehlgeschlagen (Failed) | Konnte nicht angehängt werden. |

Eine Warnung wird gemeldet, wenn der Duplikat-Index nicht das gesamte Ziel-Postfach abdeckt, was oberhalb von `PrefetchMaxMessages` oder wenn ein Ordner nicht gelesen werden konnte, der Fall ist. In diesem Zustand kann ein wiederholter Durchlauf E-Mails anhängen, die in den Teilen, die nicht indiziert wurden, bereits vorhanden sind.

## ⚠️ Hinweise und Limits {#notes-and-limits}

- Wiederhergestellte Mails tragen nun ihr **originales Lieferdatum** als internes IMAP-Datum, das aus der `Received`-Kette der Nachricht entnommen wird und auf das Sendedatum zurückfällt. Zuvor trugen sie den Zeitpunkt des Archivierungsdurchlaufs, was die serverseitige Sortierung nach Ankunft und jede altersbasierte Regel im Ziel unterbrach.
- Da ein wiederholter Durchlauf das überspringt, was bereits vorhanden ist, kann ein falsches internes Datum nicht durch erneutes Ausführen korrigiert werden: Die Nachrichten werden erkannt und übersprungen. Stellen Sie dies vor einem produktiven Durchlauf korrekt ein oder löschen Sie die betroffenen Nachrichten im Ziel und führen Sie den Prozess erneut aus.
- Microsoft 365 wird nicht als Offload-Ziel unterstützt.
- Die Duplikatprüfung kann nur erkennen, was sie im Ziel-Postfach sehen kann. E-Mails, die das Ziel auf einem anderen Weg erreicht haben, werden nur erfasst, sofern die beiden Kriterien zufällig mit ihnen übereinstimmen.
