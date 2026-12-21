# 📧 Original Message Storage {#original-message-storage}

[← Back to Documentation Index](index.md)

## 📋 Overview {#overview}

Domyślnie Archiwum przechowuje **przetworzone części** wiadomości e-mail: nagłówki, tekst i treść HTML, załączniki. Wyeksportowany `.eml` jest odbudowywany z tych pól.

To wystarczy, aby przeczytać wiadomość e-mail, ale nie jest to wiadomość **w takiej, w jakiej została odebrana**. Kodowania transferu, granice MIME i zawijanie nagłówków różnią się od oryginału, więc odbudowana wiadomość nie weryfikuje już swojego podpisu DKIM, a skanery spamu oceniają ją inaczej.

Gdy przechowywanie oryginalnej wiadomości jest włączone, Archiwum przechowuje pełną wiadomość w takiej, w jakiej dotarła, obok przetworzonych pól. Przechowywany oryginał to coś, co Archiwum może udowodnić jako dostarczone.

| | Tylko przetworzone pola | Z przechowywanym oryginałem |
| --- | --- | --- |
| Nagłówki, treść, załączniki | ✅ | ✅ |
| Wiadomość identyczna bajt po bajcie | ❌ | ✅ |
| Weryfikacja podpisu DKIM | ❌ | ✅ |
| Zastosowanie kryminalistyczne (sąd, audyt) | ograniczone | ✅ |

## 🎯 Gdzie serwowana jest oryginał {#where-the-original-is-served}

Po zapisaniu, oryginał jest zwracany wszędzie tam, gdzie oczekuje się kompletnej wiadomości:

