# 📥 Importing Mail in the Web UI (EML / MBox) {#importing-mail-in-the-web-ui-eml-mbox}

[← Back to Documentation Index](index.md)

## 📋 Overview {#overview}

Oltre alla [command line interface](CLI.md) e all'
[CSV account import](Account-Import.md), Mail Archiver può importare un esistente
archivio mail **tramite l'interfaccia web**. Sono presenti due moduli di caricamento:

| Modulo | File accettati | Risultato |
|------|---------------|--------|
| **Import MBox** | `.mbox`, `.mbx` | Ogni messaggio nel file viene importato in **una** cartella a tua scelta |
| **Import EML** | `.zip` contenente file `.eml` | La **struttura delle cartelle all'interno dello ZIP** decide dove finisce ogni messaggio |

Entrambi i moduli archiviano i messaggi in un Account Mail Archiver esistente, entrambi vengono eseguiti come
**background jobs** e entrambi **saltano automaticamente i duplicati** — importare
lo stesso file due volte non crea una seconda copia.

> 💡 **Tip**: Se il tuo Archivio è già sul server come file, preferisci la
> [CLI](CLI.md). Evita il caricamento tramite browser ed è la
> scelta migliore per Archivio di molti gigabyte.

## 🧭 Access {#access}

1. Apri **Mail Accounts** nel menu principale.
2. Usa il menu a discesa **Import** sopra l'elenco degli account e scegli
   **Import MBox** o **Import EML**.

I moduli sono disponibili per gli **admin** (tutti gli account) e i **self managers**
(gli account a loro assegnati); vedi
[User Management](UserManagement.md#-user-account-permissions). Solo gli account **abilitati**
vengono offerti come destinazioni di importazione — un account disabilitato non può essere selezionato.

## 📨 Import MBox {#import-mbox}

MBox è il formato utilizzato dalla maggior parte dei client di posta per le cartelle esportate e dai
backup in stile `mbox`.

| Campo | Significato |
|-------|---------|
| **MBox File** | Il file `.mbox` / `.mbx` da caricare |
| **Target Account** | L'Account Mail Archiver che riceve i messaggi |
| **Target Folder** | La cartella in cui vengono importati i messaggi. Scegline una dall'elenco delle cartelle esistenti dell'account, o digita un nuovo nome — una cartella che non esiste ancora viene **creata automaticamente** durante l'importazione. Di default è `INBOX`. |

Tutti i messaggi nel file vengono importati in quella singola cartella di destinazione. Il file MBox
in sé non contiene informazioni sulle cartelle, quindi la struttura della Casella di posta originale
non viene ricostruita — se ne hai bisogno, usa la procedura EML/ZIP.

## 🗂️ Import EML {#import-eml}

L'importazione EML richiede un **Archivio ZIP** i cui elementi sono file `.eml`.

- I file `.eml` nella **root** dello ZIP vengono importati in `INBOX`.
- I file `.eml` in una **sottocartella** vengono importati in una cartella con lo **stesso
  nome** di quella sottocartella.

Quindi uno ZIP strutturato come questo:

```
mailbox.zip
├── 2024-invoice.eml            → INBOX
├── Archive/
│   └── old-message.eml         → Archive
└── Projects/
    └── 2026/
        └── kickoff.eml         → Projects/2026
```

ripristina l'albero delle cartelle insieme ai messaggi. I singoli file `.eml` possono essere
caricati racchiudendoli prima in uno ZIP (`zip emails.zip *.eml`).

## ⚙️ Shared behaviour {#shared-behaviour}

Entrambi i moduli si comportano allo stesso modo una volta premuto **Start Import**:

- **File size limit** — configurato con `Upload__MaxFileSizeGB` (default **10 GB**).
  Il modulo mostra il limite attuale accanto al selettore dei file.
- **Background processing** — il caricamento viene messo in coda come un job; non è necessario
  mantenere aperto il browser.
- **Duplicate handling** — i messaggi che sono già nell'Archivio vengono saltati
  e contati separatamente. I duplicati vengono identificati tramite l'header `Message-ID`,
  l'oggetto e la data di invio (entro un giorno).
- **Malformed input** — i file illeggibili vengono saltati singolarmente e segnalati nella
  pagina di stato invece di interrompere l'intera importazione.
- **Progress** — verrai portato direttamente alla pagina di stato del job, che mostra l'ID
  del job, il nome del file, la dimensione del file, lo stato, i messaggi processati/totali e i conteggi in corso. Lo stesso job appare anche nella pagina [Jobs](BackgroundJobs.md).
- **Cancelling** — un'importazione in corso può essere annullata dalla sua pagina di stato. I
  messaggi importati fino a quel punto rimangono nell'Archivio.
- **Audit trail** — l'importazione viene scritta nel [access log](Logs.md), e il
  valore di archiviazione per Account viene aggiornato successivamente (vedi
  [Per-Account Storage](AccountStorage.md)).

### Job statuses {#job-statuses}

`Queued` → `Running` → `Completed` / `Failed` / `Cancelled`

Un job terminato riporta quanti messaggi sono stati importati, quanti sono falliti e quanti
sono stati saltati come duplicati — ad esempio
*"1420 imported, 3 failed, 87 duplicates"*. In caso di importazione riuscita, il file caricato
viene eliminato dal server; le voci fallite vengono mantenute per la durata del
job in modo da poter vedere cosa è stato rifiutato.

## ⚠️ Things to watch out for {#things-to-watch-out-for}

- **Wrong file type** — il caricamento viene rifiutato a meno che l'estensione non sia una tra
  `.mbox`, `.eml` o `.zip`. Il selettore del modulo EML accetta solo `.zip`, quello del modulo
  MBox solo `.mbox` e `.mbx`.
- **"0 imported, N duplicates"** — questo non è un errore. I messaggi sono già
  nell'Archivio, molto probabilmente a causa di un'importazione o Sincronizzazione precedente della stessa sorgente.
- **Very large archives** — un file MBox viene letto messaggio per messaggio, quindi un
  file di molti gigabyte richiede tempo anche in background. Controlla il progresso sulla
  pagina di stato invece di ricaricare il file.
- **Free disk space** — il file caricato viene archiviato temporaneamente sul server e
  necessita di spazio accanto al database dell'Archivio.
- **Folder names with special characters** — i nomi delle cartelle vengono presi dai percorsi ZIP
  o dal tuo input; controlla l'elenco delle cartelle dell'account dopo l'importazione se hai
  usato caratteri insoliti.

## 🔗 Related Documentation {#related-documentation}

- [CLI commands](CLI.md) — importazione da una directory montata
- [Account Import (CSV)](Account-Import.md) — aggiungere molti Account in una volta sola
- [Background Jobs](BackgroundJobs.md) — monitorare e annullare i job di importazione
- [Exporting a Mail Account](Export-Account.md) — la direzione opposta
- [Setup and Parameters](Setup.md) — impostazioni `Upload__*`
