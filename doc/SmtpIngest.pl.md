# 📬 SMTP Ingest {#smtp-ingest}

[← Powrót do indeksu dokumentacji](index.md)

## 📋 Przegląd {#overview}

SMTP ingest pozwala serwerowi pocztowemu (Postfix, Mailcow, Exchange, ...) **przesyłać**
wiadomości do Mail Archiver za pomocą protokołu SMTP, zamiast wymuszać na Mail Archiver
odpytywanie skrzynek pocztowych przez IMAP. Jest to wbudowany odsłuchiwacz SMTP, który przyjmuje wiadomości, mapuje odbiorców z koperty na konta w Archiwum i archiwizuje wiadomość tą samą ścieżką, której używają Synchronizacja IMAP oraz Microsoft Graph.

Odsłuchiwacz **nigdy nie wysyła poczty**. Nie posiada kolejki wychodzącej ani serwera relay. Wiadomości bez pasującego konta oraz wiadomości, których nie można przetworzyć, są przyjmowane z kodem `250` i odrzucane, dzięki czemu kopia BCC nigdy nie może zostać zwrócona do oryginalnego nadawcy ani spowodować pętli mailowej. Tylko tymczasowa awaria bazy danych skutkuje odpowiedzią `451`, co powoduje, że serwer nadrzędny podejmie próbę ponowienia operacji w późniejszym czasie.

SMTP ingest jest **wyłączony domyślnie**.

## ⚙️ Konfiguracja {#configuration}

Dodaj sekcję do `appsettings.json` lub ustaw zmienne środowiskowe w swoim pliku compose. Punkty końcowe to lista; powtórz klucze `Endpoints__N__...` dla więcej niż jednego gniazda nasłuchującego.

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

