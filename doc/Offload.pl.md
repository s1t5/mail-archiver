# 📤 Date-Windowed Offload {#date-windowed-offload}

[← Powrót do spisu treści dokumentacji](index.md)

## 📋 Przegląd {#overview}

Aplikacja offload dopisuje zarchiwizowaną pocztę nowszą niż określony punkt odcięcia do innej Skrzynki pocztowej, pozostawiając wszystko starsze w Archiwum. Służy ona do migracji, w których nowa Skrzynka pocztowa powinna zawierać tylko niedawną pocztę, podczas gdy pełna historia pozostaje dostępna poprzez Mail Archiver.

Różni się od [Copy All Emails to Another Mailbox](MailboxMigration.md) na pięć sposobów:

| | Copy All Emails | Offload |
|---|---|---|
| Filtr daty | brak, wszystko lub nic | punkt odcięcia, z opcjonalną górną granicą |
| Powtarzalność | nie, dopisuje wszystko ponownie | tak, pomija to, co docelowy obiekt już posiada |
| Wykluczenia folderów | nie | tak, konfigurowalne |
| Zmiana nazw folderów | nie | tak, konfigurowalne |
| Podgląd | nie | raport typu dry run na folder bez zapisu |

Offload zawsze tylko dopisuje do celu. Nigdy nie usuwa danych z Archiwum i nigdy nie dotyka źródłowej Skrzynki pocztowej.

## 🔁 Powtarzanie uruchomienia jest bezpieczne {#repeating-a-run-is-safe}

Przed pierwszym dopisaniem, cała docelowa Skrzynka pocztowa jest indeksowana, a każda wiadomość jest sprawdzana pod jej kątem. Powtórzone uruchomienie nie dopisuje zatem niczego, co już dotarło, lecz zamiast tego raportuje to jako już obecne. Ma to trzy praktyczne konsekwencje:

- Przerwanego uruchomienia można dokończyć, po prostu uruchamiając je ponownie.
- Zakończone uruchomienie może zostać powtórzone jako etap weryfikacji. Poprawny wynik to brak dopisanych elementów i fakt, że wszystko jest już obecne.
- Wiadomości usunięte w celu powracają przy następnym uruchomieniu, ponieważ nie ma ich już w indeksie.

Dwa kryteria decydują o tym, czy wiadomość jest już obecna, w następującej kolejności:

1. **Message-ID**, po normalizacji, wraz z tematem i datą wysłania. Data musi zgadzać się w obrębie jednego dnia; jeśli któraś ze stron nie posiada użytecznej daty, porównywany jest tylko temat. To wykonuje niemal całą pracę. Podobnie jak przy synchronizacji, nadawca, który ponownie używa `MessageId` dla niezmienionego tematu częściej niż raz dziennie, wciąż może zostać uznany za obecnego, w takim przypadku poczta nie zostanie dopisana do docelowej Skrzynki pocztowej.
2. **Odcisk palca (fingerprint)** obejmujący nadawcę, odbiorców, temat i czas wysłania w ciągu dwóch sekund. Obejmuje to wiadomości, których zapisane Message-ID jest brakujące lub błędne. Takich wiadomości nie można w ogóle przywrócić z ich oryginalnym Message-ID, więc bez tego drugiego kryterium powielałyby się przy każdym pojedynczym uruchomieniu.

Zadanie raportuje oddzielnie, ile dopasowań pochodziło z odcisku palca, ponieważ jest to kryterium, które mogłoby po cichu zawieść.

## ⚙️ Konfiguracja {#configuration}

Nowa sekcja `Offload` z wartościami domyślnymi, które odtwarzają poprzednie zachowanie:

```json
"Offload": {
  "MaxConcurrentJobs": 1,
  "PrefetchMaxMessages": 500000,
  "ExcludedSourceFolders": [],
  "FolderRenameMap": {},
  "MarkAsSeen": true
}
```

