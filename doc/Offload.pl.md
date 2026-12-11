# 📤 Date-Windowed Offload {#date-windowed-offload}

[← Powrót do spisu treści dokumentacji](index.md)

## 📋 Przegląd {#overview}

Offload dopisuje zarchiwizowaną pocztę nowszą niż określony punkt odcięcia do innej skrzynki pocztowej, pozostawiając wszystko starsze w Archiwum. Narzędzie to służy do migracji, w których nowa skrzynka pocztowa ma zawierać tylko najnowszą pocztę, podczas gdy pełna historia pozostaje dostępna poprzez Mail Archiver.

Różni się od [Copy All Emails to Another Mailbox](MailboxMigration.md) na pięć sposobów:

| | Copy All Emails | Offload |
|---|---|---|
| Filtr daty | brak, wszystko lub nic | punkt odcięcia, z opcjonalną górną granicą |
| Powtarzalność | nie, dopisuje wszystko ponownie | tak, pomija to, co docelowa skrzynka już posiada |
| Wykluczenia folderów | nie | tak, konfigurowalne |
| Zmiana nazw folderów | nie | tak, konfigurowalne |
| Podgląd | nie | raport typu dry run dla każdego folderu bez zapisu |

Offload zawsze tylko dopisuje do celu. Nigdy nie usuwa danych z Archiwum i nigdy nie dotyka źródłowej skrzynki pocztowej.

## 🔁 Powtarzanie uruchomienia jest bezpieczne {#repeating-a-run-is-safe}

Przed pierwszym dopisaniem, cała docelowa skrzynka pocztowa jest indeksowana, a każda wiadomość jest sprawdzana pod jej kątem. Powtórzone uruchomienie nie dopisuje więc niczego, co już dotarło, lecz raportuje to jako już obecne. Ma to trzy praktyczne konsekwencje:

- Przerwanego uruchomienia można dokończyć, po prostu uruchamiając je ponownie.
- Zakończone uruchomienie można powtórzyć jako etap weryfikacji. Prawidłowy wynik to brak dopisanych elementów i informacja, że wszystko jest już obecne.
- Wiadomości usunięte w celu pojawiają się przy następnym uruchomieniu, ponieważ nie ma ich już w indeksie.

O tym, czy wiadomość jest już obecna, decydują dwa kryteria, w następującej kolejności:

1. **Message-ID**, po normalizacji, wraz z tematem i datą wysłania. Data musi zgadzać się w obrębie jednego dnia; jeśli któraś ze stron nie posiada użytecznej daty, porównywany jest tylko temat. To wykonuje niemal całą pracę. Podobnie jak przy synchronizacji, nadawca, który ponownie używa `MessageId` dla niezmienionego tematu częściej niż raz dziennie, wciąż może zostać uznany za obecnego, w takim przypadku wiadomość nie zostanie dopisana do docelowej skrzynki pocztowej.
2. **Fingerprint** obejmujący nadawcę, odbiorców, temat i czas wysłania w obrębie dwóch sekund. Jest on używany tylko wtedy, gdy zarchiwizowany wiersz lub docelowa wiadomość nie posiada użytecznego Message-ID. Takich wiadomości nie można w ogóle przywrócić z ich oryginalnym Message-ID, więc bez tego drugiego kryterium dublowałyby się przy każdym uruchomieniu. Dwa prawdziwe, ale różne Message-ID nigdy nie zostaną sparowane przez fingerprint.

Zadanie raportuje, ile dopasowań pochodziło z fingerprintu oddzielnie, ponieważ jest to kryterium, które mogłoby po cichu zawieść.

## ⚙️ Konfiguracja {#configuration}

Nowa sekcja `Offload` z domyślnymi ustawieniami, które odtwarzają poprzednie zachowanie:

```json
"Offload": {
  "MaxConcurrentJobs": 1,
  "PrefetchMaxMessages": 500000,
  "ExcludedSourceFolders": [],
  "FolderRenameMap": {},
  "MarkAsSeen": true
}
```

