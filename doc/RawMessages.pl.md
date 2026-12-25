# 📧 Przechowywanie oryginalnej wiadomości {#original-message-storage}

[← Powrót do indeksu dokumentacji](index.md)

## 📋 Przegląd {#overview}

Domyślnie Archiwum przechowuje **przetworzone części** wiadomości e-mail: nagłówki, tekst i treść HTML, załączniki. Wyeksportowany `.eml` jest odbudowywany na podstawie tych pól.

To wystarczy, aby przeczytać wiadomość e-mail, ale nie jest to wiadomość **w takiej, w jakiej została odebrana**. Kodowania transferu, granice MIME i zawijanie nagłówków różnią się od oryginału, więc odbudowana wiadomość nie weryfikuje już swojego podpisu DKIM, a skanery spamu oceniają ją inaczej.

Gdy funkcja przechowywania oryginalnej wiadomości jest włączona, Archiwum przechowuje kompletną wiadomość w takiej, w jakiej dotarła, obok przetworzonych pól. Przechowywany oryginał to coś, co Archiwum może udowodnić jako dostarczone.

| | Tylko przetworzone pola | Z przechowywanym oryginałem |
| --- | --- | --- |
| Nagłówki, treść, załączniki | ✅ | ✅ |
| Wiadomość identyczna co do bajtu | ❌ | ✅ |
| Weryfikacja podpisu DKIM | ❌ | ✅ |
| Zastosowania kryminalistyczne (sąd, audyt) | ograniczone | ✅ |

## 🎯 Gdzie serwowana jest oryginał {#where-the-original-is-served}

Po zapisaniu, oryginał jest zwracany wszędzie tam, gdzie oczekiwana jest kompletna wiadomość:

