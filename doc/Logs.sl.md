# 📋 Dostop do dnevnika {#access-log}

[← Nazaj na indeks dokumentacije](index.md)

## 📋 Pregled {#overview}

Ta vodič pojasnjuje funkcionalnost dnevnika dostopa v aplikaciji Mail Archiver, ki omogoča beleženje in pregledovanje uporabniških aktivnosti znotraj sistema. Ta funkcionalnost je ključna za namene nadzora, varnosti in odpravljanja napak.

## 📊 Kaj je beleženo {#what-is-logged}

Aplikacija beleži različne vrste uporabniških aktivnosti, vključno z:

1. **Prijava in odjava** - Beleženje operacij prijave in odjave
2. **Operacije iskanja** - Beleženje zahtev za iskanje e-pošte znotraj sistema
3. **Odpiranje e-pošte** - Beleženje, ko uporabniki odpirajo vsebino e-pošte
4. **Prenos e-pošte** - Beleženje, ko uporabniki prees उतovijo e-pošto
5. **Obnavljanje e-pošte** - Beleženje, ko uporabniki obnovijo arhivirano e-pošto
6. **Upravljanje s računi** - Beleženje dejanj, povezanih s računi
7. **Operacije brisanja** - Beleženje dejanj brisanja
8. **Izvoz revizijskih podatkov** - Beleženje izvajanja izvoza revizijskih podatkov (začetek in rezultat, poglejte [Audit Data Export](AuditExport.md))

## 📝 Vrste opravil in opisi {#action-types-and-descriptions}

Zabeležena opravila so razvrščena v naslednje vrste:

### Login {#login}
- **Opis**: Beleži, ko se uporabnik prijavi v sistem
- **Podrobnosti**: Ime uporabnika, časovni žig

### Logout {#logout}
- **Opis**: Beleži, ko se uporabnik odjavi iz sistema
- **Podrobnosti**: Ime uporabnika, časovni žig

### Search {#search}
- **Opis**: Beleži zahteve za iskanje znotraj e-poštnega sistema
- **Podrobnosti**: Ime uporabnika, časovni žig, parametri iskanja

### Open {#open}
- **Opis**: Beleži, ko uporabnik odpre e-pošto
- **Podrobnosti**: Ime uporabnika, časovni žig, ID e-pošte, pošiljatelj, zadeva

### Download {#download}
- **Opis**: Beleži, ko uporabniki preesutovijo e-pošto
- **Podrobnosti**: Ime uporabnika, časovni žig, ID e-pošte, pošiljatelj, zadeva

### Restore {#restore}
- **Opis**: Beleži, ko uporabniki obnovijo arhivirano e-pošto
- **Podrobnosti**: Ime uporabnika, časovni žig, ID e-pošte, pošiljatelj, zadeva

### Account {#account}
- **Opis**: Beleži dejanja, povezana z računom (ustvarjanje, sprememba itd.)
- **Podrobnosti**: Ime uporabnika, časovni žig, ID računa

### Deletion {#deletion}
- **Opis**: Beleži operacije brisanja e-pošte ali drugih virov
- **Podrobnosti**: Ime uporabnika, časovni žig, affected resource
- **Razlog za brisanje**: S `DeletionPolicy:RequireReason=true` vsako ročno brisanje zahteva razlog, ki je prikazan pod vnosom in shranjen v dnevniku dostopa
- **Opomba o skladnosti**: Operacije brisanja so beležene za namene revizije skladnosti

## 🔍 Možnosti filtriranja {#filter-options}

Stran z dnevnikom ponuja naslednje možnosti filtriranja:

1. **Date** - Filtriranje po časovnem obdobju (Od-Do)
2. **Username** - Filtriranje po določenem uporabniku (le za Admin)
3. **Action Type** - Filtriranje po določeni vrsti opravila

## 🖥️ Prikaz dnevnika {#log-display}

Dnevniki so prikazani v tabelni obliki z naslednjimi stolpci:

- **Timestamp**: Datum in čas opravila
- **Username**: Ime vključenega uporabnika
- **Type**: Vrsta opravila s kodiranjem barv
- **Information**: Dodatne podrobnosti o opravilu

Za mobilne naprave so dnevniki prikazani v obliki kartic.

## 🔐 Privodnosti dostopa {#access-permissions}

- **Uporabniki brez admin pravic**: Lahko vidijo samo svoje dnevnike
- **Admin uporabniki**: Lahko vidijo dneve vseh uporabnikov in filtrirajo po uporabniku

## 🔌 REST API {#rest-api}

Administratorji lahko berejo iste vnose prek REST API z admin API ključem:

```
GET /api/v1/logs
```

Kontejner (endpoint) podpira iste filtre kot stran (`from`, `to`, `username`, `type`) plus paginacija, in kot `deletionReason` vrača razlog za brisanje. Za podrobnosti poglejte dokumentacijo [REST API](API.md#access-logs).

## 📤 Audit Data Export {#audit-data-export}

Admini lahko odpirajo namensko stran [Audit Data Export](AuditExport.md) neposredno iz strani z dnevniki. Ta ustvari pakete masovnih tabelnih podatkov (INDEX.XML + CSV) iz arhive za zunanje revizijske orodje. Vsak izveden izvoz zapiše dva vposa v dnevnik dostopa vrste **Audit Data Export** (začetek in rezultat), ki so na strani z dnevnikom na voljo za seznam in filtriranje, kot so vsi ostali vposi.

Za podrobnosti poglejte [vodič Audit Data Export](AuditExport.md).
