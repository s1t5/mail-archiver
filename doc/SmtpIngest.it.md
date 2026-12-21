# 📬 SMTP Ingest {#smtp-ingest}

[← Torna all'indice della documentazione](index.md)

## 📋 Panoramica {#overview}

L'ingest SMTP consente a un server di posta a monte (Postfix, Mailcow, Exchange, ...) di **inviare** (push) la posta in Mail Archiver tramite SMTP, invece di far interrogare le Caselle di posta a Mail Archiver tramite IMAP. Si tratta di un listener SMTP integrato che accetta i messaggi, mappa i destinatari dell'envelope agli Account dell'Archivio e archivia il messaggio attraverso lo stesso percorso utilizzato dalla Sincronizzazione IMAP e Microsoft Graph.

Il listener **non invia mai posta**. Non dispone di una coda in uscita né di un relay. I messaggi senza un Account corrispondente e i messaggi che non possono essere analizzati vengono accettati con `250` e scartati, in modo che una copia BCC non possa mai tornare indietro al mittente originale o avviare un loop di posta. Solo un guasto temporaneo del database riceve una risposta con `451`, il che spinge il server a monte a riprovare più tardi.

L'ingest SMTP è **disabilitato per impostazione predefinita**.

## ⚙️ Configurazione {#configuration}

Aggiungi la sezione a `appsettings.json` o imposta le variabili d'ambiente nel tuo file compose. Gli endpoint sono un elenco; ripeti le chiavi `Endpoints__N__...` per avere più di un socket in ascolto.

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

| Impostazione | Predefinito | Significato |
|---------|---------|---------|
| `SmtpIngest__Enabled` | `false` | Attiva il listener. |
| `SmtpIngest__Endpoints__N__Address` | `127.0.0.1` | Interfaccia da collegare. Usa `0.0.0.0` quando l'MTA viene eseguito in un altro container. |
| `SmtpIngest__Endpoints__N__Port` | `2525` | Porta in ascolto. |
| `SmtpIngest__Endpoints__N__ImplicitTls` | `false` | `false` con un certificato offre **STARTTLS**; `true` si aspetta TLS dal primo byte (SMTPS). |
| `SmtpIngest__Endpoints__N__CertificatePath` | vuoto | Percorso di un certificato PFX/PKCS#12. Senza di esso la porta è in testo semplice. |
| `SmtpIngest__Endpoints__N__CertificatePassword` | vuoto | Password del file PFX. |
| `SmtpIngest__MaxMessageSizeMb` | `100` | Messaggio più grande accettato. I messaggi più grandi vengono rifiutati durante la transazione SMTP. |
| `SmtpIngest__DefaultFolder` | `INBOX` | Nome della Cartella memorizzata sull'email archiviata. |
| `SmtpIngest__AcceptUnknownRecipients` | `true` | `true`: accetta e scarta un destinatario non mappato con `250`. `false`: rifiutalo a RCPT con `550`. |
| `SmtpIngest__RequireAuthentication` | `false` | Richiede AUTH con le credenziali sottostanti. **Necessita di un certificato su ogni endpoint**, vedi [Authentication needs TLS](#authentication-needs-tls). |
| `SmtpIngest__Username` / `SmtpIngest__Password` | vuoto | Singola credenziale accettata quando l'autenticazione è richiesta. |
| `SmtpIngest__DeliveryLogRetentionDays` | `30` | Età alla quale le righe nel log di consegna vengono rimosse dalla manutenzione giornaliera del database. `0` le mantiene per sempre. |

Per TLS, monta il certificato nel container e punta `CertificatePath` ad esso, ad esempio `SmtpIngest__Endpoints__0__CertificatePath: /app/certs/smtp.pfx`.
Il certificato viene caricato una sola volta all'avvio del listener.

## 🧭 Pagina di amministrazione {#admin-page}

Gli amministratori raggiungono la pagina tramite il pulsante **SMTP Ingest** nella pagina degli account (`/SmtpIngest`). Essa mostra:

- **Status**: se il listener è in esecuzione, gli endpoint configurati e i contatori per le consegne accettate, archiviate, duplicate, non mappate e fallite, oltre all'ultimo orario di ricezione e all'ultimo errore del listener.
- **Recipient mappings**: le regole descritte di seguito. Aggiungile, modificale, disabilitale o eliminale qui.
- **Recent deliveries**: le ultime 100 transazioni con mittente dell'envelope, destinatari, risultato, account di destinazione e dettaglio dell'errore.

La pagina è in sola lettura rispetto al listener stesso; abilitarlo o disabilitarlo richiede una modifica della configurazione e un riavvio.

## 🗺️ Mappature dei Destinatari {#recipient-mappings}

Una regola di mappatura associa un destinatario dell'involucro a uno o più Account di Archivio.
I pattern non sono case-sensitive e vengono memorizzati in formato normalizzato in minuscolo.

| Tipo | Pattern | Cosa fa |
|------|---------|--------------|
| **Deliver to account** | indirizzo esatto (`alice@example.org`) o `@domain` | Archivia nell'Account esistente selezionato. Una regola `@domain` invia ogni indirizzo di quel dominio allo stesso Account. |
| **Auto-provision account** | solo `@domain` | Per ogni indirizzo del destinatario, riutilizza l'Account con quell'indirizzo email o ne crea uno (`Provider = IMPORT`) e opzionalmente concede a un utente l'accesso ad esso. Solo il destinatario dell'involucro attiva la creazione; vedere il passaggio di risoluzione 5 per i candidati nell'header. |
| **Route by headers** | indirizzo esatto | Utilizza gli header del messaggio (`To`, `Cc`, `Bcc`, `Delivered-To`, `X-Original-To`, `X-Envelope-To`, `Envelope-To`, `X-Rcpt-To`) come candidati, risolve nuovamente ogni candidato e archivia una copia per ogni Account risultante. Un Account di fallback opzionale riceve il messaggio quando nessun candidato viene risolto. |

Ordine di risoluzione per destinatario:

1. Una regola di indirizzo esatto prevale su una regola `@domain`.
2. Le regole disabilitate vengono ignorate.
3. L'auto-provisioning controlla prima `lower("EmailAddress")` su tutti i provider. Un Account esistente (ad esempio un Account IMAP dello stesso indirizzo) viene riutilizzato, mai duplicato. La ricerca e l'inserimento sono serializzati con un lock advisory di PostgreSQL, quindi due consegne simultanee a un nuovo indirizzo creano un solo Account.
4. Molteplici destinatari dell'involucro che risolvono nello stesso Account vengono sottoposti a Deduplicazione; il messaggio viene archiviato una sola volta in quell'Account.
5. L'auto-provisioning crea Account solo per i destinatari dell'involucro. Un candidato preso dagli header del messaggio da una regola **Route by headers** è fornito dal mittente, quindi una regola **Auto-provision account** consegna all'Account corrispondente quando questo esiste già e non crea mai un Account per un indirizzo presente nell'header.

Gli Account auto-provisioned non hanno credenziali IMAP, sono contrassegnati come **Import Only** e vengono saltati dallo scheduler e dalle azioni di Sincronizzazione manuale. Il loro `LastSync` rimane all'epoca Unix. Se una regola ha un **Owner**, l'utente è collegato all'Account tramite `UserMailAccount`; senza un proprietario, solo gli amministratori possono vedere il nuovo Account finché non viene assegnato nella gestione utenti.

## 📬 Mailcow Journaling {#mailcow-journaling}

Mailcow non dispone di una funzione di push dell'Archivio integrata, quindi il journaling è costruito combinando due delle sue funzionalità: una **BCC map** copia ogni messaggio a un indirizzo di journal dedicato, e una **transport map** instrada quell'indirizzo verso il listener. Il dominio di journal non necessita di una Casella di posta; funge solo da target di inoltro. La procedura guidata qui sotto corrisponde a una configurazione di test verificata: mailcow su un IP nudo senza DNS e senza TLS, dominio di journal `archive.mailcow.local`.

### Target scenario {#target-scenario}

Ogni messaggio dell'istanza mailcow, in entrata e in uscita, finisce nel proprio Account di Archivio dedicato in Mail Archiver, senza interruzioni:

- Ogni Casella di posta di un dominio in journaling riceve le proprie regole BCC (una in entrata, una in uscita) verso `localpart@archive.mailcow.local`.
- La regola Auto-provision sul dominio di journal trasforma ogni indirizzo di journal distinto nel proprio Account di Archivio (`Provider = IMPORT`), in modo che l'Archivio rispecchi la lista delle Caselle di posta uno-a-uno.
- Le copie sono "cieche" e il listener non invia mai posta, quindi nessuna copia viene respinta e non si avviano loop di posta; un archiver irraggiungibile significa un tentativo di riprova in coda, non una perdita.
- Un messaggio che raggiunge diversi Account viene memorizzato una volta per Account, e i duplicati per Account vengono riconosciuti tramite Message-ID.

### Prerequisites {#prerequisites}

- Mailcow in esecuzione.
  `MAILCOW_HOSTNAME` deve essere un FQDN non numerico anche quando non esiste alcun record DNS: postfix rifiuta un `myhostname` numerico e non si avvia.
- Mail Archiver con `SmtpIngest__Enabled: "true"`, listener collegato a `0.0.0.0` e la porta pubblicata (ad esempio `2525:2525`). Il prossimo salto (next hop) deve essere raggiungibile dal container postfix: `127.0.0.1` all'interno del container è il container stesso, quindi utilizzare l'IP dell'host.

### 1. Route the journal domain to the listener {#1-route-the-journal-domain-to-the-listener}

Admin UI: System > Configuration > Routing > Transport Maps, una voce per ogni installazione mailcow:

- Destination: `archive.mailcow.local` (un dominio fittizio a tua scelta, non utilizzato da alcuna Casella di posta)
- Next Hop: `[mail-archiver-host]:2525` (host e porta del listener, host tra parentesi quadre)

### 2. Copy mail to the journal address {#2-copy-mail-to-the-journal-address}

Admin UI: Email > Configuration > Address Rewriting > BCC Maps. Per ogni dominio che si desidera mettere in journaling, al massimo una regola in entrata e una in uscita:

- Local Destination: il dominio in mailcow, ad esempio `your-domain.com`
- BCC Type: Recipient-dependent (incoming mail)
- BCC Destination: `journal@archive.mailcow.local`
- Active: enabled
- Seconda regola con BCC Type Sender-dependent per la posta in uscita

Esiste solo una regola in entrata e una in uscita per dominio; modificare le regole esistenti invece di aggiungerne una seconda. Le copie sono cieche, i destinatari originali non le vedono.

### 3. One archive account per mailbox (optional) {#3-one-archive-account-per-mailbox-optional}

Un singolo indirizzo di journal inserisce tutta la posta di journal in un unico Account. Per mettere in journaling ogni Casella di posta nel proprio Account, assegna a ogni Casella di posta la propria regola BCC con Local Destination impostata sull'indirizzo della Casella di posta e BCC Destination impostata su `localpart@archive.mailcow.local`. Una regola con un indirizzo specifico come Local Destination viene accettata solo quando quell'indirizzo esiste come Casella di posta o alias in mailcow. La regola del dominio del passaggio 4 rimane in vigore.

### 4. Map the journal domain in the archiver {#4-map-the-journal-domain-in-the-archiver}

Sulla pagina SMTP Ingest (collegata dalla pagina degli account) crea una regola per `@archive.mailcow.local` con tipo **Auto-provision account**. Ogni indirizzo di journal distinto provvederà quindi a configurare il proprio Account (`Provider = IMPORT`).

### 5. Verify {#5-verify}

Invia una mail a un indirizzo del dominio e una dal dominio, quindi controlla il registro di consegna sulla pagina SMTP Ingest e sulla pagina degli account per gli account configurati automaticamente. Dall'interno dello stack mailcow:

```bash
printf 'From: test1@mailcow.test\nTo: test2@mailcow.test\nSubject: test\n\n' \
  | docker exec -i mailcowdockerized-postfix-mailcow-1 sendmail -t
```

I contatori sulla pagina SMTP Ingest sono in memoria e si resettano con un riavvio; il registro di consegna stesso è memorizzato nel database e sopravvive al riavvio.

### Notes {#notes}

- Se l'archiver è irraggiungibile, Postfix mantiene la copia BCC in coda e riprova; la consegna normale non viene bloccata.
- Il listener risponde `250` per le copie non mappate o non analizzabili, quindi una copia di journal non può essere respinta al mittente originale.
- Per la crittografia, utilizza un endpoint STARTTLS con un certificato e imposta `smtp_tls_security_level = encrypt` per il prossimo salto, oppure mantieni la porta dietro un firewall. Un endpoint TLS implicito richiede la modalità wrapper e non è coperto da una semplice voce di trasporto.

## 📦 Cosa viene memorizzato {#what-gets-stored}

- Ogni Account di destinazione riceve la propria riga `ArchivedEmail` con lo stesso
  Message-ID, la Cartella predefinita configurata e la normale gestione dei duplicati.
  Un messaggio che raggiunge due Account viene memorizzato due volte, una volta per Account.
- Il rilevamento dei duplicati è per Account. Se un Account viene sincronizzato anche tramite IMAP e
  la copia nell'Archivio esiste già, la successiva Sincronizzazione IMAP riconosce il Message-ID
  e salta il messaggio.
- Quando **Original Message Storage** è abilitato, gli esatti byte SMTP `DATA` vengono
  memorizzati con la sorgente `smtp`, in modo che `X-Raw-Message-Source: smtp` li identifichi.
  Gli Allegati partecipano alla normale Deduplicazione degli Allegati.
- Il registro di consegna registra una riga per ogni Account di destinazione, oltre alle righe per i messaggi
  non mappati e falliti. Un'e-mail memorizzata la cui originale non è stata possibile scrivere viene registrata
  come **Stored** con un testo di dettaglio. Le righe più vecchie di `DeliveryLogRetentionDays` vengono rimosse dalla
  manutenzione del database.

## 🔒 Note sulla sicurezza {#security-notes}

- Vincola il listener a `127.0.0.1` o a un'interfaccia interna. Il listener non
  espone una allowlist di IP remoti, quindi la rete circostante funge da controllo degli accessi.
- Aggiungi un firewall davanti all'applicazione come secondo livello: limita la
  porta di ascolto all'indirizzo o alla rete dell'MTA con un firewall dell'host, una
  policy di rete del container o una regola del firewall sul percorso, in modo che nessun altro host possa raggiungerlo.
- Usa un certificato (STARTTLS o TLS implicito) e abilita
  `RequireAuthentication` quando l'MTA si connette su una rete non attendibile.
  L'autenticazione funziona solo su TLS, vedi [Authentication needs TLS](#authentication-needs-tls).
- Il listener accetta solo posta. Non apre mai connessioni in uscita e non invia mai
  notifiche, bounce o report sullo stato di consegna.

### Authentication needs TLS {#authentication-needs-tls}

`RequireAuthentication` funziona solo su un endpoint con un certificato
(`CertificatePath`). La libreria SMTP offre `AUTH` solo sulle sessioni TLS, mai su una
connessione in chiaro. Imposta `RequireAuthentication` senza un certificato e nessun client potrà
autenticarsi, eppure ogni `MAIL FROM` verrà comunque rifiutato con `530 authentication required`.
Un `530` è un errore permanente, quindi l'MTA a monte rimanda indietro la copia del journal al mittente.
L'applicazione non avverte di questa combinazione all'avvio.

Per utilizzare l'autenticazione:

- Imposta `SmtpIngest__Endpoints__N__CertificatePath` (e `CertificatePassword`) per **ogni**
  endpoint. `RequireAuthentication` si applica a tutti gli endpoint, inclusi quelli senza
  un certificato.
- Imposta `SmtpIngest__ImplicitTls` su `true` per il TLS implicito, o lascia che l'MTA utilizzi STARTTLS
  sull'endpoint.
- Configura l'MTA per utilizzare STARTTLS o il TLS implicito per questo prossimo salto. Una connessione che
  rimane in chiaro non può autenticarsi ed è rifiutata.

## 🛠️ Risoluzione dei problemi {#troubleshooting}

- La scheda di stato mostra **Not listening** e l'ultimo errore quando la porta è
  già in uso o il certificato non può essere caricato. Il listener riprova ogni
  30 secondi; correggi la configurazione e riavvia o attendi il prossimo tentativo.
- Un messaggio con risultato **Unmapped** ha raggiunto il listener ma nessuna regola è corrispondente.
  Aggiungi una mappatura o disabilita `AcceptUnknownRecipients` per rifiutare i destinatari sconosciuti
  al momento del RCPT.
- L'MTA riporta `530 authentication required` per ogni messaggio sebbene le sue
  credenziali siano corrette: l'endpoint non ha un certificato, quindi `AUTH` non viene mai offerto.
  Vedi [Authentication needs TLS](#authentication-needs-tls).
- Una riga **Stored** con il dettaglio *Archived, but the original message could not be
  stored* è una nuova email la cui originale non è stata possibile scrivere, ad esempio perché il
  disco è pieno. L'email stessa è stata inserita nell'Archivio.
- Una riga **Failed** contiene il messaggio di eccezione nella colonna dei dettagli. Un
  guasto temporaneo del database restituisce `451` all'MTA, che mantiene il messaggio nella
  sua coda e riprova.
