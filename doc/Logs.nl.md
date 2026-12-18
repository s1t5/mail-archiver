# 📋 Access Log {#access-log}

[← Terug naar de documentatie-index](index.md)

## 📋 Overzicht {#overview}

Deze gids legt de functionaliteit van het auditlogboek uit in de Mail Archiver-applicatie, waarmee het loggen en bekijken van gebruikersactiviteiten binnen het systeem mogelijk is. Deze functionaliteit is cruciaal voor monitoring, beveiliging en debugdoeleinden.

## 📊 Wat er wordt gelogd {#what-is-logged}

De applicatie logt verschillende soorten gebruikersactiviteiten, waaronder:

1. **Login en Logout** - Loggen van login- en logout-bewerkingen
2. **Zoekacties** - Loggen van zoekopdrachten naar e-mail binnen het systeem
3. **E-mail openen** - Loggen wanneer gebruikers e-mailinhoud openen
4. **E-mail downloaden** - Loggen wanneer gebruikers e-mails downloaden
5. **E-mail Herstel** - Loggen wanneer gebruikers gearchiveerde e-mails herstellen
6. **Accountbeheer** - Loggen van accountgerelateerde acties
7. **Verwijderacties** - Loggen van verwijderacties
8. **Audit Data Export** - Loggen van runs voor de export van auditgegevens (start en resultaat, zie [Audit Data Export](AuditExport.md))

## 📝 Actietypes en beschrijvingen {#action-types-and-descriptions}

De gelogde acties zijn onderverdeeld in de volgende types:

### Login {#login}
- **Beschrijving**: Logt wanneer een gebruiker inlogt in het systeem
- **Details**: Gebruikersnaam, tijdstempel

### Logout {#logout}
- **Beschrijving**: Logt wanneer een gebruiker uit het systeem logt
- **Details**: Gebruikersnaam, tijdstempel

### Search {#search}
- **Beschrijving**: Logt zoekopdrachten binnen het e-mailsysteem
- **Details**: Gebruikersnaam, tijdstempel, zoekparameters

### Open {#open}
- **Beschrijving**: Logt wanneer een gebruiker een e-mail opent
- **Details**: Gebruikersnaam, tijdstempel, e-mail ID, afzender, onderwerp

### Download {#download}
- **Beschrijving**: Logt wanneer gebruikers e-mails downloaden
- **Details**: Gebruikersnaam, tijdstempel, e-mail ID, afzender, onderwerp

### Restore {#restore}
- **Beschrijving**: Logt wanneer gebruikers gearchiveerde e-mails herstellen
- **Details**: Gebruikersnaam, tijdstempel, e-mail ID, afzender, onderwerp

### Account {#account}
- **Beschrijving**: Logt accountgerelateerde acties (creatie, wijziging, etc.)
- **Details**: Gebruikersnaam, tijdstempel, account ID

### Deletion {#deletion}
- **Beschrijving**: Logt verwijderacties op e-mails of andere resources
- **Details**: Gebruikersnaam, tijdstempel, getroffen resource
- **Verwijderreden**: Met `DeletionPolicy:RequireReason=true` vereist elke handmatige verwijdering een reden, die onder de vermelding wordt getoond en in het auditlogboek wordt opgeslagen
- **Compliance opmerking**: Verwijderacties worden gelogd voor compliance-auditdoeleinden

## 🔍 Filteropties {#filter-options}

De logpagina biedt de volgende filteropties:

1. **Datum** - Filteren op datumreeks (Van-Tot)
2. **Gebruikersnaam** - Filteren op specifieke gebruiker (alleen Admin)
3. **Actietype** - Filteren op specifiek actietype

## 🖥️ Weergave van het logboek {#log-display}

Logs worden weergegeven in een tabelformaat met de volgende kolommen:

- **Timestamp**: Datum en tijd van de actie
- **Username**: Naam van de betrokken gebruiker
- **Type**: Type actie met kleurcodering
- **Information**: Aanvullende details over de actie

Voor mobiele apparaten worden logs weergegeven in kaartformaat.

## 🔐 Toegangsmachtigingen {#access-permissions}

- **Niet-admin gebruikers**: Kunnen alleen hun eigen logs bekijken
- **Admin gebruikers**: Kunnen logs van alle gebruikers bekijken en filteren op gebruiker

## 🔌 REST API {#rest-api}

Beheerders kunnen dezelfde vermeldingen lezen via de REST API met een admin API-sleutel:

```
GET /api/v1/logs
```

Het eindpunt ondersteunt dezelfde filters als de pagina (`from`, `to`, `username`, `type`) plus paginering, en geeft de verwijderreden terug als `deletionReason`. Zie de [REST API](API.md#access-logs) documentatie voor details.

## 📤 Audit Data Export {#audit-data-export}

Beheerders kunnen de specifieke [Audit Data Export](AuditExport.md) pagina direct openen vanuit de Logs-pagina. Deze maakt tabelvormige massadata-pakketten (INDEX.XML + CSV) aan vanuit het Archief voor externe audittools. Elke exportrun schrijft twee auditlogboekvermeldingen van het type **Audit Data Export** (start en resultaat), die worden opgesomd en filterbaar zijn op de Logs-pagina, net als alle andere vermeldingen.

Zie voor details de [Audit Data Export gids](AuditExport.md).
