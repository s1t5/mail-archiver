# 🔄 Synchronizacja poczty (Szybka vs. Pełna synchronizacja) {#mail-synchronization-quick-vs-full-sync}

[← Powrót do Indeksu Dokumentacji](index.md)

## 📋 Przegląd {#overview}

Mail Archiver automatycznie synchronizuje każdą włączoną Skrzynkę pocztową w tle za pomocą `MailSyncBackgroundService`. Usługa uruchamia krótką pętlę odpytywania (co 60 s), ustala, które Konta są gotowe do synchronizacji, i synchronizuje je — do `MailSync:MaxConcurrentSyncs` Kont równolegle w ramach jednego cyklu — przed ponownym zaplanowaniem każdego Konta zgodnie z jego własnym interwałem synchronizacji. Interwały można skonfigurować globalnie za pomocą `appsettings.json` i nadpisać dla każdego Konta na stronie Tworzenia/Edycji.

Istnieją dwa odrębne tryby synchronizacji:

| Tryb | Wyzwalany przez | Zakres |
|------|--------------|-------|
| **Szybka synchronizacja** (przyrostowa) | Każdy cykl synchronizacji (interwał na konto) | Tylko nowe/zmienione wiadomości od ostatniej udanej synchronizacji |
| **Pełna synchronizacja** (ponowna synchronizacja) | Nowe Konto, przycisk ręczny, `AlwaysForceFullSync` lub interwał Pełnej synchronizacji na konto / globalny | Każda wiadomość w każdym Folderze, który nie został wykluczony |

Oba tryby można bezpiecznie uruchamiać wielokrotnie – Mail Archiver wykrywa duplikaty i pomija wiadomości, które są już w Archiwum. Wiadomość e-mail jest liczona jako duplikat, gdy `MessageId` znajduje się już w Archiwum, a temat i data wysłania zgadzają się w ramach jednego dnia; jeśli którakolwiek z dat jest nieznana, porównywany jest tylko temat. Synchronizacja M365 oraz import EML/MBOX dodatkowo traktują wiadomość jako duplikat, gdy nadawca, odbiorcy, temat i czas wysłania zgadzają się w ciągu dwóch sekund, ale tylko wtedy, gdy przychodząca wiadomość lub skopiowana wiadomość w Archiwum nie posiada użytecznego `MessageId`. Dwie prawdziwe, ale różne `MessageId` są zawsze dwiema różnymi wiadomościami; odcisk palca (fingerprint) nie łączy ich już ze sobą.

Jednodniowe okno czasowe jest zamierzone, ponieważ starsze wiersze mogą być przechowywane z przesunięciem strefy czasowej. Kosztem tego jest sytuacja, w której nadawca używający `MessageId` dla niezmienionego tematu **częściej niż raz dziennie** (np. przypomnienie co kilka godzin) może zostać błędnie uznany za duplikat: późniejsza wiadomość jest wtedy pomijana podczas archiwizacji i, jeśli włączona jest opcja usuwania po archiwizacji, usuwana z serwera bez bycia kiedykolwiek zarchiwizowaną. Wiadomości wysłane w odstępie pełnego dnia lub większym są zawsze archiwizowane oddzielnie.

## 🔁 Cykl synchronizacji w pigułce {#the-sync-cycle-at-a-glance}

```mermaid
%%{init: {"flowchart": {"rankSpacing": 22, "nodeSpacing": 30, "padding": 6}}}%%
flowchart TD
    A[Background tick picks the most<br/>overdue accounts, up to MaxConcurrentSyncs] --> B{LastSync is<br/>the Unix epoch?}
    B -->|Yes| C[Full Sync<br/>every message]
    B -->|No| D[Quick Sync<br/>LastSync minus 12 h]
    C --> E[Walk the folders]
    D --> E
    E -->|missing| F[Missing folder<br/>does not hold LastSync back]
    E -->|fails| G[Failed folder<br/>holds LastSync back]
    E -->|readable| H[Archive new messages,<br/>skip duplicates,<br/>advance the checkpoint]
    F --> I{Any failed message<br/>or failed folder?}
    G --> I
    H --> I
    I -->|Yes| J[LastSync stays put<br/>next cycle re-reads the window]
    I -->|No| K[LastSync = now<br/>checkpoints dropped]
    J --> L[Retention passes]
    K --> L
```

Ostateczna decyzja jest tą, która ma znaczenie. `LastSync` postępuje tylko wtedy, gdy przebieg
zakończył się bez błędnych wiadomości **i** bez błędnych folderów. Dlatego też
skrzynka pocztowa z pojedynczym nieczytelnym folderem stale ponownie odczytuje to samo okno
zamiast po cichu przejść dalej — i dlatego przebieg, który kończy się przedwcześnie (timeout, cancel, rate
limit), skutkuje ponownym odczytem, a nie utratą poczty.

---

## ⚡ Szybka Synchronizacja (Synchronizacja przyrostowa) {#quick-sync-incremental-sync}

Szybka synchronizacja to normalny tryb pracy, który uruchamia się automatycznie w skonfigurowanym interwale. Globalna wartość domyślna to `MailSync:IntervalMinutes` minut (domyślnie 15); każde Konto może nadpisać tę wartość własną wartością `SyncIntervalMinutes` ustawioną na stronie Tworzenia/Edycji (zostaw puste, aby użyć globalnej wartości domyślnej).

### Jak to działa {#how-it-works}

1. Dla każdego włączonego Konta (z wyłączeniem kont dostawców `IMPORT`), usługa odczytuje znacznik czasu `LastSync` Konta.
2. Filtr daty jest budowany na podstawie `LastSync`:
   - **IMAP**: `SearchQuery.DeliveredAfter(LastSync − 12 hours)`
   - **M365 (Graph)**: `receivedDateTime ge (LastSync − 12 hours)`
