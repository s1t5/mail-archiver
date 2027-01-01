# MCP Server (Model Context Protocol) {#mcp-server-model-context-protocol}

Mail Archiver dostarcza opcjonalny **serwer MCP (Model Context Protocol)**, który
udostępnia zarchiwizowane wiadomości agentom AI za pośrednictwem transportu Streamable HTTP.
Odzwierciedla on [REST API](API.md) w trybie tylko do odczytu: te same dane, ten sam model
uprawnień na użytkownika, to samo logowanie dostępu — po prostu spakowane jako narzędzia MCP zamiast punktów końcowych REST, dzięki czemu agent LLM może je bezpośrednio odkrywać i wywoływać.

Celem jest umożliwienie agentowi AI pracy z zarchiwizowaną pocztą **bez konieczności
ujawniania danych uwierzytelniających skrzynki pocztowej lub komunikowania się z dostawcą poczty.**
Zakresowy klucz API na użytkownika to uprawnienie do *korzystania z Archiwum*, a nie dane uwierzytelniające, aby *być skrzynką pocztową* — dziedziczy on jedynie uprawnienia skrzynki pocztowej swojego właściciela, może zostać natychmiast cofnięty bez ingerencji w podstawowe Konto pocztowe, a każde wywołanie trafia do dziennika audytu.