| Klucz | Domyślne | Cel |
|---|---|---|
| `MaxConcurrentJobs` | `1` | Ile zadań przywracania lub offload może działać jednocześnie. Wartość 1 zachowuje ściśle szeregowe zachowanie, które zawsze miała kolejka zadań. Niezależnie od tej wartości, uruchamiane jest maksymalnie jedno zadanie na docelową skrzynkę pocztową. |
| `PrefetchMaxMessages` | `500000` | Górna granica liczby wiadomości indeksowanych z docelowej skrzynki pocztowej. Powyżej tej wartości sprawdzanie duplikatów zawęża się do pojedynczego folderu i loguje tę czynność. |
| `ExcludedSourceFolders` | empty | Foldery źródłowe, które nigdy nie są poddawane offload. Dopasowywane przed zmianą nazwy i obejmujące podfoldery. |
| `FolderRenameMap` | empty | Nadpisuje początkowe segmenty ścieżki folderu źródłowego. |
| `MarkAsSeen` | `true` | Czy dopisana poczta ma być oznaczona jako przeczytana. |

Oba ustawienia folderów są celowo puste. Nadpisywanie lub usuwanie folderów bez wyraźnej prośby zaskoczyłoby każdego, kto korzysta już ze ścieżki przywracania, dlatego uruchomienie bez konfiguracji migruje wszystko, włączając foldery spam, i tworzy drugi zestaw specjalnych folderów obok własnych folderów celu.

### Wykluczenia i zmiana nazw folderów {#folder-exclusions-and-renaming}

W przypadku migracji z Exchange do Dovecot dwa ustawienia zazwyczaj wyglądają następująco:

```json
"ExcludedSourceFolders": ["Junk E-Mail", "Deleted Items"],
"FolderRenameMap": {
  "Sent Items": "Sent",
  "Deleted Items": "Trash",
  "Junk E-Mail": "Junk"
}
```

Bez mapy nazw, każda zmigrowana skrzynka pocztowa będzie zawierać zarówno `Sent`, jak i `Sent Items`, ponieważ Dovecot tworzy własne foldery specjalnego użytku.

Warto wiedzieć o czterech rzeczach dotyczących sposobu ich stosowania, ponieważ każda z nich może prowadzić do zaskoczenia:

1. **Wykluczenia są dopasowywane jako pierwsze**, względem nazwy źródłowej. Gdyby zmiana nazwy nastąpiła najpierw, wykluczenie dla `Deleted Items` nigdy by nie zadziałało, gdy nazwa zmieniłaby się już na `Trash`.
2. **Zmiana nazwy nadpisuje najdłuższy pasujący prefiks ścieżki**, na granicach segmentów. Zmiana `Sent Items` na `Sent` powoduje również zmianę `Sent Items/2019` na `Sent/2019` i pozostawia `Sent Items Archive` bez zmian.
3. **Dopasowanie nie uwzględnia wielkości liter**, a zarówno `/`, jak i `\` liczą się jako separatory.
4. **Dwa foldery źródłowe mogą zostać połączone w jeden docelowy.** Sytuacja, w której `Sent Items` i `Sent` stają się `Sent`, jest poprawna i nie powoduje dwukrotnego otwarcia docelowego folderu.

Zmiana mapy nazw między dwoma uruchomieniami nie powoduje duplikowania niczego, ponieważ sprawdzanie duplikatów obejmuje całą docelową skrzynkę pocztową, a nie pojedynczy rozwiązany folder.

## 🖥️ Uruchamianie z interfejsu {#running-it-from-the-interface}

Na stronie szczegółów Konta, **Offload to Another Mailbox** otwiera formularz z docelową skrzynką pocztową, docelowym folderem głównym, opcją zachowania struktury folderów, oknem daty, przełącznikiem dry run oraz opcją oznaczania dopisanej poczty jako przeczytanej. Skonfigurowane wykluczenia i mapa nazw są wyświetlane w trybie tylko do odczytu, więc uruchomienie nigdy nie jest zaskoczeniem.

Zadanie trafia do kolejki, a jego postęp i raport na każdy folder pojawiają się na stronie statusu zadania oraz w sekcji **Jobs**. Raport na każdy folder podaje nazwy folderów źródłowych, więc jest on widoczny tylko dla użytkownika, który uruchomił zadanie, oraz dla administratorów.

Docelowa skrzynka pocztowa może być wyłączonym kontem IMAP, np. w celu przygotowania celu migracji przed jego uruchomieniem; uruchomienie zakończy się błędem przy próbie połączenia, jeśli cel jest nieosiągalny. Konta Microsoft 365 nie mogą być celami offload; ścieżka przywracania Graph pozostaje bez zmian.

### Kto może go uruchomić {#who-may-run-it}

Administratorzy mogą wykonywać offload między dowolnymi dwoma kontami. Samodzielny menedżer (self-manager) może wykonywać offload **tylko między kontami przypisanymi do niego**, zarówno po stronie źródłowej (ponieważ strona konta jest już w ten sposób ograniczona), jak i docelowej (ponieważ lista celów jest ograniczona do tego samego zestawu, a żądanie jest ponownie sprawdzane pod tym kątem po uruchomieniu zadania). Samodzielny menedżer z jednym przypisanym kontem nie ma zatem uprawnionego celu i otrzymuje taką informację.

Zakres (scoping) pochodzi z `IAccountAccessResolver`, tego samego resolvera, którego używają REST API i serwer MCP, więc istnieje jedna definicja tego, kto może używać której skrzynki pocztowej. Sama decyzja znajduje się w `OffloadTargetEligibility`, którą wywołują zarówno lista celów, jak i sprawdzanie żądania, dzięki czemu to, co oferuje formularz i co akceptuje serwer, nie może się rozjechać.

## ⌨️ Uruchamianie z linii komend {#running-it-from-the-command-line}

```bash
docker compose exec mailarchive-app dotnet MailArchiver.dll \
  --offload --source-account-id 3 --target-account-id 7 \
  --since 2025-08-01 \
  [--until 2026-08-01] [--target-folder INBOX] \
  [--preserve-folders] [--dry-run] [--no-mark-seen]
