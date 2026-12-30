# ☁️ Azure App Registration and Retention Policy Guide for Mail Archiver {#azure-app-registration-and-retention-policy-guide-for-mail-archiver}

[← Back to Documentation Index](index.md)

## 📋 Przegląd {#overview}

Niniejszy przewodnik zawiera szczegółowe instrukcje dotyczące konfiguracji rejestracji aplikacji Azure w celu pobierania wiadomości e-mail oraz konfiguracji polityk przechowywania w aplikacji Mail Archiver.

## 📚 Spis treści {#table-of-contents}

1. [Przegląd](#overview)
2. [Rejestracja aplikacji Azure dla pobierania wiadomości e-mail](#azure-app-registration-for-email-retrieval)
   - [Wymagania wstępne](#prerequisites)
   - [Utwórz rejestrację aplikacji](#create-app-registration)
   - [Ustaw wymagane uprawnienia API](#set-required-api-permissions)
   - [Wygeneruj Client Secret](#generate-client-secret)
3. [Skonfiguruj Konto M365 w Mail Archiver](#configure-mail-archiver-m365-account)
4. [Konfiguracja polityki przechowywania](#retention-policy-setup)
   - [Skonfiguruj politykę przechowywania](#configure-retention-policy)

## 🌐 Przegląd {#overview}

Aplikacja Mail Archiver obsługuje konta Microsoft 365 (M365), korzystając z przepływu poświadczeń klienta OAuth2 do pobierania wiadomości e-mail. Dodatkowo zapewnia funkcjonalność polityki przechowywania, która automatycznie usuwa wiadomości e-mail z serwera pocztowego po określonym czasie, co pomaga zarządzać przestrzenią dyskową przy jednoczesnym zachowaniu pełnego Archiwum.

## ☁️ Rejestracja aplikacji Azure dla pobierania wiadomości e-mail {#azure-app-registration-for-email-retrieval}

### 🛠️ Wymagania wstępne {#prerequisites}

- Dostęp administracyjny do Microsoft Entra ID (Azure AD)
- Lokalne dzierżawienie (tenant) Microsoft 365 z licencjami Exchange Online

### 🚀 Utwórz rejestrację aplikacji {#create-app-registration}

1. Przejdź do [Microsoft Entra Admin Center](https://entra.microsoft.com)
2. Zaloguj się przy użyciu swojego konta administratora
3. W lewym panelu nawigacyjnym wybierz **App registrations**
4. Kliknij **+ New registration** na górze strony App registrations
5. Wypełnij następujące szczegóły:
   - **Name**: Wprowadź opisową nazwę (np. "Mail Archiver M365 Provider")
   - **Supported account types**: Wybierz **Accounts in this organizational directory only** (Single tenant)
     - Jest to wymagane dla przepływu poświadczeń klienta używanego przez Mail Archiver
   - **Redirect URI**: Zostaw to pole puste (nie jest wymagane dla przepływu poświadczeń klienta)
6. Kliknij **Register**

**Ważne**: Zanotuj następujące wartości ze strony **Overview**:
- **Application (client) ID** - Będziesz potrzebować tego jako `ClientId` w Mail Archiver
- **Directory (tenant) ID** - Będziesz potrzebować tego jako `TenantId` w Mail Archiver

### 🔐 Ustaw wymagane uprawnienia API {#set-required-api-permissions}

1. Przejdź do **API permissions** w lewym menu
2. Kliknij **+ Add a permission**
3. Wybierz **Microsoft Graph**
4. Wybierz **Application permissions** (wymagane dla przepływu poświadczeń klienta Mail Archiver)
5. Dodaj następujące uprawnienia:
   - **Mail.Read** - Odczyt wiadomości we wszystkich skrzynkach pocztowych
   - **Mail.ReadWrite** - Odczyt i zapis wiadomości we wszystkich skrzynkach pocztowych (również dla funkcji przywracanie oraz usuwania)
   - **User.Read.All** - Odczyt pełnych profili wszystkich użytkowników (wymagane do importu skrzynek pocztowych dzierżawy Microsoft 365; zapewnia również `assignedPlans` do filtrowania licencji Exchange)

6. Kliknij **Add permissions**
7. **KRYTYCZNE**: Kliknij **Grant admin consent for [Your Organization]**
8. Potwierdź, klikając **Yes**

**Uwaga**: Uprawnienia aplikacji są wymagane, ponieważ Mail Archiver używa przepływu poświadczeń klienta do uzyskiwania dostępu do skrzynek pocztowych bez interakcji użytkownika.

**Uwaga dotycząca zakresu skrzynki pocztowej**: ponieważ przechowywany Client Secret jest wspólny dla całej dzierżawy, skrzynka pocztowa, którą czyta konto M365, nie może być dowolnie zmieniana dla każdego użytkownika. Tylko administrator może zmienić `EmailAddress` konta M365, które posiada przechowywany sekret, lub utworzyć nowe konto poprzez skopiowanie tego sekretu (`CopyCredentialsFromAccountId`). Samodzielny użytkownik zachowuje tę skrzynkę pocztową, którą mu przypisano.

### 🔑 Wygeneruj Client Secret {#generate-client-secret}

1. Przejdź do **Certificates & secrets** w lewym menu
2. W sekcji **Client secrets** kliknij **+ New client secret**
3. Podaj opis (np. "Mail Archiver Secret")
4. Wybierz okres wygaśnięcia
5. Kliknij **Add**
6. **Ważne**: Natychmiast skopiuj **Value** i przechowaj je w bezpiecznym miejscu. Ten sekret nie zostanie wyświetlony ponownie.

## 📧 Skonfiguruj Konto M365 w Mail Archiver {#configure-mail-archiver-m365-account}

Po zakończeniu rejestracji aplikacji należy skonfigurować konto pocztowe M365 w Mail Archiver, używając następujących wartości:

### 📋 Wymagane wartości z rejestracji aplikacji: {#required-values-from-app-registration}

1. **Client ID**: Skopiuj **Application (client) ID** ze strony **Overview** rejestracji aplikacji
2. **Client Secret**: Skopiuj **Value**, które zapisałeś podczas tworzenia Client Secret
3. **Tenant ID**: Skopiuj **Directory (tenant) ID** ze strony **Overview** rejestracji aplikacji

### 🚀 Tworzenie Konta M365 w Mail Archiver: {#creating-m365-account-in-mail-archiver}

1. Zaloguj się do swojej aplikacji Mail Archiver
2. Przejdź do **Mail Accounts** > **Create**
3. Wypełnij następujące pola:
   - **Name**: Opisowa nazwa konta (np. "Sales Team M365")
   - **Email Address**: Docelowy adres Skrzynka pocztowa do archiwizacji
   - **Provider**: Wybierz **M365**
   - **Client ID**: Wprowadź Application (client) ID z rejestracji aplikacji
   - **Client Secret**: Wprowadź zapisaną wartość Client Secret
   - **Tenant ID**: Wprowadź Directory (tenant) ID z rejestracji aplikacji

4. Kliknij **Create**

### ⚠️ Ważne uwagi: {#important-notes}

- Pole **Email Address** musi zawierać faktyczną Skrzynka pocztowa, którą chcesz archiwizować podczas tworzenia pojedynczego konta M365.
- Rejestracja aplikacji musi posiadać uprawnienia do uzyskania dostępu do określonej Skrzynka pocztowa.
- Aby utworzyć konta dla wszystkich lub wybranych skrzynek pocztowych w dzierżawie jednocześnie, skorzystaj z przewodnika [Microsoft 365 Tenant Mailbox Import](M365TenantImport.md).


## 🗑️ Konfiguracja polityki przechowywania {#retention-policy-setup}

Aplikacja Mail Archiver zapewnia funkcjonalność polityki przechowywania, która automatycznie usuwa wiadomości e-mail z serwera IMAP po tym, jak zostały one pomyślnie zarchiwizowane, co pomaga zarządzać przestrzenią dyskową na serwerze IMAP przy jednoczesnym zachowaniu pełnego Archiwum.

### 🛠️ Skonfiguruj politykę przechowywania {#configure-retention-policy}

1. Przejdź do **Mail Accounts** w aplikacji Mail Archiver
2. Utwórz nowe konto M365 lub edytuj istniejące
3. W formularzu konfiguracji konta zlokalizuj pole **Delete After Days**
4. Wprowadź liczbę dni, po których zarchiwizowane wiadomości e-mail powinny zostać usunięte z serwera:
   - Na przykład wpisz `30`, aby usunąć wiadomości po 30 dniach
   - Zostaw puste, aby wyłączyć automatyczne usuwanie
5. Zapisz konfigurację konta


## ℹ️ Informacje dotyczące zmigrowanych skrzynek pocztowych {#ℹ-information-regarding-migrated-mailboxes}

### 📁 Foldery niewidoczne po migracji {#folders-not-visible-after-migration}

Jeśli zmigrowałeś swoją Skrzynka pocztowa od innego dostawcy poczty do Microsoft 365, niektóre foldery mogą nie pojawiać się na liście folderów.

#### 🔍 Tło {#background}

Mail Archiver pobiera informacje o folderach ze skrzynek pocztowych M365 za pomocą Microsoft Graph API. Aplikacja poprawnie żąda wszystkich dostępnych folderów (w tym ukrytych folderów) i przechodzi przez pełną hierarchię folderów.

Jednak Microsoft Graph API zwraca tylko foldery, których `PR_CONTAINER_CLASS` jest ustawione na `IPF.Note`. Podczas migracji skrzynek pocztowych z innych systemów pocztowych, folderom może zostać przypisana inna klasa kontenera, taka jak `IPF.Imap`. Foldery te nie są udostępniane poprzez punkty końcowe listowania folderów w Graph API.

To zachowanie dotyczy wszystkich aplikacji używających tego API do pobierania folderów.

#### 🔧 Opcje obejścia problemu {#workaround-options}

**Opcja 1: Użyj narzędzia MFCMAPI (Zalecane)**

1. Pobierz [MFCMAPI](https://github.com/Microsoft/mfcmapi/) z oficjalnego repozytorium Microsoft
2. Uruchom MFCMAPI i połącz się ze swoją Skrzynka pocztowa
3. Przejdź do każdego brakującego folderu
4. Zmień właściwość `PR_CONTAINER_CLASS` z `IPF.Imap` na `IPF.Note`
5. Uruchom ponownie Outlook i przeładuj foldery w Mail Archiver

**Opcja 2: Ponowne utworzenie folderów w Outlook**

1. Utwórz nowe foldery bezpośrednio w Outlook (będą one miały poprawną klasę `IPF.Note`)
2. Przenieś wszystkie wiadomości e-mail ze zmigrowanych folderów do nowych folderów
3. Usuń stare zmigrowane foldery, jeśli chcesz

**Opcja 3: Skrypt PowerShell (Dla masowych zmian)**

W przypadku skrzynek pocztowych z wieloma zmigrowanymi folderami możesz użyć PowerShell z modułem Exchange Online, aby zmienić klasę kontenera dla wielu folderów jednocześnie. Skontaktuj się z administratorem Exchange, aby uzyskać pomoc w tym podejściu.


---

**Uwaga**: Niniejszy przewodnik jest aktualny na rok 2025. Microsoft regularnie aktualizuje swoje usługi, więc niektóre elementy interfejsu użytkownika mogą się różnić. Zawsze sprawdzaj najnowszą dokumentację Microsoft, aby uzyskać najbardziej aktualne informacje.