| Ustawienie | Domyślne | Znaczenie |
|---------|---------|---------|
| `SmtpIngest__Enabled` | `false` | Włącza nasłuchiwanie. |
| `SmtpIngest__Endpoints__N__Address` | `127.0.0.1` | Interfejs do związania. Użyj `0.0.0.0`, gdy MTA działa w innym kontenerze. |
| `SmtpIngest__Endpoints__N__Port` | `2525` | Port nasłuchiwania. |
| `SmtpIngest__Endpoints__N__ImplicitTls` | `false` | `false` z certyfikatem oferuje **STARTTLS**; `true` oczekuje TLS od pierwszej bajtu (SMTPS). |
| `SmtpIngest__Endpoints__N__CertificatePath` | empty | Ścieżka do certyfikatu PFX/PKCS#12. Bez niego port przesyła tekst jawny. |
| `SmtpIngest__Endpoints__N__CertificatePassword` | empty | Hasło do pliku PFX. |
| `SmtpIngest__MaxMessageSizeMb` | `100` | Największa akceptowana wiadomość. Większe wiadomości są odrzucane podczas transakcji SMTP. |
| `SmtpIngest__DefaultFolder` | `INBOX` | Nazwa Folderu przechowywanego w zarchiwizowanym e-mailu. |
| `SmtpIngest__AcceptUnknownRecipients` | `true` | `true`: zaakceptuj i porzuć nieprzypisanego odbiorcę z `250`. `false`: odrzuć go na etapie RCPT z `550`. |
| `SmtpIngest__RequireAuthentication` | `false` | Wymaga AUTH z poniższymi poświadczeniami. **Wymaga certyfikatu na każdym punkcie końcowym**, zobacz [Authentication needs TLS](#authentication-needs-tls). |
| `SmtpIngest__Username` / `SmtpIngest__Password` | empty | Pojedyncze poświadczenie akceptowane, gdy wymagana jest uwierzytelnianie. |
| `SmtpIngest__DeliveryLogRetentionDays` | `30` | Wiek, po którym wiersze w dzienniku dostarczania są usuwane podczas codziennej konserwacji bazy danych. `0` zachowuje je na zawsze. |

Dla TLS zamontuj certyfikat w kontenerze i wskaż na niego `CertificatePath`, na przykład `SmtpIngest__Endpoints__0__CertificatePath: /app/certs/smtp.pfx`.
Certyfikat jest ładowany raz podczas uruchamiania nasłuchiwania.

## 🧭 Strona administratora {#admin-page}

Administratorzy uzyskują dostęp do strony za pomocą przycisku **SMTP Ingest** na stronie kont (`/SmtpIngest`). Strona wyświetla:

- **Status**: czy nasłuchiwanie jest w toku, skonfigurowane punkty końcowe oraz liczniki dla dostarczonych, zapisanych, duplikatów, nieprzypisanych i nieudanych dostarczeń, a także czas ostatniego odebranego elementu i ostatni błąd nasłuchiwania.
- **Mapowania odbiorców**: reguły opisane poniżej. Dodawaj, edytuj, wyłączaj lub usuwaj je tutaj.
- **Ostatnie dostarczenia**: ostatnie 100 transakcji wraz z nadawcą koperty, odbiorcami, wynikiem, docelowym kontem i szczegółami błędu.

Strona jest tylko do odczytu w odniesieniu do samego nasłuchiwania; jego włączenie lub wyłączenie wymaga zmiany konfiguracji i restartu.

## 🗺️ Mapowanie odbiorców {#recipient-mappings}

Reguła mapowania przypisuje odbiorcę koperty do jednej lub wielu kont Archiwum.
Wzorce nie rozróżniają wielkości liter i są przechowywane w formie znormalizowanej do małych liter.

| Rodzaj | Wzorzec | Co robi |
|------|---------|--------------|
| **Deliver to account** | dokładny adres (`alice@example.org`) lub `@domain` | Archiwizuje do wybranego istniejącego konta. Reguła `@domain` wysyła każdy adres z tej domeny do tego samego konta. |
| **Auto-provision account** | tylko `@domain` | Dla każdego adresu odbiorcy ponownie wykorzystuje konto z tym adresem e-mail lub tworzy nowe (`Provider = IMPORT`) i opcjonalnie nadaje użytkownikowi do niego dostęp. Tylko odbiorca koperty wyzwala tworzenie; zobacz krok rozwiązywania 5 w celu znalezienia kandydatów w nagłówkach. |
| **Route by headers** | dokładny adres | Używa nagłówków wiadomości (`To`, `Cc`, `Bcc`, `Delivered-To`, `X-Original-To`, `X-Envelope-To`, `Envelope-To`, `X-Rcpt-To`) jako kandydatów, ponownie rozwiązuje każdego kandydata i archiwizuje jedną kopię na każde wynikowe konto. Opcjonalne konto zapasowe (fallback) otrzymuje wiadomość, gdy żaden kandydat nie zostanie rozwiązany. |

Kolejność rozwiązywania dla odbiorcy:

1. Reguła dokładnego adresu ma pierwszeństwo przed regułą `@domain`.
2. Wyłączone reguły są ignorowane.
3. Automatyczne tworzenie kont (Auto-provisioning) najpierw sprawdza `lower("EmailAddress")` we wszystkich dostawcach. Istniejące konto (na przykład konto IMAP o tym samym adresie) jest ponownie wykorzystywane, nigdy nie jest duplikowane. Wyszukiwanie i wstawianie są serializowane za pomocą blokady doradczej PostgreSQL, więc dwie jednoczesne dostawy na nowy adres tworzą jedno konto.
4. Wielu odbiorców koperty, którzy zostaną rozwiązani do tego samego konta, podlega procesowi deduplikacji; wiadomość jest archiwizowana raz w tym koncie.
5. Automatyczne tworzenie kont tworzy konta tylko dla odbiorców koperty. Kandydat pobrany z nagłówków wiadomości przez regułę **Route by headers** jest dostarczany przez nadawcę, więc reguła **Auto-provision account** dostarcza wiadomość do pasującego konta, jeśli już istnieje, i nigdy nie tworzy konta dla adresu z nagłówka.


Automatycznie utworzone konta nie posiadają poświadczeń IMAP, są oznaczone jako **Import Only** i są pomijane przez harmonogram oraz ręczne akcje synchronizacji. Ich `LastSync` pozostaje na poziomie epoki Unix. Jeśli reguła ma **Owner**, użytkownik jest powiązany z kontem poprzez `UserMailAccount`; bez właściciela tylko administratorzy mogą widzieć nowe konto, dopóki nie zostanie ono przypisane w zarządzaniu użytkownikami.

## 📬 Mailcow Journaling {#mailcow-journaling}

Mailcow nie posiada wbudowanej funkcji przesyłania do Archiwum, dlatego proces journalingu opiera się na dwóch jego własnych funkcjach: **BCC map** kopiuje każdą wiadomość pod dedykowany adres journalingu, a **transport map** przekierowuje ten adres do nasłuchującego odbiorcy (listener). Domena journalingu nie musi posiadać Skrzynki pocztowej; służy ona jedynie jako cel przekierowania. Poniższy przewodnik odpowiada zweryfikowanej konfiguracji testowej: mailcow na czystym adresie IP bez DNS i bez TLS, domena journalingu `archive.mailcow.local`.

### Target scenario {#target-scenario}

Każda wiadomość instancji mailcow, przychodząca i wychodząca, trafia do własnego, dedykowanego konta w Mail Archiver, bez luk:

- Każda Skrzynka pocztowa domeny objętej journalingiem otrzymuje własne reguły BCC (jedną przychodzącą, jedną wychodzącą) do `localpart@archive.mailcow.local`.
- Reguła Auto-provision na domenie journalingu przekształca każdy odrębny adres journalingu w jego własne konto w Archiwum (`Provider = IMPORT`), dzięki czemu Archiwum odzwierciedla listę skrzynek pocztowych jeden do jednego.
- Kopie są „ślepe” i nasłuchujący odbiorca nigdy nie wysyła poczty, więc żadna kopia nie zostaje odrzucona (bounce) i nie powstaje pętla pocztowa; niedostępność archivera oznacza ponowienie próby w kolejce, a nie utratę danych.
- Wiadomość, która dociera do kilku kont, jest przechowywana raz na konto, a duplikaty w obrębie konta są rozpoznawane po Message-ID.

### Prerequisites {#prerequisites}

- Działający Mailcow.
  `MAILCOW_HOSTNAME` musi być nienumerycznym FQDN, nawet jeśli nie istnieje rekord DNS: postfix odrzuca numeryczny `myhostname` i nie uruchamia się.
- Mail Archiver z `SmtpIngest__Enabled: "true"`, nasłuchujący odbiorca przypisany do `0.0.0.0` i opublikowany port (na przykład `2525:2525`). Następny skok (next hop) musi być dostępny z kontenera postfix: `127.0.0.1` wewnątrz kontenera to sam kontener, więc należy użyć adresu IP hosta.

### 1. Route the journal domain to the listener {#1-route-the-journal-domain-to-the-listener}

Admin UI: System > Configuration > Routing > Transport Maps, jeden wpis na każdą instalację mailcow:

- Destination: `archive.mailcow.local` (dowolna domena testowa, nieużywana przez żadną Skrzynkę pocztową)
- Next Hop: `[mail-archiver-host]:2525` (host i port nasłuchującego odbiorcy, host w nawiasach kwadratowych)

### 2. Copy mail to the journal address {#2-copy-mail-to-the-journal-address}

Admin UI: Email > Configuration > Address Rewriting > BCC Maps. Dla każdej domeny, którą chcesz objąć journalingiem, maksymalnie jedna reguła przychodząca i jedna wychodząca:

- Local Destination: domena w mailcow, np. `your-domain.com`
- BCC Type: Recipient-dependent (poczta przychodząca)
- BCC Destination: `journal@archive.mailcow.local`
- Active: enabled
- Druga reguła z BCC Type Sender-dependent dla poczty wychodzącej

Dla każdej domeny istnieją tylko jedna reguła przychodząca i jedna wychodząca; zamiast dodawać drugą, należy dostosować istniejące reguły. Kopie są „ślepe”, oryginalni odbiorcy ich nie widzą.

### 3. One archive account per mailbox (optional) {#3-one-archive-account-per-mailbox-optional}

Pojedynczy adres journalingu umieszcza całą pocztę journalingu w jednym koncie. Aby objąć journalingiem każdą Skrzynkę pocztową w jej własnym koncie, przypisz każdej Skrzynce pocztowej własną regułę BCC z Local Destination ustawionym na adres Skrzynki pocztowej i BCC Destination ustawionym na `localpart@archive.mailcow.local`. Reguła z konkretnym adresem jako Local Destination jest akceptowana tylko wtedy, gdy ten adres istnieje jako Skrzynka pocztowa lub alias w mailcow. Reguła domeny z kroku 4 pozostaje bez zmian.

### 4. Map the journal domain in the archiver {#4-map-the-journal-domain-in-the-archiver}

Na stronie SMTP Ingest (linkowanej ze strony kont) utwórz regułę dla `@archive.mailcow.local` o typie **Auto-provision account**. Każdy odrębny adres journalingu utworzy wówczas własne konto (`Provider = IMPORT`).

### 5. Verify {#5-verify}

Wyślij wiadomość na adres z danej domeny oraz jedną z niej, a następnie sprawdź dziennik dostarczania na stronie SMTP Ingest oraz na stronie kont dla automatycznie utworzonych kont. Z poziomu stosu mailcow:

```bash
printf 'From: test1@mailcow.test\nTo: test2@mailcow.test\nSubject: test\n\n' \
  | docker exec -i mailcowdockerized-postfix-mailcow-1 sendmail -t
```

Liczniki na stronie SMTP Ingest są przechowywane w pamięci i resetowane po restarcie; sam dziennik dostarczania jest przechowywany w bazie danych i zachowuje się po restarcie.

### Notes {#notes}

- Jeśli archiver jest niedostępny, Postfix przechowuje kopię BCC w kolejce i ponawia próby; normalne dostarczanie nie jest blokowane.
- Nasłuchujący odbiorca odpowiada `250` dla nieprzypisanych lub nieparsowalnych kopii, dzięki czemu kopia journalingu nie może zostać zwrócona do oryginalnego nadawcy.
- W celu szyfrowania użyj punktu końcowego STARTTLS z certyfikatem i ustaw `smtp_tls_security_level = encrypt` dla następnego skoku, lub zachowaj port za firewallem. Punkt końcowy implicit TLS wymaga trybu wrapper i nie jest obsługiwany przez zwykły wpis transport.

## 📦 Co jest przechowywane {#what-gets-stored}

- Każde docelowe Konto otrzymuje własny wiersz `ArchivedEmail` z tym samym
  Message-ID, skonfigurowany domyślny Folder i standardowe obsługiwanie duplikatów.
  Wiadomość, która dociera do dwóch kont, jest przechowywana dwukrotnie, raz dla każdego konta.
- Wykrywanie duplikatów odbywa się na poziomie konta. Jeśli Konto jest również synchronizowane przez IMAP i
  kopia w Archiwum już istnieje, kolejna Synchronizacja IMAP rozpoznaje Message-ID
  i pomija wiadomość.
- Gdy włączone jest **Original Message Storage**, dokładne bajty SMTP `DATA` są
  przechowywane z `smtp` źródła, więc `X-Raw-Message-Source: smtp` je identyfikuje.
  Załączniki uczestniczą w normalnej Deduplikacja załączników.
- Log dostarczania rejestruje jeden wiersz na docelowe Konto, plus wiersze dla nieprzypisanych
  i nieudanych wiadomości. Przechowywana wiadomość e-mail, której oryginału nie można było zapisać, jest rejestrowana
  jako **Stored** wraz z tekstem szczegółowym. Wiersze starsze niż `DeliveryLogRetentionDays` są usuwane przez
  konserwację bazy danych.

## 🔒 Uwagi dotyczące bezpieczeństwa {#security-notes}

- Powiąż nasłuchiwanie z `127.0.0.1` lub interfejsem wewnętrznym. Nasłuchiwanie nie
  udostępnia zdalnej listy dozwolonych adresów IP, więc sieć wokół niego stanowi kontrolę dostępu.
- Dodaj firewall przed aplikacją jako drugą warstwę: ogranicz port nasłuchiwania
  do adresu MTA lub sieci za pomocą firewalla hosta, polityki sieciowej kontenera
  lub reguły firewalla na ścieżce, aby żaden inny host nie mógł się z nim połączyć.
- Użyj certyfikatu (STARTTLS lub implicit TLS) i włącz
  `RequireAuthentication`, gdy MTA łączy się przez niezaufaną sieć.
  Uwierzytelnianie działa tylko przez TLS, patrz [Authentication needs TLS](#authentication-needs-tls).
- Nasłuchiwanie przyjmuje tylko pocztę. Nigdy nie otwiera połączeń wychodzących i nigdy
  nie wysyła powiadomień, odrzuceń (bounces) ani raportów o statusie dostarczenia.

### Authentication needs TLS {#authentication-needs-tls}

`RequireAuthentication` działa tylko na punkcie końcowym z certyfikatem
(`CertificatePath`). Biblioteka SMTP oferuje `AUTH` tylko w sesjach TLS, nigdy w
połączeniu tekstowym. Jeśli ustawisz `RequireAuthentication` bez certyfikatu, żaden klient nie będzie mógł
się uwierzytelnić, a mimo to każda `MAIL FROM` zostanie odrzucona z błędem `530 authentication required`.
`530` jest błędem trwałym, więc nadrzędne MTA odrzuca kopię dziennika i przesyła ją do nadawcy.
Aplikacja nie ostrzega o tej kombinacji podczas uruchamiania.

Aby używać uwierzytelniania:

- Ustaw `SmtpIngest__Endpoints__N__CertificatePath` (oraz `CertificatePassword`) dla **każdego**
  punktu końcowego. `RequireAuthentication` ma zastosowanie do wszystkich punktów końcowych, w tym tych bez
  certyfikatu.
- Ustaw `SmtpIngest__ImplicitTls` na `true` dla implicit TLS lub pozwól MTA używać STARTTLS
  na punkcie końcowym.
- Skonfiguruj MTA tak, aby używało STARTTLS lub implicit TLS dla tego kolejnego skoku. Połączenie, które
  pozostaje w formie tekstowej, nie może się uwierzytelnić i zostaje odrzucone.

## 🛠️ Rozwiązywanie problemów {#troubleshooting}

- Karta statusu pokazuje **Not listening** oraz ostatni błąd, gdy port jest
  już używany lub certyfikatu nie można załadować. Nasłuchiwanie jest ponawiane co
  30 sekund; popraw konfigurację i uruchom ponownie lub poczekaj na kolejną próbę.
- Wiadomość z wynikiem **Unmapped** dotarła do nasłuchiwania, ale żaden reguł nie pasował.
  Dodaj mapowanie lub wyłącz `AcceptUnknownRecipients`, aby odrzucać nieznanych odbiorców
  w czasie RCPT.
- MTA zgłasza `530 authentication required` dla każdej wiadomości, mimo że jej
  poświadczenia są poprawne: punkt końcowy nie posiada certyfikatu, więc `AUTH` nigdy nie jest oferowane.
  Zobacz [Authentication needs TLS](#authentication-needs-tls).
- Wiersz **Stored** ze szczegółem *Archived, but the original message could not be
  stored* to nowa wiadomość e-mail, której oryginału nie można było zapisać, na przykład dlatego, że
  dysk jest pełny. Sama wiadomość e-mail została zarchiwizowana.
- Wiersz **Failed** zawiera komunikat wyjątku w kolumnie szczegółów.
  Tymczasowa awaria bazy danych zwraca `451` do MTA, które zatrzymuje wiadomość
  w swojej kolejce i ponawia próby.
