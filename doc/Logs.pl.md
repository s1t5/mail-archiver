# 📋 Dziennik dostępu {#access-log}

[← Wróć do Indeksu Dokumentacji](index.md)

## 📋 Przegląd {#overview}

Niniejszy przewodnik wyjaśnia funkcjonalność dziennika dostępu w aplikacji Mail Archiver, która umożliwia logowanie i przeglądanie aktywności użytkowników w systemie. Funkcjonalność ta jest kluczowa w celach monitorowania, bezpieczeństwa oraz debugowania.

## 📊 Co jest logowane {#what-is-logged}

Aplikacja loguje różne rodzaje aktywności użytkowników, w tym:

1. **Logowanie i wylogowanie** – logowanie operacji logowania i wylogowania
2. **Operacje wyszukiwania** – logowanie żądań wyszukiwania e-maili w systemie
3. **Otwieranie e-maili** – logowanie, gdy użytkownicy otwierają treść e-maili
4. **Pobieranie e-maili** – logowanie, gdy użytkownicy pobierają e-maile
5. **Przywracanie e-maili** – logowanie, gdy użytkownicy przywracają zarchiwizowane e-maile
6. **Zarządzanie kontem** – logowanie działań związanych z kontem
7. **Operacje usuwania** – logowanie działań usuwania
8. **Eksport danych audytowych** – logowanie uruchomień eksportu danych audytowych (początek i wynik, patrz [Audit Data Export](AuditExport.md))

## 📝 Typy działań i opisy {#action-types-and-descriptions}

Logowane działania są podzielone na następujące typy:

### Login {#login}
- **Opis**: Loguje, gdy użytkownik loguje się do systemu
- **Szczegóły**: Nazwa użytkownika, znacznik czasu

### Logout {#logout}
- **Opis**: Loguje, gdy użytkownik wylogowuje się z systemu
- **Szczegóły**: Nazwa użytkownika, znacznik czasu

### Search {#search}
- **Opis**: Loguje żądania wyszukiwania w systemie e-mail
- **Szczegóły**: Nazwa użytkownika, znacznik czasu, parametry wyszukiwania

### Open {#open}
- **Opis**: Loguje, gdy użytkownik otwiera e-mail
- **Szczegóły**: Nazwa użytkownika, znacznik czasu, ID e-maila, nadawca, temat

### Download {#download}
- **Opis**: Loguje, gdy użytkownicy pobierają e-maile
- **Szczegóły**: Nazwa użytkownika, znacznik czasu, ID e-maila, nadawca, temat

### Restore {#restore}
- **Opis**: Loguje, gdy użytkownicy przywracają zarchiwizowane e-maile
- **Szczegóły**: Nazwa użytkownika, znacznik czasu, ID e-maila, nadawca, temat

### Account {#account}
- **Opis**: Loguje działania związane z kontem (tworzenie, modyfikacja itp.)
- **Szczegóły**: Nazwa użytkownika, znacznik czasu, ID konta

### Deletion {#deletion}
- **Opis**: Loguje operacje usuwania e-maili lub innych zasobów
- **Szczegóły**: Nazwa użytkownika, znacznik czasu, dotknięty zasób
- **Powód usunięcia**: Z `DeletionPolicy:RequireReason=true` każde manualne usunięcie wymaga podania powodu, który jest wyświetlany poniżej wpisu i przechowywany w dzienniku dostępu
- **Uwaga dot. zgodności**: Operacje usuwania są logowane w celach audytu zgodności

## 🔍 Opcje filtrowania {#filter-options}

Strona dziennika oferuje następujące opcje filtrowania:

1. **Data** – Filtrowanie według zakresu dat (Od-Do)
2. **Username** – Filtrowanie według konkretnego użytkownika (tylko dla Admina)
3. **Action Type** – Filtrowanie według konkretnego typu działania

## 🖥️ Wyświetlanie dziennika {#log-display}

Dzienniki są wyświetlane w formacie tabeli z następującymi kolumnami:

- **Timestamp**: Data i godzina działania
- **Username**: Nazwa zaangażowanego użytkownika
- **Type**: Typ działania z kodowaniem kolorystycznym
- **Information**: Dodatkowe szczegóły dotyczące działania

Na urządzeniach mobilnych dzienniki są wyświetlane w formacie kart.

## 🔐 Uprawnienia dostępu {#access-permissions}

- **Użytkownicy bez uprawnień admina**: Mogą widzieć tylko własne dzienniki
- **Użytkownicy z uprawnieniami admina**: Mogą widzieć dzienniki wszystkich użytkowników i filtrować według użytkownika

## 🔌 REST API {#rest-api}

Administratorzy mogą odczytywać te same wpisy za pośrednictwem REST API przy użyciu klucza API admina:

```
GET /api/v1/logs
```

Punkt końcowy obsługuje te same filtry co strona (`from`, `to`, `username`, `type`) plus stronicowanie i zwraca powód usunięcia jako `deletionReason`. Szczegóły znajdują się w dokumentacji [REST API](API.md#access-logs).

## 📤 Eksport danych audytowych {#audit-data-export}

Administratorzy mogą otworzyć dedykowaną stronę [Audit Data Export](AuditExport.md) bezpośrednio ze strony Dzienników. Tworzy ona pakietów masowych danych tabelarycznych (INDEX.XML + CSV) z Archiwum dla zewnętrznych narzędzi audytowych. Każde uruchomienie eksportu zapisuje dwa wpisy w dzienniku dostępu typu **Audit Data Export** (początek i wynik), które są wymienione i możliwe do przefiltrowania na stronie Dzienników, podobnie jak wszystkie inne wpisy.

Szczegóły znajdują się w [przewodniku Audit Data Export](AuditExport.md).
