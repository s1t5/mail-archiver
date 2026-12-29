# 📋 Access Log {#access-log}

[← Back to Documentation Index](index.md)

## 📋 Overview {#overview}

В данном руководстве объясняется функциональность журнала доступа (access log) в приложении Mail Archiver, которая позволяет регистрировать и просматривать действия пользователей в системе. Эта функциональность имеет решающее значение для целей мониторинга, безопасности и отладки.

## 📊 What is Logged {#what-is-logged}

Приложение регистрирует различные типы действий пользователей, включая:

1. **Login and Logout** — Регистрация операций входа и выхода из системы
2. **Search Operations** — Регистрация запросов на поиск электронной почты в системе
3. **Email Opening** — Регистрация случаев, когда пользователи открывают содержимое электронных писем
4. **Email Downloading** — Регистрация случаев, когда пользователи скачивают электронные письма
5. **Email Restoration** — Регистрация случаев, когда пользователи восстанавливают архивные электронные письма
6. **Account Management** — Регистрация действий, связанных с учетными записями
7. **Deletion Operations** — Регистрация действий по удалению
8. **Audit Data Export** — Регистрация запусков экспорта аудиторских данных (начало и результат, см. [Audit Data Export](AuditExport.md))

## 📝 Action Types and Descriptions {#action-types-and-descriptions}

Регистрируемые действия разделены на следующие типы:

### Login {#login}
- **Description**: Регистрирует, когда пользователь входит в систему
- **Details**: Username, timestamp

### Logout {#logout}
- **Description**: Регистрирует, когда пользователь выходит из системы
- **Details**: Username, timestamp

### Search {#search}
- **Description**: Регистрирует поисковые запросы в системе электронной почты
- **Details**: Username, timestamp, search parameters

### Open {#open}
- **Description**: Регистрирует, когда пользователь открывает электронное письмо
- **Details**: Username, timestamp, email ID, sender, subject

### Download {#download}
- **Description**: Регистрирует, когда пользователи скачивают электронные письма
- **Details**: Username, timestamp, email ID, sender, subject

### Restore {#restore}
- **Description**: Регистрирует, когда пользователи восстанавливают архивные электронные письма
- **Details**: Username, timestamp, email ID, sender, subject

### Account {#account}
- **Description**: Регистрирует действия, связанные с учетными записями (создание, изменение и т. д.)
- **Details**: Username, timestamp, account ID

### Deletion {#deletion}
- **Description**: Регистрирует операции удаления электронных писем или других ресурсов
- **Details**: Username, timestamp, affected resource
- **Deletion reason**: С `DeletionPolicy:RequireReason=true` каждое ручное удаление требует указания причины, которая отображается под записью и сохраняется в журнале доступа
- **Compliance Note**: Операции удаления регистрируются для целей аудита соответствия (compliance auditing)

## 🔍 Filter Options {#filter-options}

Страница журнала предлагает следующие параметры фильтрации:

1. **Date** — Фильтрация по диапазону дат (От-До)
2. **Username** — Фильтрация по конкретному пользователю (только для Admin)
3. **Action Type** — Фильтрация по конкретному типу действия

## 🖥️ Log Display {#log-display}

Журналы отображаются в виде таблицы со следующими столбцами:

- **Timestamp**: Дата и время действия
- **Username**: Имя задействованного пользователя
- **Type**: Тип действия с цветовой кодировкой
- **Information**: Дополнительные сведения о действии

Для мобильных устройств журналы отображаются в формате карточек.

## 🔐 Access Permissions {#access-permissions}

- **Non-admin users**: Могут видеть только свои собственные логи
- **Admin users**: Могут видеть логи всех пользователей и фильтровать по пользователю

## 🔌 REST API {#rest-api}

Администраторы могут читать те же записи через REST API, используя admin API key:

```
GET /api/v1/logs
```

Эндпоинт поддерживает те же фильтры, что и страница (`from`, `to`, `username`, `type`), плюс пагинацию, и возвращает причину удаления как `deletionReason`. Подробности см. в документации [REST API](API.md#access-logs).

## 📤 Audit Data Export {#audit-data-export}

Администраторы могут открыть специальную страницу [Audit Data Export](AuditExport.md) непосредственно со страницы Logs. Она создает пакеты табличных массовых данных (INDEX.XML + CSV) из архива для внешних инструментов аудита. Каждый запуск экспорта записывает две записи в журнале доступа типа **Audit Data Export** (начало и результат), которые отображаются и фильтруются на странице Logs, как и все остальные записи.

Для получения подробной информации см. [Audit Data Export guide](AuditExport.md).
