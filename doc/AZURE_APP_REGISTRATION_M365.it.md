# ☁️ Guida alla Registrazione dell'App Azure e alla Policy di Conservazione per Mail Archiver {#azure-app-registration-and-retention-policy-guide-for-mail-archiver}

[← Torna all'Indice della Documentazione](index.md)

## 📋 Panoramica {#overview}

Questa guida fornisce istruzioni complete per configurare la Registrazione dell'App Azure per il recupero delle email e per configurare le policy di Conservazione nell'applicazione Mail Archiver.

## 📚 Sommario {#table-of-contents}

1. [Panoramica](#overview)
2. [Registrazione dell'App Azure per il Recupero delle Email](#azure-app-registration-for-email-retrieval)
   - [Prerequisiti](#prerequisites)
   - [Crea Registrazione dell'App](#create-app-registration)
   - [Imposta le Autorizzazioni API Richieste](#set-required-api-permissions)
   - [Genera Client Secret](#generate-client-secret)
3. [Configura l'Account M365 di Mail Archiver](#configure-mail-archiver-m365-account)
4. [Configurazione della Policy di Conservazione](#retention-policy-setup)
   - [Configura la Policy di Conservazione](#configure-retention-policy)

## 🌐 Panoramica {#overview}

L'applicazione Mail Archiver supporta gli Account Microsoft 365 (M365) utilizzando il flusso di credenziali client OAuth2 per il recupero delle email. Inoltre, fornisce la funzionalità di policy di Conservazione per eliminare automaticamente le email dal server di posta dopo un periodo specificato, aiutando a gestire lo spazio di archiviazione mantenendo un Archivio completo.

## ☁️ Registrazione dell'App Azure per il Recupero delle Email {#azure-app-registration-for-email-retrieval}

### 🛠️ Prerequisiti {#prerequisites}

- Accesso amministrativo a Microsoft Entra ID (Azure AD)
- Un tenant Microsoft 365 con licenze Exchange Online

### 🚀 Crea Registrazione dell'App {#create-app-registration}

1. Naviga nel [Microsoft Entra Admin Center](https://entra.microsoft.com)
2. Accedi con il tuo Account amministratore
3. Nel pannello di navigazione a sinistra, seleziona **App registrations**
4. Clicca su **+ New registration** nella parte superiore della pagina App registrations
5. Compila i seguenti dettagli:
   - **Name**: Inserisci un nome descrittivo (es. "Mail Archiver M365 Provider")
   - **Supported account types**: Seleziona **Accounts in this organizational directory only** (Single tenant)
     - Questo è richiesto per il flusso di credenziali client utilizzato da Mail Archiver
   - **Redirect URI**: Lascia vuoto (non necessario per il flusso di credenziali client)
6. Clicca su **Register**

**Importante**: Prendi nota dei seguenti valori dalla pagina **Overview**:
- **Application (client) ID** - Ti servirà come `ClientId` in Mail Archiver
- **Directory (tenant) ID** - Ti servirà come `TenantId` in Mail Archiver

### 🔐 Imposta le Autorizzazioni API Richieste {#set-required-api-permissions}

1. Naviga su **API permissions** nel menu a sinistra
2. Clicca su **+ Add a permission**
3. Seleziona **Microsoft Graph**
4. Scegli **Application permissions** (richiesto per il flusso di credenziali client di Mail Archiver)
5. Aggiungi le seguenti autorizzazioni:
   - **Mail.Read** - Leggi la posta in tutte le Caselle di posta
   - **Mail.ReadWrite** - Leggi e scrivi la posta in tutte le Caselle di posta (anche per la funzione di Ripristino e per l'eliminazione)
   - **User.Read.All** - Leggi i profili completi di tutti gli utenti (richiesto per l'importazione della Casella di posta del tenant Microsoft 365; fornisce anche `assignedPlans` per il filtraggio della licenza Exchange)

6. Clicca su **Add permissions**
7. **CRITICO**: Clicca su **Grant admin consent for [Your Organization]**
8. Conferma cliccando su **Yes**

**Nota**: Le autorizzazioni di tipo Application sono richieste perché Mail Archiver utilizza il flusso di credenziali client per accedere alle Caselle di posta senza interazione dell'utente.

**Nota sull'ambito della Casella di posta**: poiché il client secret memorizzato è valido per l'intero tenant, la Casella di posta che un Account M365 legge non è libera di cambiare per ogni utente. Solo un amministratore può riassegnare la `EmailAddress` di un Account M365 che trasporta un segreto memorizzato, o creare un nuovo account copiando tale segreto (`CopyCredentialsFromAccountId`). Un self-manager mantiene la Casella di posta che gli è stata assegnata.

### 🔑 Genera Client Secret {#generate-client-secret}

1. Naviga su **Certificates & secrets** nel menu a sinistra
2. Sotto **Client secrets**, clicca su **+ New client secret**
3. Fornisci una descrizione (es. "Mail Archiver Secret")
4. Seleziona un periodo di scadenza
5. Clicca su **Add**
6. **Importante**: Copia immediatamente il **Value** e conservalo in modo sicuro. Questo segreto non verrà mostrato di nuovo.

## 📧 Configura l'Account M365 di Mail Archiver {#configure-mail-archiver-m365-account}

Dopo aver completato la registrazione dell'app, è necessario configurare un account di posta M365 in Mail Archiver con i seguenti valori:

### 📋 Valori Richiesti dalla Registrazione dell'App: {#required-values-from-app-registration}

1. **Client ID**: Copia l'**Application (client) ID** dalla pagina **Overview** della registrazione dell'app
2. **Client Secret**: Copia il **Value** che hai salvato quando hai creato il client secret
3. **Tenant ID**: Copia il **Directory (tenant) ID** dalla pagina **Overview** della registrazione dell'app

### 🚀 Creazione dell'Account M365 in Mail Archiver: {#creating-m365-account-in-mail-archiver}

1. Accedi alla tua applicazione Mail Archiver
2. Naviga su **Mail Accounts** > **Create**
3. Compila i seguenti campi:
   - **Name**: Nome descrittivo per l'account (es. "Sales Team M365")
   - **Email Address**: L'indirizzo email della Casella di posta di destinazione da archiviare
   - **Provider**: Seleziona **M365**
   - **Client ID**: Inserisci l'Application (client) ID della tua registrazione dell'app
   - **Client Secret**: Inserisci il valore del client secret che hai salvato
   - **Tenant ID**: Inserisci il Directory (tenant) ID della tua registrazione dell'app

4. Clicca su **Create**

### ⚠️ Note Importanti: {#important-notes}

- Il campo **Email Address** deve contenere l'effettiva Casella di posta che desideri archiviare quando crei un singolo Account M365.
- La registrazione dell'app deve avere le autorizzazioni per accedere alla Casella di posta specificata.
- Per creare Account per tutte o per alcune Caselle di posta selezionate nel tenant contemporaneamente, utilizza la guida [Microsoft 365 Tenant Mailbox Import](M365TenantImport.md).


## 🗑️ Configurazione della Policy di Conservazione {#retention-policy-setup}

L'applicazione Mail Archiver fornisce la funzionalità di policy di Conservazione per eliminare automaticamente le email dal server IMAP dopo che sono state archiviate con successo, aiutando a gestire lo spazio di archiviazione sul server IMAP mantenendo un Archivio completo.

### 🛠️ Configura la Policy di Conservazione {#configure-retention-policy}

1. Naviga su **Mail Accounts** nell'applicazione Mail Archiver
2. Crea un nuovo Account M365 o modifica uno esistente
3. Nel modulo di configurazione dell'account, individua il campo **Delete After Days**
4. Inserisci il numero di giorni dopo i quali le email archiviate devono essere eliminate dal server:
   - Ad esempio, inserisci `30` per eliminare le email dopo 30 giorni
   - Lascia vuoto per disabilitare l'eliminazione automatica
5. Salva la configurazione dell'account


## ℹ️ Informazioni Relative alle Caselle di Posta Migrate {#ℹ-information-regarding-migrated-mailboxes}

### 📁 Cartelle Non Visibili Dopo la Migrazione {#folders-not-visible-after-migration}

Se hai migrato la tua Casella di posta da un altro provider di posta a Microsoft 365, alcune Cartelle potrebbero non apparire nell'elenco delle Cartelle.

#### 🔍 Approfondimento {#background}

Mail Archiver recupera le informazioni sulle Cartelle dalle Caselle di posta M365 tramite le Microsoft Graph API. L'applicazione richiede correttamente tutte le Cartelle disponibili (incluse le Cartelle nascoste) e attraversa l'intera gerarchia delle Cartelle.

Tuttavia, le Microsoft Graph API restituiscono solo le Cartelle con `PR_CONTAINER_CLASS` impostato su `IPF.Note`. Durante le migrazioni di Caselle di posta da altri sistemi di posta, alle Cartelle può essere assegnata una classe di contenitore diversa, come `IPF.Imap`. Queste Cartelle non vengono esposte attraverso gli endpoint di elenco delle Cartelle della Graph API.

Questo comportamento influenza tutte le applicazioni che utilizzano questa API per il recupero delle Cartelle.

#### 🔧 Opzioni di Soluzione Alternativa {#workaround-options}

**Opzione 1: Utilizzare lo strumento MFCMAPI (Consigliato)**

1. Scarica [MFCMAPI](https://github.com/Microsoft/mfcmapi/) dal repository ufficiale di Microsoft
2. Avvia MFCMAPI e connettiti alla tua Casella di posta
3. Naviga in ogni Cartella mancante
4. Cambia la proprietà `PR_CONTAINER_CLASS` da `IPF.Imap` a `IPF.Note`
5. Riavvia Outlook e ricarica le Cartelle in Mail Archiver

**Opzione 2: Ricreare le Cartelle in Outlook**

1. Crea nuove Cartelle direttamente in Outlook (queste avranno la classe `IPF.Note` corretta)
2. Sposta tutte le email dalle Cartelle migrate alle nuove Cartelle
3. Elimina le vecchie Cartelle migrate, se desiderato

**Opzione 3: Script PowerShell (Per Modifiche di Massa)**

Per le Caselle di posta con molte Cartelle migrate, puoi utilizzare PowerShell con il modulo Exchange Online per cambiare la classe del contenitore per più Cartelle contemporaneamente. Contatta il tuo amministratore Exchange per assistenza con questo approccio.


---

**Nota**: Questa guida è aggiornata al 2025. Microsoft aggiorna regolarmente i propri servizi, pertanto alcuni elementi dell'interfaccia utente potrebbero differire. Fai sempre riferimento alla documentazione Microsoft più recente per le informazioni più aggiornate.
