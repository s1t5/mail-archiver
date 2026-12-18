# 📋 Registro di controllo {#access-log}

[← Torna all'indice della documentazione](index.md)

## 📋 Panoramica {#overview}

Questa guida spiega la funzionalità del registro di controllo nell'applicazione Mail Archiver, che consente la registrazione e la visualizzazione delle attività degli utenti all'interno del sistema. Questa funzionalità è fondamentale per scopi di monitoraggio, sicurezza e debugging.

## 📊 Cosa viene registrato {#what-is-logged}

L'applicazione registra vari tipi di attività degli utenti, tra cui:

1. **Login e Logout** - Registrazione delle operazioni di login e logout
2. **Operazioni di ricerca** - Registrazione delle richieste di ricerca email all'interno del sistema
3. **Apertura email** - Registrazione quando gli utenti aprono il contenuto di un'email
4. **Download email** - Registrazione quando gli utenti scaricano email
5. **Ripristino email** - Registrazione quando gli utenti effettuano il ripristino di email archiviate
6. **Gestione Account** - Registrazione delle azioni relative all'Account
7. **Operazioni di eliminazione** - Registrazione delle azioni di eliminazione
8. **Esportazione dati di audit** - Registrazione delle esecuzioni di esportazione dei dati di audit (inizio e risultato, vedi [Esportazione dati di audit](AuditExport.md))

## 📝 Tipi di azione e descrizioni {#action-types-and-descriptions}

Le azioni registrate sono categorizzate nei seguenti tipi:

### Login {#login}
- **Descrizione**: Registra quando un utente effettua il login nel sistema
- **Dettagli**: Username, timestamp

### Logout {#logout}
- **Descrizione**: Registra quando un utente effettua il logout dal sistema
- **Dettagli**: Username, timestamp

### Search {#search}
- **Descrizione**: Registra le richieste di ricerca all'interno del sistema email
- **Dettagli**: Username, timestamp, parametri di ricerca

### Open {#open}
- **Descrizione**: Registra quando un utente apre un'email
- **Dettagli**: Username, timestamp, email ID, mittente, oggetto

### Download {#download}
- **Descrizione**: Registra quando gli utenti scaricano email
- **Dettagli**: Username, timestamp, email ID, mittente, oggetto

### Restore {#restore}
- **Descrizione**: Registra quando gli utenti effettuano il ripristino di email archiviate
- **Dettagli**: Username, timestamp, email ID, mittente, oggetto

### Account {#account}
- **Descrizione**: Registra le azioni relative all'Account (creazione, modifica, ecc.)
- **Dettagli**: Username, timestamp, account ID

### Deletion {#deletion}
- **Descrizione**: Registra le operazioni di eliminazione su email o altre risorse
- **Dettagli**: Username, timestamp, risorsa interessata
- **Motivo dell'eliminazione**: Con `DeletionPolicy:RequireReason=true` ogni eliminazione manuale richiede un motivo, che viene mostrato sotto la voce e memorizzato nel registro di controllo
- **Nota sulla conformità**: Le operazioni di eliminazione vengono registrate per scopi di audit di conformità

## 🔍 Opzioni di filtro {#filter-options}

La pagina del registro offre le seguenti opzioni di filtro:

1. **Data** - Filtra per intervallo di date (Da-A)
2. **Username** - Filtra per un utente specifico (Solo Admin)
3. **Tipo di azione** - Filtra per un tipo di azione specifico

## 🖥️ Visualizzazione del registro {#log-display}

I log sono visualizzati in formato tabella con le seguenti colonne:

- **Timestamp**: Data e ora dell'azione
- **Username**: Nome dell'utente coinvolto
- **Type**: Tipo di azione con codifica a colori
- **Information**: Dettagli aggiuntivi sull'azione

Per i dispositivi mobili, i log sono visualizzati in formato card.

## 🔐 Autorizzazioni di accesso {#access-permissions}

- **Utenti non-admin**: Possono visualizzare solo i propri log
- **Utenti admin**: Possono visualizzare i log di tutti gli utenti e filtrare per utente

## 🔌 REST API {#rest-api}

Gli amministratori possono leggere le stesse voci tramite la REST API con una chiave API admin:

```
GET /api/v1/logs
```

L'endpoint supporta gli stessi filtri della pagina (`from`, `to`, `username`, `type`) oltre alla paginazione, e restituisce il motivo dell'eliminazione come `deletionReason`. Vedere la documentazione [REST API](API.md#access-logs) per i dettagli.

## 📤 Esportazione dati di audit {#audit-data-export}

Gli admin possono aprire la pagina dedicata [Esportazione dati di audit](AuditExport.md) direttamente dalla pagina dei Log. Crea pacchetti di dati massivi tabulari (INDEX.XML + CSV) dall'Archivio per strumenti di audit esterni. Ogni esecuzione di esportazione scrive due voci nel registro di controllo del tipo **Esportazione dati di audit** (inizio e risultato), che sono elencate e filtrabili nella pagina dei Log come tutte le altre voci.

Per i dettagli consultare la [guida all'Esportazione dati di audit](AuditExport.md).