| Miejsce | Co się dzieje |
| --- | --- |
| Przycisk **Export EML** na stronie szczegółów e-mail | Serwuje zapisany oryginał, jeśli istnieje; w przeciwnym razie przechodzi do rekonstrukcji dla wiadomości zarchiwizowanych bez oryginału. |
| **Restore to a mailbox** | Dołącza zapisany oryginał, jeśli istnieje; w przeciwnym razie przechodzi do rekonstrukcji dla wiadomości zarchiwizowanych bez oryginału. |
| `GET /api/v1/emails/{id}/raw` | Pobieranie przez REST API, patrz [REST API guide](API.md#download-original-message). |
| `get_email_raw` | Narzędzie MCP, patrz [MCP guide](MCP.md#get_email_raw). |

Odpowiedź informuje, jaką formę otrzymałeś, dzięki czemu wywołujący może odróżnić prawdziwy oryginał od rekonstrukcji bez sprawdzania bajtów:

| Sygnał | Znaczenie |
| --- | --- |
| `X-Raw-Message-Source: imap` | Dokładna kopia z serwera IMAP (`BODY[]` tak jak dostarczona). |
| `X-Raw-Message-Source: graph` | Dokładna kopia, zawartość MIME zwrócona przez Exchange. |
| `X-Raw-Message-Source: eml-file` | Dokładna kopia, zawartość zaimportowanego pliku `.eml`. |
| `X-Raw-Message-Source: smtp` | Dokładna kopia bajtów SMTP `DATA` odebranych przez listener [SMTP ingest](SmtpIngest.md). |
| `X-Raw-Message-Source: serialized` | Przeanalizowana wiadomość zapisana ponownie. Identyczna, z wyjątkiem zakończeń linii CRLF (import MBox, pobieranie podczas IMAP recovery fetch). |
| `X-Raw-Message-Sha256` | SHA-256 zapisanego oryginału. |
| `X-Raw-Message-Reconstructed: true` | Brak zapisanego oryginału; wiadomość została odbudowana. Brak nagłówka sumy kontrolnej. |
| `X-Raw-Message-Storage` | Backend, z którego odczytano oryginał (`postgres` lub `filesystem`). |

Nazwa pliku również to wskazuje: `email-{id}-original-...eml` dla zapisanego oryginału, `email-{id}-...eml` dla rekonstrukcji.

W przypadku gdy zapisany oryginał **nie przejdzie weryfikacji sumy kontrolnej**, eksport i przywracanie zostają odrzucone z komunikatem o błędzie. Zwrócenie zamiast tego rekonstrukcji ukryłoby fakt, że archiwalna kopia została zmieniona, a tego Archiwum nigdy nie może robić.

Przywracanie odczytuje zapisany oryginał i dołącza go za pośrednictwem klienta dostawcy, dzięki czemu Skrzynka pocztowa otrzymuje oryginalne nagłówki i strukturę MIME. W IMAP klient ponownie serializuje wiadomość, więc dokładny strumień bajtów nie jest gwarantowany w transmisji. W Microsoft 365 archiwalne bajty przesyłane są bez zmian, ponieważ Graph akceptuje wiadomość w formie MIME. Sama archiwalna kopia nigdy nie jest modyfikowana.

## ⚙️ Ustawienia {#settings}

Wszystkie ustawienia znajdują się w sekcji `RawMessages` lub jako zmienne środowiskowe z prefiksem `RawMessages__`.

| Ustawienie | Domyślne | Opis |
| --- | --- | --- |
| `RawMessages:Enabled` | `false` | Przechowuj oryginalną wiadomość każdego nowo zarchiwizowanego e-maila. E-maile zarchiwizowane przed włączeniem tej opcji nie posiadają oryginału. |
| `RawMessages:MaxMessageSizeMb` | `50` | Wiadomości większe niż ta wartość są archiwizowane bez oryginału. `0` = brak limitu. |
| `RawMessages:IncludeGraph` | `true` | Przechowuj również oryginał dla kont Microsoft 365 (Graph). Kosztuje to jedno dodatkowe żądanie Graph na wiadomość, co obciąża budżet ograniczania liczby żądań (throttling). |
| `RawMessages:Storage` | `postgres` | Miejsce przechowywania bajtów wiadomości: `postgres` (w bazie danych) lub `filesystem` (plik gzip obok Archiwum). Zobacz [Storage backend](#storage-backend). |
| `RawMessages:FileSystem:BasePath` | `RawMessages` | Katalog, do którego zapisywane są pliki wiadomości, względem głównego katalogu zawartości aplikacji. Skieruj to na zamontowany wolumen w Dockerze. |
| `RawMessages:FileSystem:ShardDepth` | `2` | Liczba dwuznakowych poziomów katalogów, na które rozłożony jest identyfikator e-maila. `2` daje 10 000 katalogów, `0` jest płaski. Pozwala to utrzymać niską liczbę plików w katalogu w przypadku dużych Archiwów. |
| `RawMessages:FileSystem:VerifyChecksumOnRead` | `true` | Ponownie obliczaj SHA-256 pliku przy każdym pobieraniu i porównuj go z sumą kontrolną zapisaną w momencie archiwizacji. Niezgodność powoduje błąd pobierania z kodem HTTP 500 zamiast serwowania zmienionych bajtów. |

### Rozmiar {#sizing}

Przechowywanie rośnie mniej więcej o rozmiar każdej wiadomości wraz z jej załącznikami, po kompresji gzip. Załączniki **nie** podlegają procesowi Deduplikacja wewnątrz przechowywanego oryginału, więc e-mail z dużym załącznikiem kosztuje dwa razy tyle, co to załącznik: raz w zdeduplikowanym magazynie załączników i raz wewnątrz oryginału. Należy planować rozmiar bazy danych na poziomie około **dwukrotnie** większym niż w przypadku Archiwum bez oryginałów.

Włączenie tego ustawienia nie uzupełnia istniejących wiadomości. Tylko nowo archiwizowane e-maile otrzymują oryginał.

## 💾 Storage backend {#storage-backend}

Ustawienie `Storage` decyduje o tym, gdzie znajdują się bajty. **Wiersz metadanych zawsze pozostaje w
bazie danych**, niezależnie od skonfigurowanego backendu, i przechowuje SHA-256, rozmiar, źródło przechwycenia oraz (dla plików) ścieżkę względną. Ten wiersz pozwala Archiwum udowodnić, co powinna
zawierać przechowywana wiadomość.

### postgres (default) {#postgres-default}

Skompresowana wiadomość znajduje się w kolumnie `Content` `mail_archiver."RawMessages"`.
Jest to zachowanie, które Archiwum miało zawsze i które nie wymaga dodatkowego wolumenu.

Wybierz tę opcję, gdy baza danych jest już Twoją jednostką do kopii zapasowej i chcesz mieć jedną rzecz do
wykonania operacji kopia zapasowa i przywracanie.

### filesystem {#filesystem}

Wiadomość jest zapisywana w `{BasePath}/{xx}/{yy}/{id}.eml.gz`, gdzie `xx`/`yy` są pochodne od identyfikatora e-mail. Wiersz w bazie danych przechowuje tylko metadane.

Wybierz tę opcję, gdy Archiwum jest na tyle duże, że oryginały dominowałyby nad rozmiarem bazy danych, lub gdy chcesz umieścić pliki wiadomości na tańszym lub oddzielnym magazynie danych.

!!! danger "Mount a volume in Docker" {#anchor}
    Domyślny `BasePath` (`RawMessages`) rozwiązuje się do `/app/RawMessages` **wewnątrz
    kontenera**. Bez bind mount ten katalog należy do warstwy zapisywalnej kontenera, więc każdy ponownie utworzony kontener – w tym `docker compose down && docker compose
    up -d`, aktualizacja obrazu lub restart hosta z warstwą efemeryczną – zabiera ze sobą każdy przechowywany
    oryginał, podczas gdy wiersze w bazie danych przetrwają.

    Zawsze montuj katalog na hoście podczas używania backendu filesystem:

    ```yaml
    services:
      mailarchive-app:
        volumes:
          - ./raw-messages:/app/RawMessages
    ```

    Ścieżka hosta (tutaj `./raw-messages`) to jest to, co wykonujesz jako kopia zapasowa. Ścieżka kontenera musi
    zgadzać się z `RawMessages:FileSystem:BasePath` lub należy ustawić `RawMessages:FileSystem:BasePath` na
    punkt montowania, który wybrałeś. Jeśli przeniesiesz montowanie, spraw, aby `BasePath` nadal na nie wskazywało:
    przechowywane wartości `StoragePath` są względne, więc będą nadal rozwiązywane.

### Switching backends {#switching-backends}

Odczyty podążają za magazynem zapisanym w każdym wierszu, a nie za skonfigurowanym ustawieniem. Po
zmianie `Storage`, wcześniej zarchiwizowane wiadomości pozostają dostępne do pobrania z miejsca, w którym się znajdują.
Ustawienie wpływa tylko na **nowo** archiwizowane poczta.

Aby przenieść to, co jest już przechowywane, uruchom migrację magazynu. Pełną dokumentację znajdziesz w
[CLI commands](CLI.md#moving-stored-original-messages):

```bash
# database -> filesystem
docker compose exec mailarchiver dotnet MailArchiver.dll \
  --migrate-raw-storage --from postgres --to filesystem

# filesystem -> database
docker compose exec mailarchiver dotnet MailArchiver.dll \
  --migrate-raw-storage --from filesystem --to postgres
```

Co gwarantuje migracja:

- Każda wiadomość jest weryfikowana pod kątem zapisanego sumy kontrolnej przed skopiowaniem. Wiadomość,
  która zakończy się niepowodzeniem, zostaje tam, gdzie była, i zostaje zgłoszona: uszkodzony oryginał nigdy nie jest propagowany, a
  jego jedyna pozostała kopia nigdy nie zostaje usunięta.
- Plik jest usuwany dopiero po zatwierdzeniu transakcji bazy danych, która go przeniosła, więc przerwane
  uruchomienie nie może spowodować utraty jedynej kopii.
- Proces można wznowić. Praca jest wybierana przez kolumnę `StorageType`, więc ponowne uruchomienie
  polecenia kontynuuje pracę z tym, co wciąż jest zaległe.
- Kod wyjścia to `1`, jeśli jakakolwiek wiadomość zakończyła się niepowodzeniem, `0` w przeciwnym razie.

Migracja nie jest wymagana do działania Archiwum. Jest ona potrzebna tylko do przeniesienia istniejących
bajtów do innego backendu.

## 🛟 Kopia zapasowa i przywracanie {#backup-and-restore}

=== "postgres backend"
    Nic więcej. Oryginały są częścią bazy danych i są objęte normalnym zrzutem, patrz [Kopia zapasowa i przywracanie](BackupRestore.md).

=== "filesystem backend"
    Wykonaj kopię zapasową katalogu `BasePath` **wraz z** zrzutem bazy danych.

    Przywracanie bazy danych bez plików pozostawia Archiwum z wierszami, których zawartość nie może być udostępniana. Pobieranie zwraca wtedy błąd HTTP 404 zamiast zwracać błędne dane, a same e-maile pozostają czytelne z ich przetworzonych pól.

## 🗑️ Usuwanie wiadomości e-mail {#deleting-an-email}

Usuwanie wiadomości e-mail usuwa wraz z nią oryginał: reguły Przechowywania, ręczne usuwanie pojedyncze i masowe oraz usuwanie całego elementu Konto usuwają plik jako część tej samej operacji. W przypadku backendu `postgres` nie trzeba robić nic dodatkowego, ponieważ bajty przemieszczają się wewnątrz wiersza, który kaskadowo jest usuwany.

Plik jest usuwany **po** zatwierdzeniu wiersza wiadomości e-mail, nigdy przed. Te dwa kroki nie mogą być jedną transakcją, ponieważ plik nie jest częścią transakcji bazy danych, więc jeden z nich musi nastąpić jako drugi. Ta kolejność jest bezpieczna: usunięcie, które zakończy się niepowodzeniem lub zostanie wycofane, na przykład na zablokowanym rekordzie, pozostawia oryginał nietknięty, a awaria między dwoma krokami pozostawia plik bez wiersza, który poniższe czyszczenie odzyskuje. Inna kolejność zniszczyłaby oryginał wiadomości e-mail, która wciąż istnieje.

**Osierocone pliki są zbierane.** Wszystko, co przeszło niezauważone, w tym pliki pozostawione przez usunięcia sprzed istnienia tego czyszczenia, jest usuwane przez okresowe czyszczenie `BasePath`, które porównuje każdy plik z wierszami i usuwa te, do których żadna wiadomość e-mail nie odwołuje:

| Ustawienie | Domyślne | Znaczenie |
| --- | --- | --- |
| `RawMessages__FileSystem__OrphanCleanupEnabled` | `true` | Włącz lub wyłącz czyszczenie |
| `RawMessages__FileSystem__OrphanCleanupIntervalHours` | `24` | Jak często jest uruchamiane |
| `RawMessages__FileSystem__OrphanCleanupGraceHours` | `24` | Pliki młodsze od tej wartości nigdy nie są dotykane |
| `RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds` | `300` | Opóźnienie przed pierwszym uruchomieniem, aby najpierw zakończyła się oczekująca migracja pamięci masowej |

Okres karencji sprawia, że czyszczenie jest bezpieczne: import zapisuje plik przed zatwierdzeniem wiersza, który na niego wskazuje, a plik zapisany przed chwilą nie może zostać pomylony z osieroconym. Pliki `.tmp` zapisane w połowie w wyniku przerwanego zapisu są zbierane na podstawie tej samej reguły. W przypadku backendu `postgres` czyszczenie nie robi nic i nawet nie przeszukuje katalogu.

## 🔍 Weryfikacja Archiwum {#verifying-an-archive}

Suma kontrolna zarejestrowana w czasie tworzenia Archiwum umożliwia przeprowadzenie weryfikacji.

- **Podczas pobierania** (`VerifyChecksumOnRead=true`, domyślnie) plik jest hashowany i
  porównywany. W przypadku niezgodności pobieranie zostaje odrzucone z błędem HTTP 500.
- **Podczas migracji pamięci masowej** każda wiadomość jest weryfikowana przed skopiowaniem, w obu
  kierunkach.

Ponieważ wiersz metadanych znajduje się w bazie danych, a bajty mogą znajdować się na dysku, porównanie sum kontrolnych jest jedynym sposobem na zauważenie, że plik został zmieniony poza aplikacją.

## ⚠️ Rzeczy, o których należy wiedzieć {#things-to-know}

- **Włączenie nie powoduje uzupełnienia danych historycznych.** Tylko wiadomości zarchiwizowane po przełączeniu otrzymują oryginał.
- **Brakujący oryginał jest logowany jako błąd.** Gdy przechwycenie zostanie odrzucone (wiadomość powyżej `MaxMessageSizeMb`, brak użytecznego przechwycenia) lub gdy zapis do skonfigurowanego backendu zakończy się niepowodzeniem, dziennik zawiera błąd z identyfikatorem e-mail i przyczyną. E-mail pozostaje w Archiwum bez swojego oryginału; nie ma automatycznego uzupełniania ani ponawiania prób.
- **Strona szczegółów oznacza brakujący oryginał.** Przy `RawMessages:Enabled` strona szczegółów wyświetla powiadomienie nad nagłówkami. Pyta ona backend pamięci masowej, więc plik z systemu plików, który zniknął, również zostanie oznaczony. Lista e-maili nie posiada odznak w poszczególnych wierszach; zajęłoby to zbyt dużo miejsca w kolumnie statusu.
- **Rekonstrukcja nie jest wiadomością.** W przypadku wiadomości e-mail bez zapisanego oryginału każda ścieżka pobierania zwraca odbudowaną wiadomość i informuje o tym za pomocą `X-Raw-Message-Reconstructed: true`.
- **System plików oznacza dwie jednostki kopii zapasowej.** Bazę danych i katalog wiadomości należy przywracać razem, w przeciwnym razie wiersze przetrwają bez swojej zawartości.
- **`VerifyChecksumOnRead` obciąża procesor.** Każde pobranie dużej wiadomości wiąże się z jej dekompresją i haszowaniem. Nie wyłączaj tej funkcji, chyba że zmierzysz problem; jest to jedyna ochrona przed cichą modyfikacją na dysku.
- **Zapisany oryginał nie podlega deduplikacji.** Załącznik, który pojawia się w wielu wiadomościach e-mail, jest przechowywany raz w magazynie załączników, ale raz dla każdej wiadomości wewnątrz oryginału.
- **Usunięcie usuwa również oryginał.** E-mail usunięty przez Przechowywanie lub ręcznie zabiera ze sobą swój zapisany oryginał, plik i wiersz. Nic nie jest zachowywane, jeśli Archiwum nie wymienia już danej wiadomości.

## 🔗 Zobacz także {#see-also}

- [CLI Commands](CLI.md#moving-stored-original-messages) - pełny proces migracji Archiwum
- [Setup and Parameters](Setup.md) - wszystkie parametry konfiguracji
- [REST API](API.md#download-original-message) - punkt końcowy `/raw`
- [MCP Server](MCP.md#get_email_raw) - narzędzie `get_email_raw`
- [Backup and Restore](BackupRestore.md) - co wykonać jako Kopia zapasowa i Przywracanie
- [Attachment Deduplication](AttachmentDeduplication.md) - jak przechowywane są Załączniki i Deduplikacja