| Klucz | Wartość domyślna | Cel |
|---|---|---|
| `MaxConcurrentJobs` | `1` | Ile zadań przywracania lub offload może działać jednocześnie. Wartość jedna zachowuje ściśle szeregowe zachowanie, które kolejka zadań zawsze miała. Niezależnie od tej wartości, uruchamiane jest maksymalnie jedno zadanie na docelową Skrzynkę pocztową. |
| `PrefetchMaxMessages` | `500000` | Górna granica liczby wiadomości indeksowanych z docelowej Skrzynki pocztowej. Powyżej tej wartości sprawdzanie duplikatów zawęża się do pojedynczego folderu i loguje tę czynność. |
| `ExcludedSourceFolders` | empty | Foldery źródłowe, które nigdy nie są poddawane offload. Dopasowywane przed zmianą nazwy i obejmujące podfoldery. |
| `FolderRenameMap` | empty | Przepisuje początkowe segmenty ścieżki folderu źródłowego. |
| `MarkAsSeen` | `true` | Czy dopisana poczta ma być oznaczona jako przeczytana. |

Oba ustawienia folderów są celowo puste. Przepisanie lub porzucenie folderów bez zapytania zaskoczyłoby każdego, kto korzysta już ze ścieżki przywracania, dlatego uruchomienie bez konfiguracji migruje wszystko, włączając foldery spam, i tworzy drugi zestaw specjalnych folderów obok własnych folderów celu.

### Wykluczenia i zmiana nazw folderów {#folder-exclusions-and-renaming}

Dla migracji z Exchange do Dovecot dwa ustawienia zazwyczaj wyglądają następująco:

```json
"ExcludedSourceFolders": ["Junk E-Mail", "Deleted Items"],
"FolderRenameMap": {
  "Sent Items": "Sent",
  "Deleted Items": "Trash",
  "Junk E-Mail": "Junk"
}
```

Bez mapy nazw, każda zmigrowana Skrzynka pocztowa kończy z zarówno `Sent`, jak i `Sent Items`, ponieważ Dovecot wstępnie tworzy własne foldery specjalnego użytku.

Warto wiedzieć o czterech rzeczach dotyczących sposobu ich stosowania, ponieważ każda z nich może prowadzić do zaskoczenia:

