# ☁️ Azure App Registration and Retention Policy Guide for Mail Archiver {#azure-app-registration-and-retention-policy-guide-for-mail-archiver}

[← Visszamenet a dokumentációs indexhez](index.md)

## 📋 Összefoglaló {#overview}

Ez a útmutató részletes utasításokat tartalmaz az Azure App Registration beállításához az e-mail lekéréshez, valamint a Mail Archiver alkalmazás megtalálási szabályainak (retention policies) konfigurálásához.

## 📚 Tartalomjegyzék {#table-of-contents}

1. [Összefoglaló](#overview)
2. [Azure App Registration az e-mail lekéréshez](#azure-app-registration-for-email-retrieval)
   - [Előfeltételek](#prerequisites)
   - [App Registration létrehozása](#create-app-registration)
   - [Szükséges API jogosultságok beállítása](#set-required-api-permissions)
   - [Client Secret generálása](#generate-client-secret)
3. [Mail Archiver M365 fiók konfigurálása](#configure-mail-archiver-m365-account)
4. [Megtartási szabály beállítása](#retention-policy-setup)
   - [Megtartási szabály konfigurálása](#configure-retention-policy)

## 🌐 Összefoglaló {#overview}

A Mail Archiver alkalmazás a Microsoft 365 (M365) fiókokat OAuth2 client credentials flow segítségével támogatja az e-mail lekéréshez. Emellett biztosít megtalálási szabály (retention policy) funkciót is, amely lehetővé teszi az e-mailek automatikus törlését a mail szerverről egy megadott időszak után, segítve ezzel a tárhely kezelését a teljes archiválás megőrzése mellett is.

## ☁️ Azure App Registration az e-mail lekéréshez {#azure-app-registration-for-email-retrieval}

### 🛠️ Előfeltételek {#prerequisites}

- Adminisztratív hozzáférés a Microsoft Entra ID (Azure AD) rendszerhez
- Microsoft 365 tenant Exchange Online licencszolgáltatással

### 🚀 App Registration létrehozása {#create-app-registration}

1. Navigáljon a [Microsoft Entra Admin Center](https://entra.microsoft.com) felületre
2. Jelentkezzen be az adminisztrátori fiókjával
3. A bal oldali navigációs paneлben válassza az **App registrations** lehetőséget
4. Kattintson a **+ New registration** gombra az App registrations oldal tetején
5. Töltse ki az alábbi adatokat:
   - **Name**: Adjon meg egy leíró név megnevezést (pl. "Mail Archiver M365 Provider")
   - **Supported account types**: Válassza az **Accounts in this organizational directory only** (Single tenant) opciót
     - Ez szükséges a Mail Archiver által használt client credentials flowhoz
   - **Redirect URI**: Hagyja üresen (nincs szükség a client credentials flowhoz)
6. Kattintson a **Register** gombra

**Fontos**: Jegyezze fel az alábbi értékeket a **Overview** oldalról:
- **Application (client) ID** - Erre szükségege lesz a Mail Archiverben a `ClientId` értékeként
- **Directory (tenant) ID** - Erre szüksége lesz a Mail Archiverben a `TenantId` értékeként

### 🔐 Szükséges API jogosultságok beállítása {#set-required-api-permissions}

1. Navigáljon az **API permissions** menüpontra a bal oldali menüben
2. Kattintson a **+ Add a permission** gombra
3. Válassza a **Microsoft Graph** lehetőséget
4. Válassza az **Application permissions** opciót (szükséges a Mail Archiver client credentials flowhoz)
5. Adja meg a következő jogosultságokat:
   - **Mail.Read** - E-mailek olvasása az összes mailboxban
   - **Mail.ReadWrite** - E-mailek olvasása és írása az összes mailboxban (mentési funkcióhoz és törléshez is)
   - **User.Read.All** - Minden felhasználó teljes profiljának olvasása (szükséges a Microsoft 365 tenant mailbox importálásához; emellett biztosítja a `assignedPlans` értékét az Exchange licenc szűréshez)

6. Kattintson az **Add permissions** gombra
7. **KRITIKUS**: Kattintson a **Grant admin consent for [Your Organization]** gombra
8. VConfirmáljon a **Yes** gomb megnyomásával

**Megjegyzés**: Az Application permisosiók szükségesek, mert a Mail Archiver a client credentials flow segítségével ér el a mailboxokhoz felhasználói interakció nélkül.

**Megjegyzés a mailbox scope-ra**: mivel a tárolt client secret tenant-szintű, a M365 fiók által olvasott mailbox nem változtatható szabadon minden felhasználó számára. Csak egy adminisztrátor módosíthatja az M365 fiók `EmailAddress` értékét, amely rendelkezik a tárolt secret-tel, vagy létrehozhat új fiókot az adott secret másolásával (`CopyCredentialsFromAccountId`). Egy önkezelő megőrzi a hozzá rendelt mailboxot.

### 🔑 Client Secret generálása {#generate-client-secret}

1. Navigáljon a **Certificates & secrets** menüpontra a bal oldali menüben
2. A **Client secrets** rész alatt kattintson a **+ New client secret** gombra
3. Adjon meg egy leírást (pl. "Mail Archiver Secret")
4. Válasszon egy lejárati időt
5. Kattintson az **Add** gombra
6. **Fontos**: Az értékeket (**Value**) azonnal másolja le és tárolja biztonságosan. Ez a secret nem lesz újra látható.

## 📧 Configure Mail Archiver M365 Account {#configure-mail-archiver-m365-account}

Az app registration befejezését követően konfigurálnia kell egy M365 e-mail fiókot a Mail Archiverben az alábbi értékekkel:

### 📋 Az App Registration szükséges értékei: {#required-values-from-app-registration}

1. **Client ID**: Másolja ki az **Application (client) ID** értéket az app registration **Overview** oldaláról
2. **Client Secret**: Másolja ki a **Value** értéket, amelyet a client secret létrehozásakor mentett el
3. **Tenant ID**: Másolja ki a **Directory (tenant) ID** értéket az app registration **Overview** oldaláról

### 🚀 M365 fiók létrehozása a Mail Archiverben: {#creating-m365-account-in-mail-archiver}

1. Alkalmazza be a Mail Archiver alkalmazásba
2. Navigáljon a **Mail Accounts** > **Create** menüpontba
3. Töltse ki az alábbi mezőket:
   - **Name**: Leíró név a fiókhoz (pl. "Sales Team M365")
   - **Email Address**: A cél mailbox e-mail címe, amelynek archiválása történik
   - **Provider**: Válassza az **M365** opciót
   - **Client ID**: Adja meg az Application (client) ID értéket az app registration-ból
   - **Client Secret**: Adja meg a mentett client secret értéket
   - **Tenant ID**: Adja meg a Directory (tenant) ID értéket az app registration-ból

4. Kattintson a **Create** gombra

### ⚠️ Fontos megjegyzések: {#important-notes}

- A **Email Address** mezőnek tartalmaznia kell a tényleges mailboxot, amelyet archiválni szeretne egyetlen M365 fiók létrehozásakor.
- Az app registration rendelkeznie kell a jogosultságokkal a megadott mailbox eléréséhez.
- A tenant összes vagy kiválasztott mailboxjához egyszerre történő fiókok létrehozásához használja a [Microsoft 365 Tenant Mailbox Import](M365TenantImport.md) útmutatót.


## 🗑️ Retention Policy Setup {#retention-policy-setup}

A Mail Archiver alkalmazás megtalálási szabály (retention policy) funkciót biztosít, amely lehetővé teszi az e-mailek automatikus törlését az IMAP szerverről a sikeres archiválás után, segítve ezzel a tárhely kezelését az IMAP szerveren a teljes archiválás megőrzése mellett is.

### 🛠️ Configure Retention Policy {#configure-retention-policy}

1. Navigáljon a **Mail Accounts** menüpontba a Mail Archiver alkalmazásban
2. Vagy stazzon egy új M365 fiókot, vagy szerkesztjen egy meglévőket
3. A fiók konfigurációs űrlapon keresse meg a **Delete After Days** mezőt
4. Adja meg a napok számát, miután az archivált e-maileket törölni kell a szerverről:
   - Például adjon meg egy `30` értéket, hogy az e-mailek 30 nap után törlődjenek
   - Hagyja üresen az automatikus törlés kikapcsolásához
5. Mentse a fiók konfigurációt


## ℹ️ Information Regarding Migrated Mailboxes {#ℹ-information-regarding-migrated-mailboxes}

### 📁 Folders Not Visible After Migration {#folders-not-visible-after-migration}

Ha a mailboxot egy másik e-mail szolgáltatóról Microsoft 365-be migrálta, előfordulhat, hogy egyes mappák nem jelennek meg a mappa listában.

#### 🔍 Háttér {#background}

A Mail Archiver a Microsoft Graph API segítségével szedi ki a mappainformációkat a M365 mailboxokból. Az alkalmazás helyesen kéri az összes elérhető mappát (beleértve a rejtett mappákat is), és végigjárja a teljes mappa hierarchiát.

Azonban a Microsoft Graph API csak olyan mappákat ad vissza, ahol a `PR_CONTAINER_CLASS` értéke `IPF.Note`. Más e-mail rendszerekből történő mailbox migráció során a mappák más konténertípushoz (container class) társíthatók, például a `IPF.Imap` típushoz. Ezek a mappák nem érhetőek el a Graph API mappa-listázási végpontjai keresztül.

Ez a viselkedés minden olyan alkalmazásra vonatkozik, amely ezt az API-t használja a mappák lekéréséhez.

#### 🔧 Megoldási lehetőségek {#workaround-options}

**Megoldás 1: Használja a MFCMAPI eszközt (Ajánlott)**

1. Töltse le a [MFCMAPI](https://github.com/Microsoft/mfcmapi/) eszközt a Microsoft hivatalos tárolójából
2. Indítsa el a MFCMAPI-t, és csatlakozzon a mailboxhoz
3. Navigáljon az egyes hiányzó mappákhoz
4. Állítsa át a `PR_CONTAINER_CLASS` tulajdonságot `IPF.Imap`-ről `IPF.Note`-re
5. Indítsa újra az Outlookot, és töltje be újra a mappákat a Mail Archiverben

**Megoldás 2: Mappák újra létrehozása Outlookban**

1. Hozzon létre új mappákat közvetlenül az Outlookban (ezek a helyes `IPF.Note` osztályt fogják kapni)
2. Mozdagató e-maileket a migrált mappákból az új mappákba
3. Ha meg kívánja, törölje a régi, migrált mappákat

**Megoldás 3: PowerShell szkript (Tömeges változtatásokhoz)**

Sok migrált mappával rendelkező mailboxok esetén a PowerShell és az Exchange Online modul használatával egyszerre több mappa konténertípusát is megváltoztathatja. Az ehhez kapcsolódó segítségért forduljon az Exchange adminisztrátorához.


---

**Megjegyzés**: Ez az útmutató a 2025-ös állapotnak megfelelően készült. A Microsoft rendszeresen frissíti szolgáltatásait, így bizonyos felleti elemek eltérhetnek. Mindig a legfrissebb Microsoft dokumentációt tekintse alapul a legpontosabb információkért.
