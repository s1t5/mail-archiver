# 📋 Access Log {#access-log}

[← Visszamenő a Dokumentáció Indexhez](index.md)

## 📋 Overview {#overview}

Ez a útmutató a Mail Archiver alkalmazás hozzáférési napló (access log) funkcióját mutatja be, amely lehetővé teszi a rendszeren belüli felhasználói tevékenységek rögzítését és megtekintését. Ez a funkcióalapvető a megfigyelés, a biztonság és a hibakeresés (debugging) céljából.

## 📊 What is Logged {#what-is-logged}

Az alkalmazás különböző típusú felhasználói tevékenységeket rögzít, többek között:

1. **Login and Logout** - Bejelentkezési és kijelentkezési műveletek rögzítése
2. **Search Operations** - Az e-mail keresési kérések rögzítése a rendszeren belül
3. **Email Opening** - Rögzítés, amikor a felhasználók megnyitják az e-mail tartalmat
4. **Email Downloading** - Rögzítés, amikor a felhasználók letöltik az e-maileket
5. **Email Restoration** - Rögzítés, amikor a felhasználók visszaállítják a archivált e-maileket
6. **Account Management** - A fiókkal kapcsolatos műveletek rögzítése
7. **Deletion Operations** - Törlési műveletek rögzítése
8. **Audit Data Export** - Az audit adatexport futtatások rögzítése (indítás és eredmény, see [Audit Data Export](AuditExport.md))

## 📝 Action Types and Descriptions {#action-types-and-descriptions}

A rögzített műveletek a következő típusokba vannak kategorizálva:

### Login {#login}
- **Description**: Rögzíti, amikor egy felhasználó bejelentkezik a rendszerbe
- **Details**: Username, timestamp

### Logout {#logout}
- **Description**: Rögzíti, amikor egy felhasználó kijelentkezik a rendszerből
- **Details**: Username, timestamp

### Search {#search}
- **Description**: Rögzíti az e-mail rendszeren belüli keresési kéréseket
- **Details**: Username, timestamp, search parameters

### Open {#open}
- **Description**: Rögzíti, amikor egy felhasználó megnyit egy e-mailt
- **Details**: Username, timestamp, email ID, sender, subject

### Download {#download}
- **Description**: Rögzíti, amikor a felhasználók letöltik az e-maileket
- **Details**: Username, timestamp, email ID, sender, subject

### Restore {#restore}
- **Description**: Rögzíti, amikor a felhasználók visszaállítják az archivált e-maileket
- **Details**: Username, timestamp, email ID, sender, subject

### Account {#account}
- **Description**: Rögzíti a fiókkal kapcsolatos műveleteket ( létrehozás, módosítás stb.)
- **Details**: Username, timestamp, account ID

### Deletion {#deletion}
- **Description**: Rögzíti az e-mailek vagy más erőforrások törlési műveleteit
- **Details**: Username, timestamp, affected resource
- **Deletion reason**: A `DeletionPolicy:RequireReason=true` segítségével minden manuális törléshez szükség van indoklásba, amely a bejegyzés alatt jelenik meg és a hozzáférési naplóban tárolódik
- **Compliance Note**: A törlési műveleteket a megfelelőségi auditálási célokból rögzítik

## 🔍 Filter Options {#filter-options}

A naplózási oldal a következő szűrési lehetőségeket kínálja:

1. **Date** - Szűrés időintervallum szerint (From-To)
2. **Username** - Szűrés konkrét felhasználó szerint (csak Admin számára)
3. **Action Type** - Szűrés konkrét művelet típusa szerint

## 🖥️ Log Display {#log-display}

A naplók táblázatos formátumban jelennek meg a következő oszlopokkal:

- **Timestamp**: A művelet dátuma és időpontja
- **Username**: Az érintett felhasználó neve
- **Type**: A művelet típusa színkódolással
- **Information**: További részletek a műveletről

Mobil eszközök esetén a naplók kártyaformátumban jelennek meg.

## 🔐 Access Permissions {#access-permissions}

- **Non-admin users**: Csak a saját naplóit tekinthet meg
- **Admin users**: Minden felhasználó naplóját megtekinthet és felhasználó szerint szűrhet

## 🔌 REST API {#rest-api}

A rendszergazdák az admin API kulcs segítségével a REST API-n keresztül is ugyanazokat a bejegyzéseket olvashatják:

```
GET /api/v1/logs
```

A végpont támogatja ugyanazokat a szűrőket, mint az oldal (`from`, `to`, `username`, `type`), valamint a paginációt, és a törlés okát `deletionReason` formátumban adja vissza. Részletekért tekintse meg a [REST API](API.md#access-logs) dokumentációt.

## 📤 Audit Data Export {#audit-data-export}

A rendszergazdák a Naplók oldalról közvetlenül megnyithatják a dedikált [Audit Data Export](AuditExport.md) oldalt. Ez táblázatos tömegadat csomagokat (INDEX.XML + CSV) generál az archívumból külső audit eszközök számára. Minden export futtatás két, a **Audit Data Export** típusú naplózási bejegyzést ír (indítás és eredmény), amelyek a Naplók oldalon, mint minden egyéb bejegyzés, listázhatók és szűrhetők.

Részletekért tekintse meg az [Audit Data Export guide](AuditExport.md) dokumentációt.