1. **Wykluczenia są dopasowywane jako pierwsze**, względem nazwy źródłowej. Gdyby zmiana nazwy nastąpiła najpierw, wykluczenie na `Deleted Items` nigdy by nie zadziałało, gdy nazwa stałaby się już `Trash`.
2. **Zmiana nazwy przepisuje najdłuższy pasujący prefiks ścieżki**, na granicach segmentów. Zmiana `Sent Items` na `Sent` powoduje również zmianę `Sent Items/2019` na `Sent/2019` i pozostawia `Sent Items Archive` bez zmian.
3. **Dopasowanie nie uwzględnia wielkości liter**, a zarówno `/`, jak i `\` liczą się jako separatory.
4. **Dwa foldery źródłowe mogą złączyć się w jeden docelowy.** Sytuacja, w której `Sent Items` i `Sent` stają się `Sent`, jest dopuszczalna i nie powoduje dwukrotnego otwarcia docelowego folderu.

Zmiana mapy nazw między dwoma uruchomieniami nie powoduje duplikowania niczego, ponieważ sprawdzanie duplikatów obejmuje całą docelową Skrzynkę pocztową, a nie jeden rozwiązany folder.

## 🖥️ Uruchamianie z interfejsu {#running-it-from-the-interface}

Na stronie szczegółów Konta, **Offload to Another Mailbox** otwiera formularz z docelową Skrzynką pocztową, docelowym folderem głównym, opcją zachowania struktury folderów, oknem daty, przełącznikiem dry run oraz opcją oznaczania dopisanej poczty jako przeczytanej. Skonfigurowane wykluczenia i mapa nazw są wyświetlane w trybie tylko do odczytu, więc uruchomienie nigdy nie jest zaskoczeniem.

Zadanie trafia do kolejki, a jego postęp i raport na folder są widoczne na stronie statusu zadania oraz w sekcji **Jobs**. Raport na folder podaje nazwy folderów źródłowych, więc jest on widoczny tylko dla użytkownika, który uruchomił zadanie, oraz dla administratorów.

Docelowa Skrzynka pocztowa może być wyłączonym kontem IMAP, np. w celu przygotowania celu migracji przed jego uruchomieniem; uruchomienie zakończy się błędem przy próbie połączenia, jeśli cel jest nieosiągalny. Konta Microsoft 365 nie mogą być celami offload; ścieżka przywracania Graph pozostaje niezmieniona.

### Kto może je uruchomić {#who-may-run-it}

Administratorzy mogą wykonywać offload między dowolnymi dwoma kontami. Samodzielny menedżer (self-manager) może wykonywać offload **tylko między kontami przypisanymi do niego**, zarówno po stronie źródła (ponieważ strona konta jest już w ten sposób ograniczona), jak i celu (ponieważ lista celów jest ograniczona do tego samego zestawu, a żądanie jest ponownie sprawdzane pod tym kątem po uruchomieniu zadania). Samodzielny menedżer z jednym przypisanym kontem nie ma zatem żadnego uprawnionego celu i otrzymuje taką informację.

Zakres (scoping) pochodzi z `IAccountAccessResolver`, tego samego resolvera, którego używają REST API i serwer MCP, więc istnieje jedna definicja tego, kto może używać której Skrzynki pocztowej. Sama decyzja znajduje się w `OffloadTargetEligibility`, którą wywołują zarówno lista celów, jak i sprawdzanie żądania, dzięki czemu to, co oferuje formularz i co akceptuje serwer, nie może się rozjechać.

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
| `--source-account-id` | Konto, z którego należy czytać zarchiwizowaną pocztę. Wymagane. |
| `--target-account-id` | Konto IMAP, do którego należy dopisać. Wymagane i musi różnić się od źródła. |
| `--since` | Włączna dolna granica daty wysłania, `YYYY-MM-DD`. Wymagane. |
| `--until` | Opcjonalna włączna górna granica. |
| `--target-folder` | Folder główny w docelowej Skrzynce pocztowej. Domyślnie `INBOX`. |
| `--preserve-folders` | Odtwórz strukturę folderów źródłowych pod folderem głównym. |
| `--dry-run` | Raportuj co by się stało, nie dopisuj niczego. |
| `--no-mark-seen` | Dopisuj bez flagi Seen. |

Kody wyjścia:

| Kod | Znaczenie |
|---|---|
| `0` | Wszystko zostało dopisane lub jest już obecne. |
| `1` | Przynajmniej jedna wiadomość zakończyła się niepowodzeniem lub samo uruchomienie zakończyło się niepowodzeniem. |
| `2` | Wywołanie było błędne: złe lub brakujące argumenty, nieznane konto, cel nie jest IMAP, źródło jest równe celowi. |

Jedno wywołanie obsługuje jedną Skrzynkę pocztową, co pozwala na automatyzację floty skrzynek pocztowych za pomocą pliku CSV zawierającego źródło, cel i punkt odcięcia.

> **Uruchamianie kilku jednocześnie.** Zasada jednego zadania na cel istnieje tylko wewnątrz pojedynczego procesu, więc dwa jednoczesne wywołania z linii komend skierowane do *tej samej* docelowej Skrzynki pocztowej mogą każde pobrać swój indeks duplikatów przed rozpoczęciem zapisu przez drugie, a następnie oba mogą dopisać tę samą pocztę. Podziel pracę tak, aby każde jednoczesne wywołanie miało inny cel, co jest normalne, gdy każdy wiersz w CSV to inna Skrzynka pocztowa.

## 🗓️ Jak interpretowany jest punkt odcięcia {#how-the-cutoff-is-interpreted}

- Filtr dotyczy **daty wysłania**, a nie momentu, w którym wiadomość została zarchiwizowana. Znacznik czasu zarchiwizowania to czas uruchomienia procesu archiwizacji i nie ma on znaczenia dla punktu odcięcia.
- Okno relatywne, takie jak "ostatnie dwanaście miesięcy", jest **rozwiązywane na stałą datę w momencie tworzenia zadania**. Zadanie może trwać długo i być powtarzane później, a musi ono wybierać tę samą pocztę za każdym razem; przechowywane okno relatywne ulegałoby przesunięciu.
- Punkty odcięcia są interpretowane w **skonfigurowanej strefie czasowej wyświetlania**, tej samej, którą pokazuje ekran wyszukiwania, a dolna granica jest włączna od 00:00 tego dnia. Górna granica obejmuje cały dany dzień. Okna relatywne ("ostatnie N miesięcy") są również rozwiązywane w tej strefie czasowej wyświetlania, zgodnie ze sposobem przechowywania `SentDate`.

### Znane ograniczenie {#known-limitation}

- Gdy indeks duplikatów osiągnie `Offload:PrefetchMaxMessages`, zakres zostaje zmniejszony i zalogowany, zamiast ponownej próby dla pojedynczego folderu. Fallback `restrictToFolder` oferowany przez budowniczego indeksu nie jest obecnie używany przez ścieżkę offload; zalecanym rozwiązaniem jest zwiększenie limitu.

## 📋 Migracja krok po kroku {#a-migration-end-to-end}

1. Utwórz docelowe Skrzynki pocztowe. Aby utworzyć wiele naraz, zobacz masowy import kont w [Account Import](Account-Import.md).
2. Skonfiguruj `Offload:ExcludedSourceFolders` i `Offload:FolderRenameMap`. Oba są domyślnie puste, więc pominięcie tego kroku spowoduje migrację folderów spam i utworzenie duplikowanych folderów specjalnych.
3. Potwierdź, że każda źródłowa Skrzynka pocztowa jest w pełni zarchiwizowana przed jej offloadem.
4. **Wykonaj dry run dla wszystkiego.** Sprawdź liczby i rozwiązane nazwy docelowych folderów przed zapisem czegokolwiek.
5. Rzeczywiste uruchomienie. Zacznij od `MaxConcurrentJobs` na poziomie 2 i zwiększaj je dopiero po zaobserwowaniu, jak radzi sobie docelowy serwer; Dovecot ogranicza jednoczesne połączenia na użytkownika i na IP.
6. Powtórz uruchomienie, aby zweryfikować. Spodziewaj się braku dopisanych elementów i faktu, że wszystko jest już obecne.
7. Wyłącz konta źródłowe.

Przepustowość jest ograniczona przez `BatchOperation:PauseBetweenEmailsMs`, co domyślnie wynosi 50 ms i pozwala na maksymalnie dwadzieścia dopisań na sekundę przed uwzględnieniem opóźnienia serwera.

## 🔍 Co oznaczają liczniki {#what-the-counters-mean}

| Licznik | Znaczenie |
|---|---|
| Appended | Zapisane w celu. W trybie dry run: to, co zostałoby zapisane. |
| Already present | Cel już to posiadał, na podstawie dowolnego z kryteriów. |
| of those by fingerprint | Ile zostało rozpoznanych przez drugie kryterium zamiast przez Message-ID. |
| Excluded folder | Pominięto, ponieważ folder źródłowy jest wykluczony. |
| Failed | Nie udało się dopisać. |

Ostrzeżenie jest raportowane, jeśli indeks duplikatów nie objął całej docelowej Skrzynki pocztowej, co dzieje się powyżej `PrefetchMaxMessages` lub gdy nie można było odczytać folderu. W takim stanie powtórzone uruchomienie może dopisać pocztę, która jest już obecna w częściach, które nie zostały zaindeksowane.

## ⚠️ Uwagi i limity {#notes-and-limits}

- Przywrócona poczta niesie teraz swoją **oryginalną datę dostarczenia** jako wewnętrzną datę IMAP, pobraną z łańcucha `Received` wiadomości, z fallbackiem do daty wysłania. Wcześniej niosła czas uruchomienia archiwizacji, co psuło sortowanie po przybyciu po stronie serwera oraz wszelkie reguły oparte na wieku w celu.
- Ponieważ powtórzone uruchomienie pomija to, co jest już obecne, błędnej wewnętrznej daty nie można poprawić poprzez ponowne uruchomienie: wiadomości zostaną rozpoznane i pominięte. Upewnij się, że jest ona poprawna przed uruchomieniem produkcyjnym lub usuń dotknięte wiadomości w celu i uruchom ponownie.
- Microsoft 365 nie jest wspierany jako cel offload.
- Wykrywanie duplikatów może rozpoznać tylko to, co widzi w docelowej Skrzynce pocztowej. Poczta, która dotarła do celu inną trasą, jest wyłapywana tylko w takim stopniu, w jakim oba kryteria przypadkowo jej odpowiadają.