3. 12-godzinne nachodzenie na siebie okresów jest zamierzone. Pozwala to na przechwycenie wiadomości, które zostały dostarczone przez dostawcę po rozpoczęciu poprzedniej synchronizacji, ale posiadają nieco starszy znacznik czasu serwera, oraz toleruje niewielkie przesunięcia zegara między serwerem pocztowym a hostem Mail Archiver. Duplikaty są usuwane przez sprawdzanie duplikatów, więc nachodzenie na siebie okresów nigdy nie tworzy podwójnych wpisów.
4. Dla każdego nieobjętego wyłączeniem Folderu, przefiltrowana lista wiadomości jest pobierana partiami i archiwizowana. Istniejące wiadomości są pomijane.
5. Po **pomyślnym zakończeniu** (brak nieudanych wiadomości, brak Folderów, które zawiodły jako całość, brak przekroczenia limitu prędkości), `LastSync` zostaje ustawione na `DateTime.UtcNow` i kolejny cykl rozpoczyna się od tego punktu.
6. Jeśli **jakakolwiek wiadomość nie została** przetworzona lub **jakikolwiek Folder nie mógł zostać zsynchronizowany w ogóle** (patrz [Foldery, które zawiodły jako całość](#-folders-that-fail-as-a-whole)), `LastSync` **nie** zostaje zaktualizowane, więc kolejny cykl ponownie próbuje przetworzyć to samo okno czasowe.
7. Jeśli Konto zostanie objęte **limitem prędkości** (patrz [Obsługa limitu prędkości](RateLimitHandling.md)), `LastSync` również pozostaje bez zmian, a Synchronizacja wznawia się od punktu kontrolnego dla danego Folderu po zresetowaniu dziennej kwoty.

### Kiedy to zobaczysz {#when-you-see-it}

- Automatycznie, co kilka minut, dla wszystkich włączonych Kont.
- Po zakończeniu początkowej synchronizacji nowego Konta (pierwszy cykl to Pełna Synchronizacja, patrz poniżej).
- Nie wymaga żadnej akcji użytkownika.

## 🗄️ Pełna Synchronizacja (Resync) {#full-sync-resync}

Pełna Synchronizacja ignoruje filtr daty i pobiera **każdą** wiadomość z każdego nieobjętego wykluczeniem folderu z serwera, niezależnie od jej wieku.

### Co wyzwala Pełną Synchronizację {#what-triggers-a-full-sync}

Pełna Synchronizacja jest wyzwalana zawsze, gdy `LastSync` konta zostanie ustawione na epokę Unix (`1970-01-01T00:00:00Z`). Dzieje się to w czterech sytuacjach:

1. **Nowe konto** – Każde nowo utworzone konto IMAP lub M365 zaczyna od `LastSync = 1970-01-01`. Pierwszy zaplanowany cykl synchronizacji dla tego konta jest zatem automatycznie Pełną Synchronizacją, która wykonuje początkowy import do Archiwum.
2. **Ręczny przycisk „Full Resync”** – Na stronie *Account Details* przycisk **Full Resync** (`MailAccounts/Resync`) resetuje `LastSync` do epoki i rozpoczyna synchronizację natychmiast w procesie bieżącego żądania.
3. **`MailSync:AlwaysForceFullSync = true`** – Gdy ta flaga konfiguracji jest włączona, usługa działająca w tle resetuje `LastSync` do epoki dla **każdego włączonego konta na początku każdego cyklu synchronizacji**. W efekcie każdy cykl staje się Pełną Synchronizacją. Jest to przeznaczone wyłącznie do rozwiązywania problemów i powinno zostać wyłączone po usunięciu usterki, ponieważ drastycznie zwiększa obciążenie serwera pocztowego oraz instancji Mail Archiver.
4. **Interwał Pełnej Synchronizacji na konto lub globalny** – Gdy dla konta ustawiono `FullSyncIntervalHours` (strona Create/Edit), lub gdy globalny domyślny `MailSync:FullSyncIntervalHours` jest skonfigurowany w `appsettings.json`, usługa działająca w tle automatycznie wyzwala Pełną Synchronizację po upływie tego interwału od ostatniej pełnej synchronizacji konta (`LastFullSync`). Wartość na konto ma pierwszeństwo; gdy żadna nie jest ustawiona, nie działa automatyczna pełna synchronizacja i pozostaje jedynie ręczny przycisk resync (oraz `AlwaysForceFullSync` powyżej). Po zakończeniu pełnej synchronizacji `LastFullSync` jest aktualizowane do `DateTime.UtcNow`, tak aby kolejna pełna synchronizacja była planowana od tego punktu.

### Zachowanie podczas Pełnej Synchronizacji {#behavior-during-a-full-sync}

- Nie jest stosowany filtr `DeliveredAfter` / `receivedDateTime ge …`. Serwer jest proszony o zwrócenie wszystkich wiadomości w folderze.
- Jeśli serwer zwróci mniej wyników, niż faktycznie zawiera folder (niektóre serwery IMAP ograniczają liczbę wyników `SEARCH`), Mail Archiver wykrywa rozbieżność i przechodzi do pobierania wszystkich `UniqueId` według numeru sekwencyjnego, aby żadna wiadomość nie została po cichu pominięta.
- Wiadomości, które znajdują się już w Archiwum, są wykrywane jako duplikaty i pomijane – istniejąca skopiowana wersja w Archiwum **nie** jest nadpisywana. Jeśli duplikat zostanie znaleziony w innej nazwie folderu niż wcześniej, przechowywane pole `FolderName` jest aktualizowane, aby odzwierciedlać bieżącą lokalizację.
- Dla bardzo dużych skrzynek pocztowych Pełna Synchronizacja może trwać kilka godzin, a nawet dni. Gdy włączone jest śledzenie przepustowości, synchronizacja zatrzymuje się w sposób kontrolowany po osiągnięciu dziennego limitu i wznawia się od punktów kontrolnych dla każdego folderu następnego dnia (patrz [Rate Limit Handling](RateLimitHandling.md)).
- `LastSync` jest aktualizowane do `DateTime.UtcNow` dopiero po zakończeniu Pełnej Synchronizacji bez błędnych wiadomości i bez błędnych folderów, dokładnie tak samo jak w przypadku Szybkiej Synchronizacji.

### Kiedy używać ręcznej Pełnej Synchronizacji {#when-to-use-a-manual-full-sync}

Użyj przycisku **Full Resync**, gdy:

- Zmieniłeś listę **wykluczonych folderów** konta i chcesz potwierdzić, że Archiwum odpowiada bieżącemu wyborowi.
- Podejrzewasz, że w Archiwum brakuje wiadomości (np. po migracji serwera, awarii dostawcy lub incydencie związanym z przesunięciem czasu).
- Przeniosłeś Skrzynkę pocztową na inny backend i chcesz zweryfikować kompletność danych.
- Chcesz ponownie wykryć wiadomości, które zostały przeniesione między folderami na serwerze.
- Foldery, które wcześniej były niewidoczne dla Mail Archiver, stały się ponownie widoczne — np. foldery Outlook.com utworzone za pomocą zewnętrznych klientów, które były filtrowane z listy folderów IMAP, dopóki nie zostały zmienione nazwy za pomocą interfejsu webowego (patrz [Personal Microsoft Account Setup → Troubleshooting](MSA_Outlook_Setup.md#-troubleshooting)). Pełna Synchronizacja jest wymagana, ponieważ Szybka Synchronizacja nie uzupełni starszych wiadomości w tych folderach.

**Nie** używaj Pełnej Synchronizacji:

- Jako rutynowej operacji – obciąża ona niepotrzebnie dostawcę i Twoją instancję Mail Archiver.
- Aby „odświeżyć” treść wiadomości lub metadane – duplikaty są pomijane, więc istniejące skopiowane wersje w Archiwum nie są aktualizowane przez Pełną Synchronizację. Aby zastąpić wiadomość w Archiwum, musisz najpierw usunąć ją z Archiwum, a następnie uruchomić synchronizację (Szybką lub Pełną).
- Na stałe poprzez `AlwaysForceFullSync=true` – nie włączaj tego na środowisku produkcyjnym. Jest to przełącznik diagnostyczny, a nie tryb pracy.

## 🆚 Szybka Synchronizacja vs. Pełna Synchronizacja w pigułce {#quick-sync-vs-full-sync-at-a-glance}

| Aspekt | Szybka Synchronizacja | Pełna Synchronizacja |
|--------|-----------|-----------|
| Filtr daty | od `LastSync − 12 h` do teraz | Brak (wszystkie wiadomości) |
| Typowy wolumen | Kilka nowych wiadomości | Cała Skrzynka pocztowa |
| Czas trwania | Sekundy do minut | Minuty do dni (zależnie od rozmiaru Skrzynki pocztowej i limitów dostawcy) |
| Wpływ na przepustowość | Niski | Wysoki |
| `LastSync` aktualizowane po sukcesie | Tak | Tak |
| `LastSync` aktualizowane po błędzie / limicie prędkości | Nie (ponowienie w następnym cyklu) | Nie (wznowienie od punktu kontrolnego) |
| Obsługa duplikatów | Pomiń wiadomości znajdujące się już w Archiwum | Pomiń wiadomości znajdujące się już w Archiwum |
| Wyzwalane przez | Harmonogram (interwał na każde Konto) | Nowe Konto, przycisk ręczny, `AlwaysForceFullSync` lub interwał Pełnej Synchronizacji |
| Zalecane dla | Codziennej pracy | Początkowy import i okazjonalna weryfikacja |

## ⚙️ Konfiguracja {#configuration}

Zachowanie synchronizacji jest kontrolowane przez sekcję `MailSync` `appsettings.json` (lub zmienne środowiskowe `MailSync__*` w Docker). Pełną listę parametrów można znaleźć w [Setup.md](Setup.md).

| Ustawienie | Domyślne | Opis |
|---------|---------|-------------|
| `MailSync:IntervalMinutes` | `15` | Globalna wartość domyślna dla interwału synchronizacji na każde Konto, w minutach. Każde Konto może nadpisać tę wartość na stronie Tworzenia/Edycji (zostaw puste, aby użyć tej wartości domyślnej). |
| `MailSync:FullSyncIntervalHours` | _nieustalone_ | Opcjonalna globalna wartość domyślna dla automatycznych pełnych ponownych synchronizacji, w godzinach. Gdy nie jest ustalona (domyślnie), żadna automatyczna pełna synchronizacja nie jest uruchamiana, chyba że ustawiona zostanie wartość `FullSyncIntervalHours` dla danego Konta. Wartości dla poszczególnych Kont mają pierwszeństwo. |
| `MailSync:TimeoutMinutes` | `0` (brak) | Limit czasu synchronizacji dla danego Konta. Synchronizacja, która trwa zbyt długo, zostaje zatrzymana na kolejnej granicy wiadomości i wznawia się przy kolejnym uruchomieniu. `0` (domyślnie lub każda wartość nie dodatnia) oznacza brak limitu czasu. Zobacz [Wcześniejsze zatrzymanie synchronizacji](#-stopping-a-sync-early). |
| `MailSync:ConnectionTimeoutSeconds` | `300` | Limit czasu połączenia IMAP. |
| `MailSync:CommandTimeoutSeconds` | `600` | Limit czasu polecenia IMAP. |
| `MailSync:AlwaysForceFullSync` | `false` | Gdy `true`, każdy cykl jest Pełną Synchronizacją dla wszystkich Kont. **Tylko do diagnostyki – nie używać w środowisku produkcyjnym.** |
| `MailSync:IgnoreSelfSignedCert` | `false` | Akceptuj samoświadczalne certyfikaty TLS (niezaufany korzeń, niekompletny łańcuch) oraz niezgodności nazw hostów dla połączeń IMAP — np. Proton Bridge, którego certyfikat jest wystawiony dla `127.0.0.1`. Inne problemy z łańcuchem, takie jak wygasłe certyfikaty, są nadal odrzucane. |
| `MailSync:MaxConcurrentSyncs` | `1` | Ile synchronizacji Kont może działać jednocześnie. Wolne miejsca są uzupełniane w miarę ich zwalniania, zobacz [Jak planowane są Konta](#-how-accounts-are-scheduled). `1` utrzymuje synchronizacje sekwencyjnie; zwiększ, aby umożliwić działanie równoległe — pamiętaj o limitach dostawcy i zużyciu lokalnych zasobów. |
| `MailSync:InterAccountDelaySeconds` | `0` | Opcjonalne opóźnienie przesunięcia w sekundach stosowane na końcu każdego zadania synchronizacji Konta. Przydatne, aby uniknąć nagłych skoków obciążenia, gdy `MaxConcurrentSyncs > 1`. `0` wyłącza tę funkcję. |
| `MailSync:MaxIssuesPerKind` | `20` | Ile problemów każdego rodzaju zadanie synchronizacji zapamiętuje dla strony Konta — nieudane Foldery, brakujące Foldery i nieudane wiadomości są budżetowane oddzielnie. Wszystko powyżej tej liczby jest liczone, ale nie przechowywane. `0` wyłącza szczegóły i pozostawia tylko liczniki. |
| `MailSync:GlobalExcludedFolders` | _puste_ | Foldery wykluczone z synchronizacji dla każdego Konta, dodawane do własnej listy danego Konta. Zobacz [Wykluczone Foldery](#-excluded-folders) poniżej. |
| `MailSync:ExcludeSubfolders` | `false` | Czy wpis wykluczenia obejmuje również Foldery znajdujące się poniżej wskazanego, w obu listach. Zobacz [Wykluczone Foldery](#-excluded-folders) poniżej. |

> 💡 Zarówno normalny interwał synchronizacji, jak i interwał pełnej synchronizacji mogą zostać nadpisane dla każdego Konta na stronie **Tworzenie/Edycja Konta pocztowego**. Zostaw pola dla danego Konta puste, aby skorzystać z powyższych globalnych wartości domyślnych. Aby całkowicie usunąć Konto z harmonogramu, wyłącz je (przełącz *Włączone* na wyłączone na stronie Szczegóły Konta).

---

## 🚫 Wykluczone Foldery {#excluded-folders}

Foldery można wykluczyć z synchronizacji w dwóch miejscach, a oba są **sumowalne**: folder jest pomijany, gdy pasuje do **którejkolwiek** z list. Żadna z nich nie może ponownie dołączyć tego, co została wykluczone przez drugą, więc dodanie wpisu gdziekolwiek może jedynie usuwać foldery z synchronizacji.

| Źródło | Zakres | Gdzie |
|--------|-------|-------|
| Lista wykluczeń konta | Jedno konto | strona *Create/Edit Mail Account* |
| `MailSync:GlobalExcludedFolders` | Każde konto instalacji | `appsettings.json` lub `MailSync__GlobalExcludedFolders__<n>` |

Globalna lista jest **domyślnie pusta**, więc instalacja, która nigdy jej nie skonfiguruje, zachowuje się dokładnie tak samo jak wcześniej. Istnieje ona na wypadek, gdyby wiele skrzynek pocztowych było importowanych z tego samego serwera, a alternatywą byłoby utrzymywanie identycznej listy wykluczeń dla każdego pojedynczego konta.

Obie listy używają tych samych reguł dopasowania, więc nie mogą się rozjechać:

1. dokładne dopasowanie do pełnej ścieżki folderu (`INBOX/Drafts`);
2. dokładne dopasowanie do własnej nazwy folderu (`Drafts`), co wyłapuje wpis wpisany jako krótka nazwa, gdy serwer zgłasza ścieżkę z prefiksem;
3. dopasowanie przyrostka ścieżki, które wyłapuje warianty separatorów — `Drafts` pasuje również do `INBOX.Drafts` i `INBOX/Drafts` — oraz nazwy z prefiksem serwera, takie jak `[Provider]/Drafts`;
4. wszystko poniżej folderu wskazanego przez wpis, więc `Archive` obejmuje również `Archive/Team` i `INBOX.Archive.Team`, zawsze gdy `MailSync:ExcludeSubfolders` jest włączone (domyślnie jest wyłączone, co odpowiada zachowaniu sprzed wprowadzenia tej opcji). Ustaw to na `true`, aby wykluczyć drzewo skrzynek pocztowych, podając jego główny folder zamiast każdego folderu w nim zawartego; przy ustawieniu domyślnym wpis pasuje tylko do jednego wskazanego folderu.

Wszystkie porównania nie uwzględniają wielkości liter. Reguła przyrostka pełnej ścieżki kotwiczy się na separatorze ścieżki, więc `Archive` nie obejmuje folderu o nazwie `ArchiveWeek`. Porównanie nazw nie jest kotwiczone w ten sam sposób: krótki wpis pasuje również do każdego folderu, którego własna nazwa **kończy się** tym wpisem, więc `Archive` obejmuje folder o nazwie `OldArchive`. Aby wykluczyć dokładnie jeden folder spośród podobnie nazwanym, należy podać jego pełną ścieżkę.

Reguła 4 kotwiczy się na separatorze w taki sam sposób jak reguła 3, więc obejmuje całe foldery, a nie fragmenty nazw: `Archive` obejmuje `Archive/Team`, podczas gdy folder pocztowy o nazwie `Team Archive Review` pozostaje w synchronizacji. Przodkowie są porównywani tylko po ścieżce, więc niekotwiczone porównanie nazw nie jest przekazywane do dzieci folderu. `.` jest traktowany jako separator wszędzie tam, gdzie się pojawia, co oznacza, że na serwerze używającym `/` jako separatora, folder na najwyższym poziomie o dosłownej nazwie `Archive.ics` jest odczytywany jako znajdujący się pod `Archive`.

**Żadna nazwa folderu nie jest domyślnie wykluczana.** To, które nazwy warto wymienić, zależy całkowicie od serwera i jego języka — drzewo skrzynek pocztowych, które zawiera również foldery kalendarza, kontaktów, zadań i notatek, jest częstym powodem użycia tej funkcji, ale Mail Archiver nie zakłada z góry jej obecności. Więcej informacji w [Setup.md](Setup.md) w przykładzie konfiguracji.

Zmiana którejkolwiek z list nie usuwa niczego, co zostało już zarchiwizowane. Po zmianie uruchom [Full Sync](#-full-sync-resync), jeśli chcesz potwierdzić, że Archiwum jest zgodne z bieżącym wyborem.

Wykluczenie ma zastosowanie wszędzie tam, gdzie przeglądana jest lista folderów, a nie tylko przy archiwizacji: wykluczony folder jest również pomijany podczas etapu usuwania po stronie serwera (patrz niżej), więc wpis chroni folder również na serwerze.

## 🗑️ Usuwanie po stronie serwera podczas synchronizacji {#server-side-deletion-during-sync}

Jeśli Konto ma skonfigurowane `DeleteAfterDays` (> 0), Mail Archiver usuwa wiadomości starsze niż skonfigurowany próg z **serwera pocztowego** po każdej synchronizacji:

- **IMAP**: `SearchQuery.SentBefore(now − DeleteAfterDays)` na Folder, a następnie expunge.
- **M365 (Graph)**: `receivedDateTime lt (now − DeleteAfterDays)` na Folder, a następnie delete.

Zarchiwizowane kopie w Mail Archiver **nie** są tym objęte – jedynie Skrzynka pocztowa po stronie serwera jest czyszczona. Foldery znajdujące się na którejkolwiek z list wykluczeń ([Excluded Folders](#-excluded-folders)) są pomijane podczas tego procesu usuwania i pozostają nienaruszone na serwerze. Aby dowiedzieć się więcej o lokalnym odpowiedniku Przechowywanie, który kontroluje, jak długo przechowywane są zarchiwizowane kopie, sprawdź [Retention Policies](RetentionPolicies.md).

---

## 🛟 Odzyskiwanie wiadomości zgłaszanych przez serwer jako brakujące {#recovering-messages-the-server-reports-as-missing}

Niektóre serwery odrzucają wiadomość podczas standardowego pobierania UID, a mimo to zwracają używalny dokument MIME przy zwykłym pobieraniu `BODY[]`. Zaobserwowano to w starszych wersjach Exchange on-premises, gdzie pobieranie kończy się błędem:

```
MailKit.MessageNotFoundException: The IMAP server did not return the requested message.
```

Bez mechanizmu awaryjnego taka wiadomość jest liczona jako nieudana wiadomość e-mail, a ponieważ `LastSync` nie jest zaawansowane, gdy konto ma błędy, konto ponownie odczytuje te same wiadomości przy każdym uruchomieniu i nigdy nie robi postępów.

**Co robi Mail Archiver:** wykonuje dokładnie jedną dodatkową próbę pobrania dla tego UID, i to tylko w przypadku tego konkretnego błędu. Problemy z uwierzytelnianiem, utrata połączenia, ograniczanie przepustowości (throttling) oraz błędy parsowania nie są objęte tym mechanizmem, a istniejące zachowanie dotyczące ponawiania prób w przypadku błędów przejściowych pozostaje niezmienione. Próba jest tylko do odczytu: żadna wiadomość nie zostaje oznaczona jako przeczytana, żadna flaga nie zostaje zmieniona, nic nie jest przenoszone ani usuwane. Liczy się jako sukces tylko wtedy, gdy surowe dane faktycznie dotarły **i** zostały sparsowane jako wiadomość MIME — każda inna sytuacja pozostaje nieudaną wiadomością e-mail. Odzyskane wiadomości podążają następnie standardową ścieżką archiwizacji, w tym wykrywania duplikatów, dzięki czemu powtórna pełna synchronizacja nie zarchiwizuje ich dwukrotnie.

**Placeholdery błędów dostawcy:** to, co zwraca serwer, często nie jest oryginalną wiadomością, lecz dokumentem wygenerowanym przez dostawcę w jej miejsce, na przykład:

```
Subject: Retrieval using the IMAP4 protocol failed for the following message: 270198
From: Microsoft Exchange Server 2010

The server couldn't retrieve the following message: ...
```

Jest on archiwizowany dokładnie w takiej formie, w jakiej został otrzymany, i nigdy nie jest przepisywany do nadawcy, tematu ani treści cytowanej wewnątrz niego. Mail Archiver nie może odzyskać treści, której sam dostawca odmawia konwersji do formatu MIME; zachowuje on najlepszą reprezentację, jaką serwer jest w stanie udostępnić, wraz z faktem, że otrzymano placeholder. Każdy taki przypadek jest logowany na poziomie `Warning` wraz z informacjami o koncie, folderze, UID i temacie.

**Gdy mechanizm awaryjny zwraca pustą odpowiedź**, wiadomość pozostaje nieudaną wiadomością e-mail dokładnie tak samo jak wcześniej, a próba jest logowana w `Warning` zamiast przejść po cichu — nieodczytana wiadomość nigdy nie może wyglądać na zarchiwizowaną. Gdyby serwer zachowywał się w ten sposób stale, udokumentowanym kolejnym krokiem jest pobieranie `BODY.PEEK[HEADER]` i `BODY.PEEK[TEXT]` oddzielnie i składanie ich w jeden dokument MIME. Jest to zupełnie inne żądanie, podczas gdy obecny mechanizm awaryjny to to samo żądanie odczytywane w inny sposób. Nie zostało to celowo zaimplementowane: kosztowałoby to drugą rundę komunikacji na każdą wiadomość i wymagało zdefiniowania nowego stanu „nagłówek dotarł, tekst nie dotarł”, a żaden dotychczas zaobserwowany serwer tego nie wymagał.

Obie wartości pojawiają się w linii dziennika ukończenia operacji konta:

```
Sync completed for account: Example. New: 0, Failed: 0, Deleted: 0, Recovered: 25, Provider placeholders: 25, Failed folders: 0
```

`Recovered` liczy wiadomości, które uratował mechanizm awaryjny; `Provider placeholders` to podzbiór tych wiadomości, które okazały się dokumentami błędów wygenerowanymi przez dostawcę. `Failed: 0` obok nich stanowi istotę tej funkcji — konto nie jest już zablokowane.

## 📁 Foldery, które zawodzą jako całość {#folders-that-fail-as-a-whole}

Pojedyncza wiadomość może ulec awarii, a folder może zawieść jako jednostka — serwer go wymienia, ale próba otwarcia lub przeszukiwania powoduje błąd. Niektóre serwery ogłaszają foldery poprzez `LIST`/`LSUB`, które następnie odpowiadają `NO ... doesn't exist` na `EXAMINE`.

Są one liczone oddzielnie, jeden na folder:

```
Sync completed for account: Example. New: 120, Failed: 0, Deleted: 0, Recovered: 0, Provider placeholders: 0, Failed folders: 2
```

`Failed folders: 2` oznacza, że dwa foldery nie mogły zostać w ogóle zsynchronizowane. Nie oznacza to, że uległa awarii jakakolwiek konkretna wiadomość — gdy folder nie można otworzyć, nic nie wiadomo o wiadomościach w nim zawartych, więc podanie konkretnej liczby nieudanych wiadomości nie byłoby prawdziwe.

**Dlaczego jest to osobny licznik.** Awaria na poziomie folderu była dawniej rejestrowana jako nieudane *wiadomości*, w liczbie odpowiadającej liczbie przetworzonych wiadomości w tym folderze do tego momentu. Ta liczba była zmyślona i nadpisywała rzeczywistą liczbę nieudanych operacji na wiadomościach w folderze. Jeden niedostępny folder mógł zatem raportować setki nieudanych wiadomości, które w rzeczywistości zostały zarchiwizowane bez zarzutu.

**Wpływ na `LastSync`, bez zmian.** Folder, który zawiódł jako całość, nadal uniemożliwia `LastSync` postęp, dokładnie tak samo, jak działo się to, gdy był liczony jako nieudane wiadomości. Zmieniło się tylko raportowanie, a nie zachowanie: Konto nadal podejmuje próby ponownego przetworzenia tego samego okna w następnym cyklu. Jest to zamierzone działanie — przyrostowa synchronizacja, która pominęłaby folder, którego nigdy nie udało się odczytać, nigdy nie wróciłaby po pocztę znajdującą się w środku.

Oba liczniki są widoczne na poziomie `Information`, a ostrzeżenie, które je wymienia, jest emitowane zawsze, gdy `LastSync` zostaje wstrzymane:

```
Not updating LastSync for account Example: 0 failed emails, 2 folders that could not be synced at all
```

### Foldery, które zniknęły, w przeciwieństwie do uszkodzonych {#folders-that-are-gone-as-opposed-to-broken}

Folder, który serwer wymienia, a następnie odmawia jego otwarcia, nie jest automatycznie błędem. Najczęstszym powodem wcale nie jest awaria: RFC 3501 zabrania serwerowi usuwania nazwy z listy subskrypcji, gdy Skrzynka pocztowa, do której ona należy, została usunięta, więc folder, do którego ktoś kiedyś zasubskrybował się w kliencie IMAP, jest nadal raportowany przez `LSUB` po latach. Wykrywanie folderów stanowi sumę `LIST` i `LSUB`, więc te nazwy trafiają do synchronizacji, a `EXAMINE` odpowiada wtedy `NO ... doesn't exist`.

Jest to odpowiedź, a nie błąd. Nie ma czego ponawiać ani po czego wracać, dlatego jest to liczone oddzielnie i **nie** wstrzymuje `LastSync`:

```
Sync completed for account: Example. New: 120, Failed: 0, ..., Failed folders: 0, Missing folders: 16
```

Potraktowanie tego jako awarii zatrzymałoby Konto na stałe, ponieważ folder, który nie istnieje, nigdy nie zacznie istnieć ponownie. Dokładnie to stało się na Skrzynce pocztowej z 16 nieaktualnymi subskrypcjami: Konto przestało przesuwać `LastSync` i nie mogło samo się odzyskać.

Wszystko inne pozostaje awarią i nadal wstrzymuje Konto — brak uprawnień, zerwane połączenie, ograniczanie przepustowości (throttling), błąd serwera. Te zdarzenia mogą zakończyć się sukcesem przy kolejnym uruchomieniu.

`Missing folders: N` jest warte działania, mimo że jest nieszkodliwe: oznacza to, że Skrzynka pocztowa zawiera subskrypcje do folderów, które już nie istnieją. Ich wyczyszczenie to `UNSUBSCRIBE` na każdą nazwę, wykonywane za pomocą dowolnego klienta IMAP, a synchronizacja celowo tego **nie** robi — Archiwum nie może modyfikować Skrzynki pocztowej, którą czyta.

Tylko IMAP. Microsoft Graph wylicza foldery poprzez API, gdzie usunięty folder po prostu nie jest zwracany, więc taka sytuacja tam nie występuje.

Dotyczy obu dostawców, IMAP i M365 (Graph).

## 🗓️ Jak planowane są konta {#how-accounts-are-scheduled}

W tle co minutę uruchamiane jest odliczanie (tick). Ładuje ono włączone konta, ustala, które z nich powinny zostać przetworzone, i uruchamia tyle z nich, ile jest wolnych slotów synchronizacji: łącznie `MailSync:MaxConcurrentSyncs` z nich.
**Nie** czeka ono na rozpoczęte synchronizacje. Wszystko, co się nie mieści, zostaje pozostawione na następne odliczanie, które podejmuje decyzję od nowa.

Następne uruchomienie każdego konta jest planowane, gdy jego synchronizacja się **zakończy** – od tego momentu plus jego interwał.
Konto, którego synchronizacja trwa dłużej niż jego interwał, jest zatem gotowe do ponownego uruchomienia natychmiast po zakończeniu, ale nigdy nie dwa razy jednocześnie: konto, które już działa, jest pomijane, a nie kolejkowane.

Gdy termin dotyczy większej liczby kont niż dostępnych slotów, **najbardziej opóźnione konto jest przetwarzane jako pierwsze**. W przypadku remisu decyduje identyfikator konta, dzięki czemu zaległości są przetwarzane w sposób powtarzalny.

Zakończona synchronizacja natychmiast wybudza harmonogram, dzięki czemu pętla nie marnuje minuty czasu bezczynności, gdy zwolni się slot: zaległości są przetwarzane jeden po drugim, nawet przy `MaxConcurrentSyncs: 1`, dokładnie tak, jak robiła to stara pętla wsadowa, podczas gdy minuta pozostaje jedynie najdłuższym odstępem między dwoma sprawdzeniami listy kont.

Przy więcej niż jednym slocie warto rozważyć ustawienie `MailSync:TimeoutMinutes`, co domyślnie wynosi `0` (brak limitu czasu). Synchronizacja zajmuje swój slot tak długo, jak długo trwa, więc pojedyncze konto, które na stałe przestaje robić postępy, trwale zmniejsza liczbę slotów dostępnych dla wszystkiego innego. Limit czasu (timeout) kończy takie działanie jako pauzę, która zachowuje punkty kontrolne, a slot staje się ponownie wolny przy następnym odliczaniu.

> ℹ️ Wcześniej odliczanie zbierało wszystkie konta z terminem i czekało na wszystkie z nich, zanim sprawdziło listę ponownie. Jedna duża skrzynka pocztowa wstrzymywała zatem każde inne konto tak długo, jak długo trwała jej synchronizacja: sloty zwalniały się, ale nic nie było ponownie oceniane, dopóki ostatnie konto nie wróciło, więc instalacja z `MaxConcurrentSyncs: 10` i jedną sześciogodzinną skrzynką pocztową w praktyce synchronizowała wszystko w sześciogodzinnym interwale. Konta, które kończą szybko, trzymają się teraz własnego interwału, niezależnie od tego, co innego jest uruchomione.

Podczas wyłączania usługa czeka do 30 sekund na trwające synchronizacje, zamiast przerywać proces w trakcie otwartej sesji IMAP. Nie są one anulowane; aby dowiedzieć się, co przerywa synchronizację, zobacz [Stopping a Sync Early](#-stopping-a-sync-early).

Strona: 🔄 Synchronizacja poczty (Szybka vs. Pełna synchronizacja)

## ⏹️ Wcześniejsze zatrzymanie synchronizacji {#stopping-a-sync-early}

Trwająca synchronizacja zatrzymuje się przed przetworzeniem każdego folderu z dokładnie dwóch powodów: ktoś anuluje zadanie na stronie **Jobs**, lub upływa czas `MailSync:TimeoutMinutes` konta. Oba te zdarzenia są sprawdzane w trzech punktach: przed każdym folderem, przed każdą partią oraz przed każdą pojedynczą wiadomością, dzięki czemu żadne z nich nie musi czekać na zakończenie pracy dużego folderu.

Limit czasu dotyczy **wyłącznie zaplanowanych synchronizacji**. Synchronizacja uruchomiona z interfejsu użytkownika, akcja "Sync now" lub pełna resynchronizacja przebiega bez limitu czasu, więc długa ręczna synchronizacja nigdy nie zostanie przerwana.

Oba przypadki kończą zadanie w inny sposób, a ta różnica ma znaczenie:

| | Status zadania | `LastSync` | Checkpoints | Przebiegi Przechowywanie |
|---|---|---|---|---|
| Anulowano z interfejsu użytkownika | `Failed`, z komunikatem "Job was cancelled" | nie jest przesuwany | zachowane | pominięte |
| Upłynął limit czasu synchronizacji | `Timed Out` | nie jest przesuwany | zachowane | pominięte |

Limit czasu to **pauza, a nie błąd**. Synchronizacja zatrzymuje się w miejscu, w którym była, zachowuje to, co została zarchiwizowana, pozostawia `LastSync` bez zmian i pomija przebiegi Przechowywanie po stronie serwera oraz lokalne, ponieważ ich uruchomienie zaprzeczyłoby celowi ograniczenia czasu pracy. Następne zaplanowane uruchomienie wznawia pracę od punktu kontrolnego (checkpoint).

### Checkpoints {#checkpoints}

Postęp jest rejestrowany dla każdego konta i folderu w `mail_archiver.SyncCheckpoints`: jest to UID ostatniej zarchiwizowanej wiadomości w tym folderze, wraz z wartością UIDVALIDITY folderu w danym momencie. Każda instalacja je zapisuje; dawniej były one powiązane z `BandwidthTracking:Enabled`, co oznaczało, że przerwana synchronizacja mogła zostać wznowiona tylko tam, gdzie akurat włączona była ta niezwiązana funkcja. Checkpointy są usuwane, gdy tylko konto zakończy pracę bez błędów.

Wznowiony folder wykonuje **dokładnie tę samą wyszukiwarkę**, którą wykonałby bez punktu kontrolnego. Tylko identyfikatory UID znajdujące się na poziomie lub poniżej punktu kontrolnego są następnie usuwane z wyniku, dzięki czemu okno wyszukiwania nigdy się nie przesuwa i żadna wiadomość nie może z niego wypaść.

Przesuwanie punktu kontrolnego zostaje wstrzymane, gdy jakakolwiek wiadomość w tym folderze zakończy się błędem. Wiadomości są przetwarzane w rosnącej kolejności UID, więc punkt kontrolny powyżej nieudanego UID poinformowałby następne uruchomienie, że nieudana wiadomość została już zarchiwizowana i nie zostanie ponownie podjęta, a właśnie po to istnieje wstrzymany `LastSync`. Wszystko powyżej błędu jest zatem czytane ponownie przy następnej okazji; wiąże się to z ponownym odczytem, który jest absorbowany przez sprawdzanie duplikatów.

Punkt kontrolny jest ignorowany, a folder jest czytany w całości, gdy nie można udowodnić, że ma on zastosowanie: nie zarejestrowano jeszcze żadnego UID, nie zarejestrowano UIDVALIDITY lub UIDVALIDITY nie pasuje już do folderu. Ten ostatni przypadek oznacza, że serwer zmienił numerację Skrzynka pocztowa, więc zapisany UID wskazuje inną wiadomość. Ponowne czytanie folderu zajmuje czas i jest absorbowane przez sprawdzanie duplikatów; pominięcie go spowodowałoby cichą utratę poczty, dlatego w każdym wątpliwym przypadku folder jest czytany w całości.

Dostawca Graph API nie zapisuje punktów kontrolnych UID, ponieważ Graph API nie posiada odpowiednika UID z protokołu IMAP. Synchronizacja M365, która została przerwana z powodu limitu czasu lub przepustowości, "wznawia się" tylko w tym sensie, że `LastSync` nie jest przesuwany, więc następne uruchomienie ponownie odczytuje całe okno, a sprawdzanie duplikatów absorbuje nakładkę.

> ℹ️ Wcześniej punkt kontrolny przechowywał **nagłówek Date** ostatniej zarchiwizowanej wiadomości i przekazywał go do wyszukiwania folderu, na co serwer odpowiadał za pomocą INTERNALDATE – innego zegara, który w przypadku migracji poczty może różnić się o lata, podczas gdy wiadomości są przetwarzane w kolejności UID, a nie daty. Obie te niezgodności mogły przesunąć okno wyszukiwania poza pocztę, która nigdy nie została zarchiwizowana. Ta sama ścieżka jest stosowana, gdy synchronizacja zostaje wstrzymana z powodu limitu przepustowości, więc to wznawianie również zostaje naprawione dzięki tej zmianie.

### Duże Skrzynka pocztowa i limit czasu {#large-mailboxes-and-the-timeout}

Pierwsza pełna synchronizacja Skrzynka pocztowa z 150 000 wiadomości trwa wiele godzin, a limit czasu krótszy od tego zatrzymałby ją za każdym razem. Synchronizacja wznawia pracę od punktu kontrolnego zamiast zaczynać od nowa, ale Konto nie osiągnie stanu zakończonego i w związku z tym nie przesunie `LastSync`, dopóki jedno uruchomienie nie przejdzie przez całość. Sprawdź wartość dla swoich skrzynek pocztowych i ustaw ją na `0`, jeśli wolisz całkowicie zrezygnować z limitu czasu.

## 👀 Obserwowanie synchronizacji {#observing-the-sync}

### Strona konta odpowiada na pytanie „co zrobiło ostatnie uruchomienie” {#the-account-page-answers-what-did-the-last-run-do}

Każde konto pocztowe posiada kartę **Ostatnie uruchomienie synchronizacji**, która pokazuje ostatnio zakończone zadanie: kiedy się zakończyło, jak długo trwało, ile wiadomości przetworzyło i ile z nich było nowych. Informacja ta przetrwa 24-godzinne Przechowywanie zadań, więc Skrzynka pocztowa, która była nieaktywna przez cały dzień, nadal posiada odpowiedź — tylko restart ją czyści, a karta informuje o tym, zamiast udawać, że Konto jest w porządku.

Gdy coś poszło nie tak, karta wymienia to, grupując i limitując według rodzaju:

- **Foldery, których nie można było odczytać** — folder zawiódł jako całość. Wstrzymuje `LastSync`.
- **Foldery, których nie ma na serwerze** — zgłoszone podczas wykrywania, odrzucone podczas otwierania. Zazwyczaj są to pozostałości po subskrypcjach do usuniętych folderów; nie wstrzymuje `LastSync`. Zobacz [Foldery, które zniknęły](#folders-that-are-gone-as-opposed-to-broken).
- **Wiadomości, których nie można było zarchiwizować** — wraz z folderem, tematem, UID i własnym opisem serwera.

Każda grupa jest ograniczona przez `MailSync:MaxIssuesPerKind` i raportuje elementy, które się nie zmieściły, jako „i N kolejnych”, dzięki czemu zalew jednego rodzaju nie może przykryć pozostałych. Gdy `LastSync` zostało wstrzymane, karta również o tym informuje, w jednym zdaniu, ponieważ jest to pytanie, które faktycznie stawia nieaktualna znacznik czasu.

Lista kont oznacza konta, których ostatnie uruchomienie zgłosiło problemy, obok znacznika czasu. Celowo tylko te: zaznaczenie każdego wiersza byłoby szumem i zaprzeczałoby celowi znacznika.

- **Strona Szczegóły konta**: Pokazuje aktualny znacznik czasu `LastSync` oraz aktywne zadanie synchronizacji (folder, liczba przetworzonych, liczba nowych, liczba nieudanych). Przycisk **Pełna resynchronizacja** znajduje się tutaj.
- **Logi**: Postęp synchronizacji jest logowany na poziomie `Information`. W Docker:
  ```bash
  docker compose logs -f mailarchive-app | grep -i sync
  ```
  Zobacz [Przewodnik po logach Docker Compose](DockerComposeLogs.md) w celu uzyskania wskazówek dotyczących filtrowania logów.
- **Ograniczanie przepustowości**: Gdy synchronizacja zostanie wstrzymana z powodu limitów przepustowości, Konto pokazuje status „Rate-Limited” i wznawia się automatycznie po oknie resetu. Zobacz [Obsługa limitów przepustowości](RateLimitHandling.md).
- **Przekroczenie czasu oczekiwania**: Synchronizacja zatrzymana przez `MailSync:TimeoutMinutes` pokazuje „Timed Out” i wznawia się od punktu kontrolnego przy następnym uruchomieniu. Zobacz [Wcześniejsze zatrzymywanie synchronizacji](#-stopping-a-sync-early).

---