| Miejsce | Co się dzieje |
| --- | --- |
| Przycisk **Export EML** na stronie szczegółów e-mail | Serwuje zapisany oryginał, jeśli istnieje, w przeciwnym razie przechodzi do rekonstrukcji dla wiadomości zarchiwizowanych bez oryginału. |
| **Restore to a mailbox** | Dołącza zapisany oryginał, jeśli istnieje, w przeciwnym razie przechodzi do rekonstrukcji dla wiadomości zarchiwizowanych bez oryginału. |
| `GET /api/v1/emails/{id}/raw` | Pobieranie przez REST API, patrz [REST API guide](API.md#download-original-message). |
| `get_email_raw` | Narzędzie MCP, patrz [MCP guide](MCP.md#get_email_raw). |

Odpowiedź informuje, jaką formę otrzymano, dzięki czemu wywołujący może odróżnić autentyczny oryginał od rekonstrukcji bez sprawdzania bajtów:

| Sygnał | Znaczenie |
| --- | --- |
| `X-Raw-Message-Source: imap` | Dokładna kopia z serwera IMAP (`BODY[]` w dostarczonej formie). |
| `X-Raw-Message-Source: graph` | Dokładna kopia, zawartość MIME zwrócona przez Exchange. |
| `X-Raw-Message-Source: eml-file` | Dokładna kopia, zawartość zaimportowanego pliku `.eml`. |
| `X-Raw-Message-Source: smtp` | Dokładna kopia bajtów SMTP `DATA` odebranych przez listener [SMTP ingest](SmtpIngest.md). |
| `X-Raw-Message-Source: serialized` | Przetworzona wiadomość zapisana ponownie. Identyczna, z wyjątkiem zakończeń linii CRLF (import MBox, pobieranie podczas odzyskiwania IMAP). |
| `X-Raw-Message-Sha256` | SHA-256 zapisanego oryginału. |
| `X-Raw-Message-Reconstructed: true` | Brak zapisanego oryginału; wiadomość została odbudowana. Brak nagłówka sumy kontrolnej. |
| `X-Raw-Message-Storage` | Backend, z którego odczytano oryginał (`postgres` lub `filesystem`). |

Nazwa pliku również to wskazuje: `email-{id}-original-...eml` dla zapisanego oryginału, `email-{id}-...eml` dla rekonstrukcji.

W przypadku gdy zapisany oryginał **nie przejdzie weryfikacji sumy kontrolnej**, eksport i przywracanie zostają odrzucone z komunikatem o błędzie. Zwrócenie zamiast tego rekonstrukcji ukryłoby fakt, że archiwalna kopia została zmieniona, a tego Archiwum nigdy nie może robić.

Przywracanie odczytuje zapisany oryginał i dołącza go za pośrednictwem klienta dostawcy, dzięki czemu Skrzynka pocztowa otrzymuje oryginalne nagłówki i strukturę MIME. W przypadku IMAP klient ponownie serializuje wiadomość, więc dokładny strumień bajtów nie jest gwarantowany w transmisji. W Microsoft 365 zarchiwizowane bajty przesyłane są bez zmian, ponieważ Graph akceptuje wiadomość w formie MIME. Sama archiwalna kopia nigdy nie jest modyfikowana.

## ⚙️ Ustawienia {#settings}

Wszystkie ustawienia znajdują się w sekcji `RawMessages` lub jako zmienne środowiskowe z prefiksem `RawMessages__`.

| Ustawienie | Domyślne | Opis |
| --- | --- | --- |
| `RawMessages:Enabled` | `false` | Przechowuj oryginalną wiadomość każdego nowo zarchiwizowanego e-maila. E-maile zarchiwizowane przed włączeniem tej opcji nie posiadają oryginału. |
| `RawMessages:MaxMessageSizeMb` | `50` | Wiadomości większe od tej wartości są archiwizowane bez ich oryginału. `0` = brak limitu. |
| `RawMessages:IncludeGraph` | `true` | Przechowuj również oryginał dla kont Microsoft 365 (Graph). Kosztuje to jedną dodatkową operację Graph na wiadomość, co obciąża budżet ograniczania liczby żądań (throttling). |
| `RawMessages:Storage` | `postgres` | Miejsce przechowywania bajtów wiadomości: `postgres` (w bazie danych) lub `filesystem` (plik gzip obok Archiwum). Zobacz [Storage backend](#storage-backend). |
| `RawMessages:FileSystem:BasePath` | `RawMessages` | Katalog, do którego zapisywane są pliki wiadomości, względem głównego katalogu aplikacji (content root). Wskaż tutaj zamontowany wolumen w Dockerze. |
| `RawMessages:FileSystem:ShardDepth` | `2` | Liczba dwuznakowych poziomów katalogów, na które rozproszony jest identyfikator e-maila. `2` daje 10 000 katalogów, `0` jest płaski. Pozwala to utrzymać niską liczbę plików w katalogu przy dużych Archiwach. |
| `RawMessages:FileSystem:VerifyChecksumOnRead` | `true` | Ponowne obliczanie skrótu SHA-256 pliku przy każdym pobieraniu i porównywanie go z sumą kontrolną zapisaną w czasie archiwizacji. Niezgodność powoduje błąd pobierania HTTP 500 zamiast serwowania zmienionych bajtów. |

### Rozmiar {#sizing}

Rozmiar danych rośnie mniej więcej o rozmiar każdej wiadomości wraz z jej Załącznikami, po kompresji gzip. Załączniki **nie** podlegają operacji Deduplikacja wewnątrz przechowywanego oryginału, więc e-mail z dużym załącznikiem kosztuje dwa razy tyle: raz w zdeduplikowanym magazynie załączników i raz wewnątrz oryginału. Należy planować rozmiar bazy danych na około **dwukrotnie** większy niż w przypadku Archiwum bez oryginałów.

Włączenie ustawienia nie uzupełnia istniejących wiadomości. Tylko nowo archiwizowane e-maile otrzymują oryginał.

## 💾 Backend przechowywania {#storage-backend}

Ustawienie `Storage` decyduje o tym, gdzie znajdują się bajty. **Wiersz metadanych zawsze pozostaje w bazie danych**, niezależnie od skonfigurowanego backendu, i zawiera SHA-256, rozmiar, źródło przechwycenia oraz (dla plików) ścieżkę względną. To właśnie ten wiersz pozwala Archiwum udowodnić, co powinna zawierać przechowywana wiadomość.

### postgres (domyślny) {#postgres-default}

Skompresowana wiadomość znajduje się w kolumnie `Content` `mail_archiver."RawMessages"`.
Jest to zachowanie, które Archiwum miało zawsze i które nie wymaga dodatkowego wolumenu.

Wybierz to rozwiązanie, gdy baza danych jest już Twoją jednostką kopii zapasowej i chcesz mieć jedną rzecz do której można wykonywać kopię zapasową i przywracanie.

### filesystem {#filesystem}

Wiadomość jest zapisywana w `{BasePath}/{xx}/{yy}/{id}.eml.gz`, gdzie `xx`/`yy` są wyprowadzane z identyfikatora e-mail. Wiersz w bazie danych przechowuje tylko metadane.

Wybierz to rozwiązanie, gdy Archiwum jest na tyle duże, że oryginały zdominowałyby rozmiar bazy danych, lub gdy chcesz umieścić pliki wiadomości na tańszym lub oddzielnym magazynie.

!!! danger "Zamontuj wolumen w Docker"
    Domyślny `BasePath` (`RawMessages`) rozwiązuje się do `/app/RawMessages` **wewnątrz kontenera**. Bez montowania (bind mount) ten katalog należy do warstwy zapisywalnej kontenera, więc każdy odtworzony kontener – w tym `docker compose down && docker compose up -d`, aktualizacja obrazu lub restart hosta z warstwą efemeryczną – zabiera ze sobą każdy przechowywany oryginał, podczas gdy wiersze w bazie danych przetrwają.

    Zawsze montuj katalog na hoście podczas używania backendu filesystem:

    ```yaml
    services:
      mailarchive-app:
        volumes:
          - ./raw-messages:/app/RawMessages
    ```

    Ścieżka hosta (tutaj `./raw-messages`) to to, co tworzysz jako kopia zapasowa. Ścieżka kontenera musi odpowiadać `RawMessages:FileSystem:BasePath` lub ustaw `RawMessages:FileSystem:BasePath` na punkt montowania, który wybrałeś. Jeśli przeniesiesz punkt montowania, spraw, aby `BasePath` wskazywał na niego: przechowywane wartości `StoragePath` są względne, więc nadal będą działać.

### Zmiana backendów {#switching-backends}

Odczyty podążają za magazynem zapisanym w każdym wierszu, a nie za skonfigurowanym ustawieniem. Po zmianie `Storage`, wcześniej zarchiwizowane wiadomości pozostają dostępne do pobrania z miejsca, w którym się znajdują. Ustawienie wpływa tylko na **nowo** archiwizowane pocztę.

Aby przenieść to, co jest już przechowywane, uruchom migrację magazynu. Sprawdź [polecenia CLI](CLI.md#moving-stored-original-messages) dla pełnej referencji:

```bash
# database -> filesystem
docker compose exec mailarchiver dotnet MailArchiver.dll \
  --migrate-raw-storage --from postgres --to filesystem

# filesystem -> database
docker compose exec mailarchiver dotnet MailArchiver.dll \
  --migrate-raw-storage --from filesystem --to postgres
```

Co gwarantuje migracja:

- Każda wiadomość jest weryfikowana pod kątem zapisanego sumy kontrolnej przed skopiowaniem. Wiadomość, która nie przejdzie weryfikacji, zostaje w miejscu, w którym była, i zostaje zgłoszona: uszkodzony oryginał nigdy nie jest propagowany, a jego jedyna pozostała kopia nigdy nie zostaje usunięta.
- Plik jest usuwany dopiero po zatwierdzeniu transakcji bazy danych, która go przeniosła, więc przerwana operacja nie może spowodować utraty jedynej kopii.
- Proces można wznowić. Praca jest wybierana przez kolumnę `StorageType`, więc ponowne uruchomienie polecenia kontynuuje pracę z tym, co jeszcze nie zostało wykonane.
- Kod wyjścia to `1`, jeśli jakakolwiek wiadomość zakończyła się niepowodzeniem, `0` w przeciwnym razie.

Migracja nie jest wymagana do działania Archiwum. Jest ona potrzebna tylko do przeniesienia istniejących bajtów do innego backendu.

## 🛟 Kopia zapasowa i przywracanie {#backup-and-restore}

=== "postgres backend"
    Nic dodatkowego. Oryginały są częścią bazy danych i są objęte normalnym zrzutem, patrz [Backup and Restore](BackupRestore.md).

=== "filesystem backend"
    Wykonaj kopię zapasową katalogu `BasePath` **wraz z** zrzutem bazy danych.

    Przywracanie bazy danych bez plików pozostawia Archiwum z wierszami, których zawartość nie może być serwowana. Pobieranie zwraca wtedy błąd HTTP 404 zamiast zwracać coś błędnego, a same e-maile pozostają czytelne z ich sparsowanych pól.

## 🗑️ Usuwanie wiadomości e-mail {#deleting-an-email}

Usuwanie wiadomości e-mail usuwa wraz z nią oryginał: reguły Przechowywania, ręczne usuwanie pojedyncze i masowe oraz usunięcie całego konta pocztowego usuwają plik jako część tej samej operacji. W przypadku backendu `postgres` nie trzeba robić nic dodatkowego, ponieważ bajty przemieszczają się wewnątrz wiersza, który jest już usuwany kaskadowo.

Plik jest usuwany **po** zatwierdzeniu wiersza wiadomości e-mail, nigdy przed. Te dwa kroki nie mogą być jedną transakcją, ponieważ plik nie jest częścią transakcji bazy danych, więc jeden z nich musi nastąpić jako drugi. Ta kolejność jest bezpieczna: usunięcie, które nie powiedzie się lub zostanie wycofane, na przykład w przypadku zablokowanego rekordu, pozostawia oryginał nienaruszonym, a awaria między dwoma krokami pozostawia plik bez wiersza, który poniższy proces czyszczenia odzyskuje. Inna kolejność zniszczyłaby oryginał wiadomości e-mail, która wciąż istnieje.

**Osierocone pliki są zbierane.** Wszystko, co prześlizgnęło się przez proces, w tym pliki pozostawione przez usunięcia sprzed istnienia tego czyszczenia, jest usuwane przez okresowe skanowanie `BasePath`, które porównuje każdy plik z wierszami i usuwa te, do których żadna wiadomość e-mail nie odwołuje się:

| Ustawienie | Domyślne | Znaczenie |
| --- | --- | --- |
| `RawMessages__FileSystem__OrphanCleanupEnabled` | `true` | Włącz lub wyłącz skanowanie |
| `RawMessages__FileSystem__OrphanCleanupIntervalHours` | `24` | Jak często jest uruchamiane |
| `RawMessages__FileSystem__OrphanCleanupGraceHours` | `24` | Pliki młodsze od tej wartości nie są dotykane |
| `RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds` | `300` | Opóźnienie przed pierwszym uruchomieniem, aby najpierw zakończyła się oczekująca migracja pamięci masowej |

Okres karencji sprawia, że skanowanie jest bezpieczne: import zapisuje plik przed zatwierdzeniem wiersza, który na niego wskazuje, a plik zapisany przed chwilą nie może zostać pomylony z osieroconym. Półpisane pliki `.tmp` z przerwanego zapisu są zbierane na podstawie tej samej reguły. W przypadku backendu `postgres` skanowanie nic nie robi i nawet nie przeszukuje katalogu.

## 🔍 Weryfikacja Archiwum {#verifying-an-archive}

Suma kontrolna zarejestrowana w czasie tworzenia Archiwum umożliwia przeprowadzenie weryfikacji.

- **Podczas pobierania** (`VerifyChecksumOnRead=true`, domyślne) plik jest hashowany i porównywany. Niezgodność skutkuje odrzuceniem pobierania z błędem HTTP 500.
- **Podczas migracji magazynu** każda wiadomość jest weryfikowana przed skopiowaniem, w obu kierunkach.
- **Według harmonogramu** (`RawMessages:IntegrityCheck:Enabled`, domyślnie wyłączone) proces w tle skanuje całe Archiwum: każdy zapisany oryginał jest hashowany i porównywany z sumą kontrolną zarejestrowaną w czasie tworzenia Archiwum, na obu backendach. Przebieg jest grupowany (batching) i odporny na restarty: kursor nad identyfikatorami wiadomości oraz liczniki trwającego procesu znajdują się w pojedynczym wierszu stanu, dzięki czemu restart aplikacji kontynuuje pracę dokładnie w miejscu, w którym zatrzymał się poprzedni przebieg, a zakończony przebieg rozpoczyna się ponownie po `IntegrityCheck:IntervalHours`. Każda niezgodność, każdy brakujący plik oraz każdy oryginał, którego nie można odczytać lub dekompresować, jest logowany na poziomie błędu (error level) wraz z identyfikatorem e-mail i przyczyną.

| Ustawienie | Domyślne | Znaczenie |
| --- | --- | --- |
| `RawMessages__IntegrityCheck__Enabled` | `false` | Włączanie lub wyłączanie skanowania harmonogramem |
| `RawMessages__IntegrityCheck__IntervalHours` | `168` | Jak często uruchamiany jest pełny przebieg |
| `RawMessages__IntegrityCheck__BatchSize` | `200` | Wiersze weryfikowane w każdej grupie; punkt kontrolny przesuwa się po każdej grupie |
| `RawMessages__IntegrityCheck__StartupDelaySeconds` | `300` | Opóźnienie przed pierwszym przebiegiem, aby proces startowy został ukończony w pierwszej kolejności |

Ponieważ wiersz metadanych znajduje się w bazie danych, a bajty mogą znajdować się na dysku, porównanie sum kontrolnych jest jedynym sposobem na zauważenie, że plik został zmieniony poza aplikacją.

## ⚠️ Ważne informacje {#things-to-know}

- **Włączenie nie powoduje uzupełnienia wstecznego.** Tylko poczta zarchiwizowana po przełączeniu otrzymuje oryginał.
- **Brakujący oryginał jest logowany jako błąd.** Gdy przechwycenie zostanie odrzucone (wiadomość powyżej `MaxMessageSizeMb`, brak możliwości użycia przechwycenia) lub gdy zapis do skonfigurowanego backendu zakończy się niepowodzeniem, dziennik zawiera błąd z identyfikatorem e-maila i przyczyną. E-mail pozostaje w archiwum bez oryginału; nie ma automatycznego uzupełnienia wstecznego ani ponownej próby.
- **Strona szczegółów oznacza brakujący oryginał.** W przypadku `RawMessages:Enabled` strona szczegółów wyświetla powiadomienie nad nagłówkami. Pyta ona backend składowania, więc zniknięty plik w systemie plików również zostaje oznaczony. Lista e-maili nie posiada odznak dla każdego wiersza; zajmowałoby to zbyt dużo miejsca w kolumnie statusu.
- **Rekonstrukcja nie jest wiadomością.** Dla e-maili bez przechowywanego oryginału każda ścieżka pobierania zwraca odbudowaną wiadomość i informuje o tym za pomocą `X-Raw-Message-Reconstructed: true`.
- **System plików oznacza dwie jednostki kopii zapasowej.** Bazę danych i katalog wiadomości należy przywracać razem, w przeciwnym razie wiersze przetrwają bez swojej zawartości.
- **`VerifyChecksumOnRead` obciąża procesor.** Każde pobranie dużej wiadomości wiąże się z dekompresją i haszowaniem. Nie wyłączaj tej funkcji, chyba że zmierzysz problem; jest to jedyna ochrona przed cichą zmianą danych na dysku.
- **Przechowywany oryginał nie podlega procesowi deduplikacji.** Załącznik, który pojawia się w wielu e-mailach, jest przechowywany raz w magazynie załączników, ale raz dla każdego e-maila wewnątrz oryginału.
- **Usunięcie usuwa również oryginał.** E-mail usunięty przez Przechowywanie lub ręcznie zabiera ze sobą przechowywany oryginał, plik i wiersz. Nic nie jest zachowywane, jeśli Archiwum nie wymienia już danego elementu.

## 🔗 Zobacz także {#see-also}

- [CLI Commands](CLI.md#moving-stored-original-messages) - pełny proces migracji magazynu
- [Setup and Parameters](Setup.md) - wszystkie parametry konfiguracji
- [REST API](API.md#download-original-message) - punkt końcowy `/raw`
- [MCP Server](MCP.md#get_email_raw) - narzędzie `get_email_raw`
- [Backup and Restore](BackupRestore.md) - co należy wykonać jako Kopia zapasowa i Przywracanie
- [Attachment Deduplication](AttachmentDeduplication.md) - jak są przechowywane Załączniki