```

| Argument | Znaczenie |
|---|---|
| `--source-account-id` | Konto, z którego należy odczytać zarchiwizowaną pocztę. Wymagane. |
| `--target-account-id` | Konto IMAP, do którego należy dopisać pocztę. Wymagane i musi różnić się od źródła. |
| `--since` | Dolna granica daty wysłania (włącznie), `YYYY-MM-DD`. Wymagane. |
| `--until` | Opcjonalna górna granica (włącznie). |
| `--target-folder` | Folder główny w docelowej skrzynce pocztowej. Domyślnie `INBOX`. |
| `--preserve-folders` | Odtwórz strukturę folderów źródłowych pod folderem głównym. |
| `--dry-run` | Raportuj co by się stało, nie dopisuj niczego. |
| `--no-mark-seen` | Dopisuj bez flagi Seen. |

Kody wyjścia:

| Kod | Znaczenie |
|---|---|
| `0` | Wszystko zostało dopisane lub jest już obecne. |
| `1` | Przynajmniej jedna wiadomość zakończyła się niepowodzeniem lub samo uruchomienie zakończyło się niepowodzeniem. |
| `2` | Wywołanie było błędne: złe lub brakujące argumenty, nieznane konto, cel nie jest IMAP, źródło jest równe celowi. |

Jedno wywołanie obsługuje jedną skrzynkę pocztową, co pozwala na skryptowanie floty skrzynek pocztowych z pliku CSV zawierającego źródło, cel i punkt odcięcia.

> **Uruchamianie kilku jednocześnie.** Zasada jednego zadania na cel obowiązuje tylko wewnątrz pojedynczego procesu, więc dwa jednoczesne wywołania z linii komend skierowane do *tej samej* docelowej skrzynki pocztowej mogłyby każde pobrać swój indeks duplikatów przed rozpoczęciem zapisu przez drugie, a następnie oba mogłyby dopisać tę samą pocztę. Rozdziel pracę tak, aby każde jednoczesne wywołanie miało inny cel, co jest normalne, gdy każdy wiersz w CSV to inna skrzynka pocztowa.

## 🗓️ Jak interpretowany jest punkt odcięcia {#how-the-cutoff-is-interpreted}

- Filtr dotyczy **daty wysłania**, a nie momentu, w którym wiadomość została zarchiwizowana. Znacznik czasu zarchiwizowania to czas uruchomienia procesu archiwizacji i nie ma on znaczenia dla punktu odcięcia.
- Okno relatywne, takie jak „ostatnie dwanaście miesięcy”, jest **rozwiązane na stałą datę w momencie tworzenia zadania**. Zadanie może trwać długo i być powtarzane później, a musi ono wybierać tę samą pocztę za każdym razem; przechowywane okno relatywne ulegałoby przesunięciu.
- Punkty odcięcia są interpretowane w **skonfigurowanej strefie czasowej wyświetlania**, tej samej, którą pokazuje ekran wyszukiwania, a dolna granica jest włącznie od 00:00 tego dnia. Górna granica obejmuje cały dany dzień. Okna relatywne („ostatnie N miesięcy”) są również rozwiązywane w tej strefie czasowej wyświetlania, zgodnie ze sposobem przechowywania `SentDate`.

### Znane ograniczenie {#known-limitation}

- Gdy indeks duplikatów osiągnie `Offload:PrefetchMaxMessages`, zakres zostaje zmniejszony i zalogowany, zamiast ponownej próby dla pojedynczego folderu. Fallback `restrictToFolder` oferowany przez budowniczy indeksu nie jest obecnie używany przez ścieżkę offload; zalecanym rozwiązaniem jest zwiększenie limitu.

## 📋 Migracja krok po kroku {#a-migration-end-to-end}

1. Utwórz docelowe skrzynki pocztowe. Aby utworzyć wiele naraz, zobacz masowy import kont w [Account Import](Account-Import.md).
2. Skonfiguruj `Offload:ExcludedSourceFolders` i `Offload:FolderRenameMap`. Oba są domyślnie puste, więc pominięcie tego kroku spowoduje migrację folderów spam i utworzenie duplikowanych folderów specjalnych.
3. Potwierdź, że każda źródłowa skrzynka pocztowa jest w pełni zarchiwizowana przed jej offloadem.
4. **Wykonaj dry run dla wszystkiego.** Sprawdź liczby i rozwiązane nazwy docelowych folderów przed zapisaniem czegokolwiek.
5. Rzeczywiste uruchomienie. Zacznij od `MaxConcurrentJobs` ustawionego na 2 i zwiększaj je dopiero po zaobserwowaniu, jak radzi sobie docelowy serwer; Dovecot ogranicza jednoczesne połączenia na użytkownika i na IP.
6. Powtórz uruchomienie w celu weryfikacji. Spodziewaj się braku dopisanych elementów i informacji, że wszystko jest już obecne.
7. Wyłącz konta źródłowe.

Przepustowość jest ograniczona przez `BatchOperation:PauseBetweenEmailsMs`, co domyślnie wynosi 50 ms i pozwala na maksymalnie dwadzieścia dopisań na sekundę, zanim zacznie być liczone opóźnienie serwera.

## 🔍 Co oznaczają liczniki {#what-the-counters-mean}

| Licznik | Znaczenie |
|---|---|
| Appended | Zapisane do celu. W trybie dry run: to, co zostałoby zapisane. |
| Already present | Cel już to posiadał, na podstawie dowolnego z kryteriów. |
| of those by fingerprint | Ile zostało rozpoznanych przez drugie kryterium zamiast przez Message-ID. |
| Excluded folder | Pominięto, ponieważ folder źródłowy jest wykluczony. |
| Failed | Nie udało się dopisać. |

Ostrzeżenie jest raportowane, jeśli indeks duplikatów nie objął całej docelowej skrzynki pocztowej, co dzieje się powyżej `PrefetchMaxMessages` lub gdy folder nie można było odczytać. W takim stanie powtórzone uruchomienie może dopisać pocztę, która jest już obecna w częściach, które nie zostały zaindeksowane.

## ⚠️ Uwagi i limity {#notes-and-limits}

- Przywrócona poczta niesie teraz swoją **oryginalną datę dostarczenia** jako wewnętrzną datę IMAP, pobraną z łańcucha `Received` wiadomości, z fallbackiem do daty wysłania. Wcześniej niosła czas uruchomienia archiwizacji, co psuło sortowanie po przybyciu po stronie serwera oraz wszelkie reguły oparte na wieku w celu.
- Ponieważ powtórzone uruchomienie pomija to, co jest już obecne, błędnej wewnętrznej daty nie można poprawić poprzez ponowne uruchomienie: wiadomości zostaną rozpoznane i pominięte. Upewnij się, że jest ona poprawna przed uruchomieniem produkcyjnym lub usuń dotknięte wiadomości w celu i uruchom ponownie.
- Microsoft 365 nie jest wspierany jako cel offload.
- Wykrywanie duplikatów może rozpoznać tylko to, co widzi w docelowej skrzynce pocztowej. Poczta, która dotarła do celu inną trasą, jest wyłapywana tylko w takim stopniu, w jakim dwa kryteria przypadkowo jej odpowiadają.