> ⚠️ **Serwer MCP jest domyślnie wyłączony.** Musi zostać jawnie włączony w
> konfiguracji (patrz [Enabling the MCP server](#enabling-the-mcp-server)). Gdy jest
> wyłączony, punkt końcowy `/mcp` zwraca `404 Not Found`.

Serwer MCP jest **z założenia przeznaczony tylko do odczytu** dla Archiwum: udostępnia narzędzia do
wyliczania kont, wyliczania folderów, przeszukiwania wiadomości, odczytywania wiadomości i pobierania
załącznika. Nigdy nie tworzy, nie modyfikuje ani nie usuwa zarchiwizowanych danych. Jedynym
wyjątkiem jest opcjonalne narzędzie zapisu `create_draft`, ograniczone przez
`Mcp:AllowDraftCreation` (domyślnie wyłączone), które przechowuje nowy szkic w
żywym folderze szkiców w skrzynce pocztowej i nigdy niczego nie wysyła.

## Co agent AI może zrobić za pomocą Mail Archiver MCP {#what-an-ai-agent-can-do-with-the-mail-archiver-mcp}

Dzięki jednemu ograniczonemu kluczowi API, agent otrzymuje całe Archiwum jako zestaw
możliwych do odkrycia narzędzi, bez hasła do Skrzynki pocztowej, bez dostępu IMAP lub Graph, bez niestandardowego
kodu integracyjnego. Typowe zadania, od początku do końca:

| Zadanie | Przepływ pracy agenta |
| --- | --- |
| Znajdź cokolwiek | `list_accounts`, a następnie `search_emails` według pełnego tekstu, zakresu dat, Konto, Folder lub kierunku, a następnie `get_email` dla pełnej treści. |
| Odpowiadaj na pytania dotyczące poczty | Wyszukaj, przeczytaj wyniki i podsumuj na podstawie zarchiwizowanego tekstu i treści HTML, z dołączonym nadawcą, odbiorcami i datami. |
| Śledź faktury i przypomnienia | Skanuj w poszukiwaniu faktur, przypomnień i powiadomień o płatnościach, wyodrębniaj daty płatności i kwoty, a następnie przekazuj je do kalendarza lub systemu zadań. |
| Śledź spotkania | Skanuj w poszukiwaniu potwierdzeń spotkań, wyodrębniaj datę i godzinę oraz twórz wpisy w kalendarzu z przypomnieniami. |
| Pracuj z załącznikami | `get_email` wymienia metadane, które zawiera Załącznik, `get_attachment` zwraca bajty jako base64, na przykład aby odczytać fakturę PDF lub zaproszenie w kalendarzu. |
| Informatyka śledcza i kontrole zaufania | `get_email_eml` odbudowuje wiadomość z zarchiwizowanych pól, `get_email_raw` zwraca dokładnie taką samą oryginalną wiadomość, jaka została odebrana, dzięki czemu kontrole DKIM, SPF i ARC faktycznie działają. |
| Przygotuj szkic odpowiedzi | `list_folders` w celu zidentyfikowania Folderu ze szkicami, `get_email` dla oryginału, a następnie `create_draft` przechowuje szkic odpowiedzi w wątku w aktywnej Skrzynce pocztowej do sprawdzenia i wysłania przez człowieka. Nic nie jest wysyłane automatycznie. |
| Audytuj działania agenta | Każde wywołanie jest zapisywane w dzienniku dostępu wraz z nazwą użytkownika właściciela, widocznym na stronie Logs obok aktywności REST i web-UI. |

W skrócie: Archiwum pozostaje jedynym źródłem prawdy, agent czyta je
za pomocą narzędzi zamiast otwierać Skrzynkę pocztową, a jedyną rzeczą, jaką może
zapisać, jest szkic, który człowiek i tak musi wysłać.

## Spis treści {#table-of-contents}

- [Co agent AI może zrobić za pomocą Mail Archiver MCP](#what-an-ai-agent-can-do-with-the-mail-archiver-mcp)
- [Włączanie serwera MCP](#enabling-the-mcp-server)
- [Uwierzytelnianie](#authentication)
- [Transport i punkt końcowy](#transport-and-endpoint)
- [Narzędzia](#tools)
  - [list_accounts](#list_accounts)
  - [list_folders](#list_folders)
  - [search_emails](#search_emails)
  - [get_email](#get_email)
  - [get_attachment](#get_attachment)
  - [get_email_eml](#get_email_eml)
  - [get_email_raw](#get_email_raw)
  - [create_draft](#create_draft)
- [Ograniczanie liczby żądań](#rate-limiting)
- [Logowanie dostępu](#access-logging)
- [Łączenie agenta](#connecting-an-agent)
- [Wskazówki dotyczące bezpieczeństwa przy wystawieniu na świat zewnętrzny](#security-guidance-for-internet-exposure)

## Włączanie serwera MCP {#enabling-the-mcp-server}

Serwer MCP jest konfigurowany w sekcji `Mcp` `appsettings.json` (lub za pomocą odpowiednich zmiennych środowiskowych, np. `Mcp__Enabled=true`):

```json
"Mcp": {
  "Enabled": false,
  "AllowAttachmentDownloads": true,
  "DefaultPageSize": 20,
  "MaxResults": 100,
  "MaxAttachmentBytes": 10000000,
  "AllowMessageDownloads": true,
  "MaxMessageBytes": 10000000,
  "AllowDraftCreation": false,
  "MaxDraftBytes": 10000000,
  "RateLimitPerMinute": 120
}
```

| Ustawienie | Domyślne | Opis |
| --- | --- | --- |
| `Enabled` | `false` | Główny przełącznik. Gdy `false`, punkt końcowy `/mcp` zwraca `404`. |
| `AllowAttachmentDownloads` | `true` | Gdy `false`, `get_attachment` zwraca błąd zamiast bajtów załącznika. Metadane dotyczące załączników są nadal zwracane przez `get_email`. |
| `DefaultPageSize` | `20` | Rozmiar strony używany przez `search_emails`, gdy wywołujący pomija `pageSize`. |
| `MaxResults` | `100` | Górna granica rozmiaru strony `search_emails`; większe wartości są ograniczane. |
| `MaxAttachmentBytes` | `10000000` | Maksymalny rozmiar załącznika (w bajtach), który `get_attachment` zwróci w linii jako base64; większe załączniki są odrzucane. |
| `AllowMessageDownloads` | `true` | Gdy `false`, `get_email_eml` i `get_email_raw` zwracają błąd zamiast wiadomości. Kompletna wiadomość zawiera swoje załączniki, więc **zarówno** ten przełącznik, jak i `AllowAttachmentDownloads` muszą być ustawione na `true`; wyłączenie któregokolwiek z nich dezaktywuje oba narzędzia. |
| `MaxMessageBytes` | `10000000` | Maksymalny rozmiar wiadomości (w bajtach), który `get_email_eml` i `get_email_raw` zwrócą w linii; większe wiadomości są odrzucane. |
| `AllowDraftCreation` | `false` | Główny przełącznik dla narzędzia zapisu `create_draft`. Domyślnie wyłączony: szkice trafiają do aktywnej skrzynki pocztowej, a nie do Archiwum. |
| `MaxDraftBytes` | `10000000` | Górna granica treści akceptowanej przez `create_draft`; większe treści są odrzucane. |
| `RateLimitPerMinute` | `120` | Budżet żądań w oknie stałym na klucz API na minutę (patrz [Rate limiting](#rate-limiting)). |

## Uwierzytelnianie {#authentication}

Serwer MCP uwierzytelnia się przy użyciu **tych samych kluczy API dla każdego użytkownika co REST
API**, przesyłanych jako token bearer:

```
Authorization: Bearer ma_<43 url-safe base64 characters>
```

Klucze API są tworzone i zarządzane w interfejsie webowym w sekcji **API Keys**. Klucz
dziedziczy dokładnie te uprawnienia, które posiada użytkownik będący jego właścicielem (administrator widzi wszystkie
kont; użytkownik z ograniczonym dostępem widzi tylko przypisane mu konta). Klucze mogą być
unieważnione lub wygasnąć niezależnie od powiązanych kont pocztowych. Pełny cykl życia klucza
i model uprawnień znajduje się w [sekcji uwierzytelniania REST API](API.md#authentication) — klucze MCP nie stanowią osobnego magazynu poświadczeń.

Gdy serwer MCP jest wyłączony lub nie przedstawiono poprawnego tokenu bearer,
punkt końcowy zwraca odpowiednio `404` / `401` (nigdy nie następuje przekierowanie do strony logowania).

## Transport i punkt końcowy {#transport-and-endpoint}

Serwer MCP korzysta z transportu **Streamable HTTP** i jest zamontowany w:

```
POST /mcp
```

Działa w trybie **bezstanowym** (jedno żądanie JSON-RPC na jedno żądanie HTTP), co jest zalecanym trybem dla serwerów, które nie wymagają żądań od serwera do klienta, takich jak próbkowanie (sampling) lub wydobywanie (elicitation). Narzędzia są wykrywane za pomocą standardowego żądania MCP `tools/list` i wywoływane za pomocą `tools/call`.

## Narzędzia {#tools}

### list_accounts {#list_accounts}

Wyświetla konta pocztowe, do których dostęp ma aktualny klucz API. Zwraca
`id`, `name`, `emailAddress`, `provider`, `isEnabled` i `lastSync`.

**Parametry:** brak.

**Wynik:** tablica obiektów konto. Użyj zwróconego `id` z `list_folders`
i `search_emails`.

### list_folders {#list_folders}

Wyświetla drzewo folderów pojedynczego konta pocztowego wraz z liczbą wiadomości w każdym folderze.

**Parametry:**

| Nazwa | Typ | Wymagane | Opis |
| --- | --- | --- | --- |
| `accountId` | integer | tak | Identyfikator konta pocztowego (z `list_accounts`). |

**Wynik:** tablica obiektów folderów, z których każdy zawiera `name`, `fullPath`, `totalCount`,
`level` oraz rekurencyjny `children`. Zwraca pustą listę, jeśli konto nie
istnieje lub klucz nie ma do niego uprawnień.

### search_emails {#search_emails}

Przeszukuje zarchiwizowane e-maile za pomocą zapytania pełnotekstowego, zakresu dat, konta, folderu i kierunku.

**Parametry:**

| Nazwa | Typ | Wymagane | Opis |
| --- | --- | --- | --- |
| `q` | string | nie | Zapytanie wyszukiwania pełnotekstowego (temat, treść, od/do). |
| `from` | string (ISO-8601) | nie | Filtr daty/czasu UTC (wysłano w lub po). |
| `to` | string (ISO-8601) | nie | Filtr daty/czasu UTC (wysłano w lub przed). |
| `accountId` | integer | nie | Ogranicz do pojedynczego identyfikatora konta pocztowego. |
| `folder` | string | nie | Ogranicz do pełnej ścieżki pojedynczego folderu (np. `INBOX`). |
| `direction` | string | nie | `incoming` lub `outgoing`. |
| `page` | integer | nie | Numer strony (podstawowa 1, domyślnie `1`). |
| `pageSize` | integer | nie | Rozmiar strony; ograniczony do `[1, MaxResults]`. `0` używa `DefaultPageSize`. |
| `sortBy` | string | nie | `sentdate` (domyślnie), `receiveddate`, `subject`, `from`, `to`. |
| `sortOrder` | string | nie | `asc` lub `desc` (domyślnie `desc`). |

**Wynik:** obiekt stronnicowany z `items` (tablica podsumowań e-maili), `page`,
`pageSize`, `totalItems`, `totalPages`. Każde podsumowanie zawiera `id`, `accountId`,
`subject`, `from`, `to`, `sentDate`, `isOutgoing`, `hasAttachments` oraz
`folderName`. Przekaż zwrócony `id` do `get_email`, aby uzyskać pełną treść i listę załączników.

### get_email {#get_email}

Pobiera pełną zawartość pojedynczej zarchiwizowanej wiadomości e-mail.

**Parametry:**

| Nazwa | Typ | Wymagany | Opis |
| --- | --- | --- | --- |
| `id` | integer | tak | Identyfikator zarchiwizowanej wiadomości e-mail (z `search_emails`). |

**Wynik:** pojedynczy obiekt e-mail ze wszystkimi polami podsumowania plus `cc`, `bcc`,
`receivedDate`, `messageId`, `textBody`, `htmlBody` i `attachments` (tablica
`{ id, fileName, contentType, size }`) oraz `hasRawMessage` (czy
`get_email_raw` może zwrócić oryginał). Zwraca `null`, jeśli wiadomość e-mail nie
istnieje lub klucz nie ma uprawnień dla danego konta.

### get_attachment {#get_attachment}

Pobiera pojedynczy załącznik e-mail jako blob base64.

**Parametry:**

| Nazwa | Typ | Wymagany | Opis |
| --- | --- | --- | --- |
| `id` | integer | tak | Identyfikator zarchiwizowanego e-maila, do którego należy załącznik. |
| `attachmentId` | integer | tak | Identyfikator załącznika (z `attachments` `get_email`). |

**Wynik:** obiekt z `id`, `emailId`, `fileName`, `contentType`, `size`
i `base64Data` (surowe bajty załącznika, zakodowane w base64). Narzędzie zwraca
błąd, gdy `Mcp:AllowAttachmentDownloads=false`, gdy załącznik przekracza
`Mcp:MaxAttachmentBytes` lub gdy klucz nie ma uprawnień do konta
e-mail.

### get_email_eml {#get_email_eml}

Zwraca wiadomość e-mail jako pełną wiadomość RFC 5322 (`.eml`), odbudowaną z pól znajdujących się w Archiwum: zapisanych nagłówków (`Received`, `Authentication-Results`, `X-Spam-*`, …), treści oraz załączników. Działa dla każdej zarchiwizowanej wiadomości e-mail, ale wynik nie jest identyczny bajtowo z tym, co zostało odebrane, więc podpisy DKIM nie zostaną zweryfikowane — w tym celu użyj [`get_email_raw`](#get_email_raw). Odzwierciedla `GET /api/v1/emails/{id}/eml`.

**Parametry:**

| Nazwa | Typ | Wymagane | Opis |
| --- | --- | --- | --- |
| `id` | integer | tak | Identyfikator zarchiwizowanej wiadomości e-mail (z `search_emails`). |

**Wynik:** obiekt z `emailId`, `kind` (`eml`), `source` (`null`), `sha256`, `size`, `encoding` i `content`. `content` to tekst wiadomości, gdy `encoding` jest `utf-8`, a wiadomość jest zakodowana w formacie base64, gdy `encoding` jest `base64` (wiadomości, które nie są poprawne w formacie UTF-8, więc żaden bajt nie zostaje zmieniony). Narzędzie zwraca błąd, gdy `Mcp:AllowMessageDownloads=false`, gdy wiadomość przekracza `Mcp:MaxMessageBytes` lub gdy klucz nie ma uprawnień do Konta wiadomości e-mail.

### get_email_raw {#get_email_raw}

Zwraca oryginalną wiadomość dokładnie w takiej formie, w jakiej została odebrana, do analizy spamu,
kontroli DKIM/SPF/ARC lub informatyki śledczej. Dostępne tylko wtedy, gdy oryginał został zapisany w czasie
archiwizacji (`RawMessages:Enabled`, patrz
[Original Message Storage Settings](Setup.md#-original-message-storage-settings));
`get_email` raportuje to jako `hasRawMessage`. Odzwierciedla
`GET /api/v1/emails/{id}/raw`.

**Parametry:**

| Nazwa | Typ | Wymagane | Opis |
| --- | --- | --- | --- |
| `id` | integer | tak | Identyfikator zarchiwizowanego e-maila (z `search_emails`). |

**Wynik:** ten sam obiekt co `get_email_eml` z `kind` `raw`, `source` ustawionym
tak, jak przechwycono oryginał (`imap`, `graph`, `eml-file` — dokładne kopie —
lub `serialized`, przepisany przez parser z normalizacją zakończeń linii do CRLF)
oraz `sha256` sumą kontrolną zapisaną w czasie archiwizacji. Zwraca te same błędy co
`get_email_eml`, a błąd, gdy dla e-maila nie zapisano oryginału.

Bajty są odczytywane z dowolnego miejsca, w którym zostały zapisane — z bazy danych lub pliku,
w zależności od `RawMessages:Storage` w czasie archiwizacji (patrz
[Storage backend](RawMessages.md#storage-backend)). Przy
`RawMessages:FileSystem:VerifyChecksumOnRead` (domyślnie `true`) plik jest
ponownie hashowany przed zwróceniem; wiadomość, której zawartość nie zgadza się już z
zapisaną sumą kontrolną, jest odrzucana z błędem zamiast zostać zwrócona.

### create_draft {#create_draft}

Tworzy szkic wiadomości w folderze szkiców aktywnej skrzynki pocztowej. Jest to jedyne narzędzie do zapisu. Nigdy nie wysyła poczty: szkic czeka w skrzynce pocztowej, aż człowiek go przejrzy, edytuje i wyśle.

Przepływ pracy dla agenta odpowiadającego na zarchiwizowaną wiadomość:

1. Wywołaj `list_accounts`, aby znaleźć konto.
2. Wywołaj `list_folders` dla tego konta i wybierz folder oznaczony jako szkice (znany folder szkiców, IMAP special-use `\Drafts` lub nazwa taka jak `Drafts` / `Entwürfe`). Nigdy nie wybieraj `INBOX` ani folderu wysłanych.
3. Wywołaj `get_email` dla oryginalnej wiadomości.
4. Skomponuj odpowiedź i wywołaj `create_draft` z wybranym folderem szkiców.

Serwer ponownie waliduje proponowany folder względem listy aktywnych folderów i odrzuca foldery niebędące szkicami wraz z listą kandydatów. W przypadku `originalEmailId` temat domyślnie przyjmuje `Re: <original subject>`, a `In-Reply-To` / `References` wskazują na oryginał. Do szkicu dodawana jest flaga szkicu w IMAP (`AppendAsync` z `MessageFlags.Draft`), a w Microsoft Graph jest on tworzony za pomocą `IsDraft=true`. Folder szkiców nigdy nie jest tworzony automatycznie; jeśli żaden nie istnieje, wywołanie zwraca błąd wraz z listą kandydatów. Szkice utworzone w ten sposób mogą zostać ponownie zsynchronizowane z Archiwum podczas następnej synchronizacji, chyba że folder jest wykluczony.

**Parametry:**

| Nazwa | Typ | Wymagane | Opis |
| --- | --- | --- | --- |
| `accountId` | integer | tak | Id konta pocztowego z `list_accounts`. |
| `draftFolder` | string | tak | Pełna ścieżka folderu szkiców zwrócona przez `list_folders`. |
| `to` | string | tak | Adresy odbiorców, oddzielone przecinkami. |
| `cc` | string | nie | Adresy odbiorców CC, oddzielone przecinkami. |
| `subject` | string | nie | Domyślnie `Re: <original subject>`, gdy podano `originalEmailId`. |
| `body` | string | tak | Treść szkicu, maksymalnie do `Mcp:MaxDraftBytes`. |
| `bodyIsHtml` | boolean | nie | `true`, gdy `body` jest w formacie HTML, domyślnie `false`. |
| `originalEmailId` | integer | nie | Id zarchiwizowanej wiadomości z `get_email`, na którą udzielana jest odpowiedź. |

**Wynik:** `{ success, provider, accountId, draftFolder, messageId, error, candidates }`.
`candidates` wymienia wykryte foldery szkiców, gdy zaproponowany folder został odrzucony lub nie znaleziono żadnego. Sukces jest logowany na stronie **Logs** jako `DraftCreated`. Dostęp jest ograniczony przez `Mcp:AllowDraftCreation` (domyślnie `false`); dostęp do konta jest taki sam jak w przypadku narzędzi do odczytu (zakres na użytkownika). Konta IMPORT oraz załączniki nie są obsługiwane.

## Ograniczanie liczby żądań {#rate-limiting}

Serwer MCP posiada własną politykę ograniczania liczby żądań typu fixed-window (`"Mcp"`), partycjonowaną według niejawnego prefiksu klucza API (pierwsze 11 znaków tokenu `ma_...`), z przejściem na adres IP klienta w przypadku braku tokenu bearer. Budżet jest konfigurowany za pomocą `Mcp:RateLimitPerMinute` (domyślnie `120` na minutę). Po przekroczeniu limitu, punkt końcowy zwraca `429 Too Many Requests` z nagłówkiem `Retry-After`. Jest to niezależne od polityki ograniczania liczby żądań REST API.

## Logowanie dostępu {#access-logging}

Każde wywołanie narzędzia jest rejestrowane przez ten sam `IAccessLogService` co REST API, wraz z nazwą użytkownika właściciela i odpowiadającym typem dostępu (`Search`, `Open`, `Download`). Aktywność MCP jest zatem widoczna na stronie **Logs** obok aktywności REST API i web-UI, co zapewnia jeden wspólny dziennik audytu.

## Łączenie agenta {#connecting-an-agent}

Serwer MCP komunikuje się za pomocą standardowego transportu MCP Streamable HTTP, więc każdy klient MCP obsługujący HTTP może się połączyć. Adres URL to podstawowy adres URL aplikacji plus `/mcp`, np. `http://localhost:5179/mcp`, a klucz API jest przesyłany za pomocą nagłówka `Authorization: Bearer ma_...`.

Dla agentów skonfigurowanych za pomocą standardowego klienta MCP JSON, wpis wygląda następująco:

```json
{
  "mcpServers": {
    "mail-archiver": {
      "url": "https://archive.example.com/mcp",
      "headers": {
        "Authorization": "Bearer ma_<your-api-key>"
      }
    }
  }
}
```

## Wskazówki dotyczące bezpieczeństwa przy wystawianiu na świat zewnętrzny {#security-guidance-for-internet-exposure}

Serwer MCP został zaprojektowany w taki sposób, że przy zastosowaniu ustawień domyślnych oraz poniższych metod utwardzania, zarchiwizowana poczta nie może opuścić systemu bez ważnego klucza API przypisanego do użytkownika, który został jawnie wydany danemu kontu. Poniższe punkty są **obowiązkowe do przeczytania przed wystawieniem `/mcp` na świat zewnętrzny**.

### Obowiązkowe (blokowanie eksploatacji / eksfiltracji danych) {#mandatory-block-exploitation-data-exfiltration}

1. **Tylko HTTPS.** Terminuj TLS na brzegu sieci (reverse proxy). Klucz API typu bearer przesyłany przez zwykły protokół HTTP może zostać przechwycony i użyty ponownie.
2. **Zachowaj `Mcp:Enabled=false`, chyba że faktycznie go używasz.** Gdy funkcja jest wyłączona, `/mcp` zwraca `404` i żaden przebieg kodu nie jest osiągalny; jest to bezpieczne ustawienie domyślne i bezpieczny stan dla wdrożeń, które nie wymagają dostępu agenta AI.
3. **Ograniczanie liczby żądań (rate limiting) jest wymuszane na punkcie końcowym.** Polityka `"Mcp"` (`Mcp:RateLimitPerMinute`, domyślnie `120`) jest stosowana do zmapowanego punktu końcowego `/mcp`. Jest ona partycjonowana według niejawnego prefiksu klucza API (pierwsze 11 znaków tokena `ma_...`) lub adresu IP klienta, gdy nie jest obecny token bearer. **Zmniejsz `RateLimitPerMinute`** przy wystawianiu na świat zewnętrzny (np. `30`–`60`) — wywołania narzędzi MCP są bardziej obciążające niż wywołania REST i punktu końcowego nie należy pozostawiać z wysokim limitem, gdy mogą do niego dotrzeć niezaufani klienci.
4. **Reverse-proxy `X-Forwarded-For` musi być dokładnie zweryfikowane pod kątem zaufania.** Mechanizm ograniczania liczby żądań przełącza się na `RemoteIpAddress`, co w przypadku proxy jest adresem IP proxy, chyba że do `UseForwardedHeaders` przekazywany jest rzeczywisty adres IP klienta. Upewnij się, że Twoje proxy poprawnie ustawia `X-Forwarded-For` i że tylko Twoje proxy może to robić; w przeciwnym razie napastnik może podszyć się pod partycję limitu żądań.
5. **Nie umieszczaj `/mcp` za pamięcią podręczną CDN.** Odpowiedzi MCP to żądania JSON-RPC dla każdego zapytania i nigdy nie mogą być buforowane — buforowanie naruszyłoby protokół i spowodowałoby wyciek wyników jednego użytkownika do drugiego. Oznacz `/mcp` jako niebuforowalne na brzegu sieci (`Cache-Control: no-store`).

### Higiena kluczy API (blokowanie nieautoryzowanego dostępu) {#api-key-hygiene-block-unauthorized-access}

6. **Wydawaj dedykowane, krótkotrwałe klucze dla agentów MCP.** Pojedynczy klucz `ma_...` jest ważny zarówno dla `/api`, jak i `/mcp`; obecnie nie ma zakresu (scope) dla poszczególnych protokołów. W związku z tym:
   - Utwórz **osobny klucz dla każdego agenta** (nie używaj klucza skryptu raportującego dla zewnętrznego agenta LLM).
   - Zawsze ustawiaj krótki czas `ExpiresAt` i rotuj go; cofaj natychmiast po wycofaniu agenta z eksploatacji.
   - Preferuj klucze należące do **użytkownika o ograniczonych uprawnieniach (nie-admina)**, którego jedyne przypisane konta to te, których potrzebuje agent. Klucz administratora daje wgląd we *wszystkie* konta pocztowe; klucz o ograniczonych uprawnieniach ogranicza zasięg ewentualnego naruszenia.
7. **Traktuj klucz API jak hasło.** Jest to poświadczenie typu bearer. Nigdy nie umieszczaj go w kodzie po stronie klienta, nigdy go nie loguj i nigdy nie przesyłaj do repozytorium. Umieść go w bezpiecznym magazynie klienta MCP i rotuj w przypadku podejrzenia kompromitacji.
8. **Audyt na stronie Logs.** Każde wywołanie narzędzia jest rejestrowane w `AccessLogs` (`Search`, `Open`, `Download`) pod użytkownikiem właścicielskim. Okresowo sprawdzaj aktywność MCP pod kątem nieoczekiwanych wzorców (skoki wolumenu, odczyty poza godzinami pracy, masowe pobieranie).

### Model zaufania dla zwracanych danych (blokowanie szkód po stronie odbiorcy) {#trust-model-for-returned-data-block-downstream-harm}

9. **Treści wiadomości e-mail i załączniki to treści niepewne**, dokładnie takie same, jakimi były w momencie trafienia do skrzynki pocztowej. Mogą zawierać złośliwe oprogramowanie, linki phishingowe lub aktywny kod HTML/JavaScript.
   - `get_email` zwraca `htmlBody` w formie **surowej i nieoczyszczonej**. **Nie** renderuj jej dla człowieka bez oczyszczenia (DOMPurify / `HtmlSanitizer` / piaskownica). Renderowanie surowego kodu HTML z archiwum jest wektorem ataku typu stored-XSS.
   - `get_attachment` zwraca surowe bajty wraz z oryginalnym `contentType`. **Nie** otwieraj ani nie wykonuj automatycznie załączników; traktuj pole `contentType` jako niepewne metadane, a nie jako bezpieczną instrukcję.
   - `get_email_eml` i `get_email_raw` zwracają pełną wiadomość wraz z każdym załącznikiem. Te same zasady dotyczą każdej z jej części.
10. **Nie pozwól agentowi na podejmowanie działań zapisu na podstawie treści e-mail bez potwierdzenia.** Złośliwy e-mail może zawierać tekst typu prompt-injection wymierzony w konsumujący go model LLM. Wymuszaj uprawnienia i potwierdzenia w logice samego agenta — prompt systemowy nie stanowi granicy bezpieczeństwa.

### Rekomendacje dotyczące obrony w głąb (Defense-in-depth) {#defense-in-depth-recommendations}

11. **Ogranicz `/mcp` na warstwie sieciowej**, jeśli jest to możliwe (np. zezwalaj tylko na adres IP / zakres VPN hosta agenta w reverse proxy), jako uzupełnienie uwierzytelniania kluczem API. Jest to najskuteczniejsza pojedyncza kontrola przy wystawianiu na świat zewnętrzny.
12. **Obniż `Mcp:AllowAttachmentDownloads` do `false`**, jeśli Twoi agenci nie potrzebują bajtów załączników — eksfiltracja załączników to ścieżka danych o największym wolumenie. Metadane (nazwa pliku, typ zawartości, rozmiar) są nadal zwracane za pomocą `get_email`.
13. **Obniż `Mcp:MaxAttachmentBytes`** do najmniejszej wartości, której Twoi agenci faktycznie potrzebują (domyślnie `10000000` ≈ 10 MB). To ogranicza największą pojedynczą odpowiedź, jaką klucz API może pobrać w jednym żądaniu. To samo dotyczy `Mcp:MaxMessageBytes`, lub ustaw `Mcp:AllowMessageDownloads` na `false`, gdy agenci nie potrzebują pełnych wiadomości.
14. **Obniż `Mcp:MaxResults` i `Mcp:DefaultPageSize`**, aby ograniczyć największy wynik wyszukiwania, jaki klucz API może pobrać w jednym żądaniu (domyślnie `100` / `20`).
15. **Monitoruj `AccessLogs` oraz odrzucenia z powodu limitu żądań** (`429`) w ramach operacyjnych. Nagły skok dla pojedynczego prefiksu klucza jest sygnałem do cofnięcia tego klucza.
