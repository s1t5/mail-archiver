# Read-Only REST API (v1) {#read-only-rest-api-v1}

Mail Archiver поставляется с опциональным **только для чтения** REST API для программного доступа к архивированной почте. Он предназначен для сценариев автоматизации и интеграции (отчетность, экспорт для e-discovery, мониторинг) без использования веб-интерфейса.

Суть заключается в том, чтобы позволить скрипту или ИИ-агенту читать архивированную почту, **никогда не раскрывая учетные данные почтового ящика и не взаимодействуя напрямую с почтовым провайдером.** API-ключ с ограниченной областью действия для конкретного пользователя — это возможность *читать архив*, а не учетные данные для того, чтобы *стать почтовым ящиком* — он наследует только разрешения почтового ящика своего владельца, не предоставляет прав на запись и может быть мгновенно отозван без вмешательства в основной почтовый аккаунт.

> ⚠️ **API отключен по умолчанию.** Его необходимо явно включить в конфигурации (см. [Enabling the API](#enabling-the-api)). Когда API отключен, каждый маршрут `/api/*` возвращает `404 Not Found`.

API является **только для чтения по своей конструкции**: он предоставляет доступ к учетным записям, папкам, поиску сообщений, деталям сообщений и загрузке вложений. Он никогда не создает, не изменяет и не удаляет данные.

## Содержание {#table-of-contents}

- [Включение API](#enabling-the-api)
- [Аутентификация](#authentication)
  - [Формат API key](#api-key-format)
  - [Жизненный цикл ключа](#key-lifecycle)
  - [Модель разрешений](#permission-model)
  - [Обоснование безопасности](#security-rationale)
- [Конвенции](#conventions)
  - [Base URL и версионирование](#base-url-and-versioning)
  - [Пагинация](#pagination)
  - [Ошибки](#errors)
  - [Rate limiting](#rate-limiting)
- [Эндпоинты](#endpoints)
  - [List accounts](#list-accounts)
  - [List folders](#list-folders)
  - [Search messages](#search-messages)
  - [Get message](#get-message)
  - [Download attachment](#download-attachment)
  - [Download message (.eml)](#download-message-eml)
  - [Download original message](#download-original-message)
  - [Stats](#stats)
  - [Health](#health)
  - [Metrics](#metrics)
  - [Access logs](#access-logs)
- [Типы данных](#data-types)
- [Логирование доступа](#access-logging)
- [OpenAPI и Swagger UI](#openapi-and-swagger-ui)
- [API Reference](API-Reference.md) — сгенерированный справочник эндпоинтов и типов данных

## Enabling the API {#enabling-the-api}

API настраивается в разделе `Api` `appsettings.json` (или через эквивалентные переменные окружения, например, `Api__Enabled=true`):

```json
"Api": {
  "Enabled": false,
  "AllowAttachmentDownloads": true,
  "AllowMessageDownloads": true,
  "EnableSwaggerUi": true,
  "DefaultPageSize": 20,
  "MaxPageSize": 100,
  "RateLimitPerMinute": 120
}
```


### Key lifecycle {#key-lifecycle}

1. **Create** — пользователь создает ключ с описательным `Name` и необязательным
   сроком действия. В ответе открытый текст ключа отображается только один раз.
2. **Use** — отправляйте ключ как bearer token. Каждый принятый запрос обновляет
   `LastUsedAt` ключа (запись ограничена частотой не более одного раза в ~5 минут, чтобы
   избежать записи при каждом вызове).
3. **Expire** — если `ExpiresAt` установлен и это время уже прошло, ключ отклоняется.
4. **Revoke** — владелец ключа или администратор отзывает ключ
   (устанавливается `RevokedAt`); он немедленно и навсегда отклоняется.

Ключ является **active**, когда он не отозван, не просрочен, **и** его владелец
все еще активен. Ключ, неактивный по любой из этих причин, отклоняется с ошибкой `401`.

### Permission model {#permission-model}

API ключ наследует точно такие же разрешения, как и пользователь, который им владеет.
Аутентифицированный субъект несет те же claims, которые выдает обычный веб-вход, поэтому
все существующие механизмы авторизации...

| Setting | Default | Description |
| --- | --- | --- |
| `Enabled` | `false` | Главный переключатель. Когда `false`, все маршруты `/api/*` возвращают `404`, а документ OpenAPI и Swagger UI не отображаются. |
| `AllowAttachmentDownloads` | `true` | Когда `false`, эндпоинт загрузки вложений возвращает `403`. Метаданные о вложениях по-прежнему возвращаются эндпоинтом деталей сообщения. |
| `AllowMessageDownloads` | `true` | Когда `false`, эндпоинты полных сообщений (`/eml` и `/raw`) возвращают `403`. Полное сообщение содержит свои вложения, поэтому **оба** этот переключатель и `AllowAttachmentDownloads` должны быть `true`; отключение любого из них отключает оба эндпоинта. |
| `EnableSwaggerUi` | `true` | Когда `true` (и `Enabled` равен `true`), монтирует Swagger UI по адресу `/apidocs` и документ OpenAPI по адресу `/apidocs/spec/v1.json`. Оба требуют аутентифицированной **веб-сессии (cookie)** — они не являются частью `/api/` и недоступны с помощью API ключа. |
| `DefaultPageSize` | `20` | Размер страницы, используемый, когда в запросе отсутствует `pageSize`. |
| `MaxPageSize` | `100` | Верхняя граница; значения `pageSize` больше этого значения ограничиваются им. |
| `RateLimitPerMinute` | `120` | Бюджет запросов в фиксированном окне на один API ключ в минуту (см. [Rate limiting](#rate-limiting)). |

## Authentication {#authentication}

API выполняет аутентификацию с помощью **API-ключей для каждого пользователя**, передаваемых в качестве bearer-токена:

```
Authorization: Bearer ma_<43 url-safe base64 characters>
```

`/api/v1` принимает **только** API-ключи. Браузерные cookie не учитываются, поэтому у API нет поверхности для CSRF-атак. Ошибки аутентификации возвращают `401` с заголовком `WWW-Authenticate: Bearer` и телом в формате [problem+json](#errors) — API **никогда** не перенаправляет на страницу входа.

Ключи управляются пользователями самостоятельно через веб-интерфейс в разделе **API Keys** (каждый пользователь управляет своими ключами; администраторы могут просматривать и отзывать ключи любого пользователя).

### API key format {#api-key-format}

Ключ представляет собой строку `ma_`, за которой следуют 43 URL-безопасных символа base64, кодирующих 32 случайных байта (256 бит энтропии):

```
ma_8Kf3pQ2sV9xT1bN6mW0rZ4yH7jL5dC8gA3eU2iO1kP
└┬┘└──────────────────────┬──────────────────────┘
prefix          43 chars base64url(32 random bytes)
```

Хранение:

- **`KeyPrefix`** — первые ~11 символов (например, `ma_8Kf3pQ2`), хранятся в открытом виде. Используются для идентификации ключа в интерфейсе и в логах. Не являются секретом.
- **`KeyHash`** — SHA-256 от полного ключа в шестнадцатеричном кодировании, хранящийся под **уникальным индексом**. Полный ключ в открытом виде никогда не сохраняется.

Полный ключ показывается пользователю **ровно один раз** в момент создания. Его невозможно получить позже; утерянный ключ необходимо отозвать и заменить.

### Key lifecycle {#key-lifecycle}

1. **Create** — пользователь создает ключ с описанием `Name` и необязательным сроком действия. В ответе ключ в открытом виде отображается один раз.
2. **Use** — отправка ключа в качестве bearer-токена. Каждый принятый запрос обновляет `LastUsedAt` ключа (запись обновляется не чаще одного раза в ~5 минут, чтобы избежать записи при каждом вызове).
3. **Expire** — если установлен `ExpiresAt` и эта дата уже прошла, ключ отклоняется.
4. **Revoke** — владелец ключа или администратор отзывает ключ (устанавливается `RevokedAt`); он немедленно и навсегда отклоняется.

Ключ считается **active**, если он не отозван, не просрочен **и** его владелец все еще активен. Ключ, неактивный по любой из этих причин, отклоняется с ошибкой `401`.

### Permission model {#permission-model}

API-ключ наследует ровно те же разрешения, которыми обладает его владелец. Аутентифицированный субъект несет те же утверждения (claims), что и при обычном входе через веб-интерфейс, поэтому вся существующая логика авторизации применяется без изменений:

- **Administrators** (`IsAdmin`) видят все почтовые аккаунты и все сообщения.
- **Regular users** видят только назначенные им почтовые аккаунты (`UserMailAccount`). Аккаунты и сообщения вне этого набора рассматриваются как **несуществующие**: запросы к ним возвращают `404`, а не `403`, поэтому API не раскрывает факт существования аккаунтов, которые вызывающая сторона не может видеть.

### Security rationale {#security-rationale}

- **2FA bypass.** API-ключи по своей конструкции обходят двухфакторную аутентификацию — это свойственно неинтерактивным токенам (то же самое касается персональных токенов доступа в GitHub/GitLab). Это нивелируется тем, что ключи **выключены по умолчанию**, их можно отозвать, у них может быть срок действия, они ограничены правами пользователя, а каждый доступ фиксируется в [access log](#access-logging).
- **No cookies on `/api`.** Аутентификация через cookie не принимается на маршрутах `/api`, что устраняет опасения по поводу CSRF для API.
- **Transport.** В рабочей среде API всегда должен обслуживаться по HTTPS, чтобы bearer-токены не передавались в открытом виде по сети.

## Конвенции {#conventions}

### Базовый URL и версионирование {#base-url-and-versioning}

Все эндпоинты находятся под `/api/v1`. Версия указана в пути, чтобы будущие критические изменения могли выпускаться как `/api/v2` без нарушения работы существующих клиентов.

Ответы являются `application/json`, если не указано иное (загрузка вложений возвращает собственный content type вложения). Все временные метки используют UTC, ISO 8601 (`2026-06-11T09:30:00Z`).

### Пагинация {#pagination}

Эндпоинты списков возвращают оболочку пагинации:

```json
{
  "items": [ /* ... */ ],
  "page": 1,
  "pageSize": 20,
  "totalItems": 137,
  "totalPages": 7
}
```

- `page` является 1-базовым. Страницы вне диапазона возвращают пустой массив `items` (а не ошибку).
- `pageSize` по умолчанию равен `Api:DefaultPageSize` и ограничен значением `[1, Api:MaxPageSize]`.

### Ошибки {#errors}

Ошибки используют [RFC 7807](https://datatracker.ietf.org/doc/html/rfc7807)
`application/problem+json`:

```json
{
  "type": "https://datatracker.ietf.org/doc/html/rfc7231#section-6.5.1",
  "title": "Bad Request",
  "status": 400,
  "detail": "Unknown sortBy value 'foo'.",
  "instance": "/api/v1/emails"
}
```

| Статус | Когда |
| --- | --- |
| `400 Bad Request` | Некорректные параметры (например, нераспознанная дата, невалидный `sortBy`). |
| `401 Unauthorized` | Отсутствующий, некорректный, просроченный, отозванный или иным образом недействительный ключ. Включая `WWW-Authenticate: Bearer`. |
| `403 Forbidden` | Запрос на загрузку вложений во время `AllowAttachmentDownloads=false` или загрузку сообщений во время `AllowMessageDownloads=false`. |
| `404 Not Found` | Ресурс не существует **или** находится вне разрешенных аккаунтов вызывающей стороны. Также возвращается для каждого маршрута `/api/*`, когда `Api:Enabled=false`. |
| `429 Too Many Requests` | Превышен лимит запросов (Rate limit exceeded). |
| `500 Internal Server Error` | Непредвиденная ошибка сервера (problem+json, никогда не HTML-страница ошибки). |

### Ограничение частоты запросов (Rate limiting) {#rate-limiting}

Запросы ограничены политикой фиксированного окна в `Api:RateLimitPerMinute`
запросов в минуту (по умолчанию `120`), разделенной по префиксу API-ключа (с переходом на IP-адрес клиента, если ключ отсутствует). Превышение лимита возвращает `429`.

## Эндпоинты {#endpoints}

> Все примеры предполагают, что API включен и `$KEY` содержит действительный ключ.

### Список учетных записей {#list-accounts}

```
GET /api/v1/accounts
```

Возвращает почтовые аккаунты, видимые вызывающему пользователю. Поля учетных данных
(IMAP/OAuth username, password, client secret, …) **никогда** не включаются в ответ.

```bash
curl -H "Authorization: Bearer $KEY" https://host/api/v1/accounts
```

```json
[
  {
    "id": 1,
    "name": "Support Mailbox",
    "emailAddress": "support@example.com",
    "provider": "IMAP",
    "isEnabled": true,
    "lastSync": "2026-06-11T08:15:00Z"
  }
]
```

### Список папок {#list-folders}

```
GET /api/v1/accounts/{id}/folders
```

Возвращает дерево папок для одного аккаунта в виде вложенной структуры. Возвращает `404`, если
аккаунт не существует или не виден вызывающему пользователю.

```json
[
  {
    "name": "INBOX",
    "fullPath": "INBOX",
    "totalCount": 4213,
    "level": 0,
    "children": [
      { "name": "Work", "fullPath": "INBOX/Work", "totalCount": 512, "level": 1, "children": [] }
    ]
  }
]
```

### Поиск сообщений {#search-messages}

```
GET /api/v1/emails
```

Выполняет поиск по архивным сообщениям с теми же возможностями, что и веб-интерфейс.

| Параметр запроса | Тип | Описание |
| --- | --- | --- |
| `q` | string | Полнотекстовый запрос по полям subject, body, from, to, cc, bcc. Поддерживает синтаксис полей, например, `subject:invoice`, `from:alice@example.com`. |
| `from` | date | Самая ранняя дата отправки (включительно), `YYYY-MM-DD`. |
| `to` | date | Самая поздняя дата отправки (включительно), `YYYY-MM-DD`. |
| `accountId` | int | Ограничить одним аккаунтом (должен быть доступен вызывающему пользователю). |
| `folder` | string | Ограничить одной папкой по полному пути. |
| `direction` | string | `incoming` или `outgoing`. |
| `page` | int | Номер страницы (начиная с 1, по умолчанию `1`). |
| `pageSize` | int | Количество результатов на страницу (по умолчанию `Api:DefaultPageSize`, ограничено `Api:MaxPageSize`). |
| `sortBy` | string | Один из `sentDate` (по умолчанию), `receivedDate`, `subject`, `from`, `to`. |
| `sortOrder` | string | `asc` или `desc` (по умолчанию `desc`). |

Возвращает [paged envelope](#pagination) для [`EmailSummaryDto`](#emailsummarydto).
Записывает запись в [access log](#access-logging) типа `Search`.

```bash
curl -H "Authorization: Bearer $KEY" \
  "https://host/api/v1/emails?q=subject:invoice&from=2026-01-01&pageSize=50"
```

```json
{
  "items": [
    {
      "id": 9876,
      "accountId": 1,
      "subject": "Invoice #4711",
      "from": "billing@vendor.com",
      "to": "support@example.com",
      "sentDate": "2026-03-02T11:04:00Z",
      "isOutgoing": false,
      "hasAttachments": true,
      "folderName": "INBOX"
    }
  ],
  "page": 1,
  "pageSize": 50,
  "totalItems": 3,
  "totalPages": 1
}
```

### Get message {#get-message}

```
GET /api/v1/emails/{id}
```

Возвращает полное сообщение, включая тела. Для тела используется та же цепочка резервных механизмов, что и в веб-интерфейсе: `OriginalBodyHtml` (сырые байты) → `BodyUntruncatedHtml` →
`HtmlBody`, и эквивалентная для текстового тела. Возвращает `404`, если сообщение
не существует или принадлежит аккаунту, на который у вызывающей стороны нет прав. Регистрирует запись в журнале доступа типа `Open`.

Возвращает [`EmailDetailDto`](#emaildetaildto).

### Скачать вложение {#download-attachment}

```
GET /api/v1/emails/{id}/attachments/{attachmentId}
```

Передает байты вложения вместе с его сохраненным типом контента и именем файла. Возвращает
`404`, если сообщение или вложение не существует или не доступно вызывающему пользователю. Возвращает `403` (problem+json), когда `Api:AllowAttachmentDownloads=false`.
Создает запись в журнале доступа типа `Download`.

```bash
curl -H "Authorization: Bearer $KEY" -OJ \
  https://host/api/v1/emails/9876/attachments/12
```

### Скачать сообщение (.eml) {#download-message-eml}

```
GET /api/v1/emails/{id}/eml
```

Возвращает сообщение в формате `message/rfc822`, пересобранное из архивных полей:
адреса, сохраненные сырые заголовки (`Received`, `Authentication-Results`,
`X-Spam-*`, …), тела и вложения. Работает для каждого архивного письма. Это
та же реконструкция, которую выдает экспорт аккаунта в веб-интерфейсе, поэтому она **не**
является байт-в-байт идентичной полученному сообщению: подписи DKIM не будут проходить проверку для него.
Для этого используйте [`/raw`](#download-original-message).

Возвращает `404`, если сообщение не существует или не видно вызывающему пользователю, и
`403` (problem+json), когда `Api:AllowMessageDownloads=false`. Создает запись в журнале доступа типа `Download`.

```bash
curl -H "Authorization: Bearer $KEY" -OJ \
  https://host/api/v1/emails/9876/eml
```

### Скачать исходное сообщение {#download-original-message}

```
GET /api/v1/emails/{id}/raw
```

Возвращает исходное сообщение в том виде, в котором оно было получено (`message/rfc822`), для анализа на спам,
проверки DKIM или криминалистической экспертизы. Исходное сообщение сохраняется только в том случае, если
был установлен параметр `RawMessages:Enabled` в момент архивации электронного письма; см.
[Original Message Storage Settings](Setup.md#-original-message-storage-settings).
Наличие исходного сообщения у электронного письма отображается через `hasRawMessage` в
[`EmailDetailDto`](#emaildetaildto).

| Заголовок ответа | Значение |
| --- | --- |
| `X-Raw-Message-Sha256` | SHA-256 возвращаемых байтов, записанный в момент сохранения сообщения |
| `X-Raw-Message-Source` | `imap`, `graph`, `eml-file` (точные копии) или `serialized` (переписано парсером, окончания строк нормализованы к CRLF) |
| `X-Raw-Message-Storage` | `postgres` или `filesystem` — откуда были прочитаны байты (см. [Storage backend](RawMessages.md#storage-backend)) |

Байты могут храниться в базе данных или в файле, в зависимости от
`RawMessages:Storage` в момент архивации сообщения; эндпоинт определяет это для каждого сообщения, поэтому оба типа обрабатываются одинаково. При
`RawMessages:FileSystem:VerifyChecksumOnRead` (по умолчанию `true`) файл
повторно хешируется перед отправкой, и сообщение, содержимое которого больше не соответствует
записанной контрольной сумме, **не** будет выдано.

Возвращает `404`, если сообщение не существует или не доступно вызывающей стороне,
`404` с заголовком ошибки `No original message is stored for this email.`,
если сообщение существует, но без исходного текста, и `500` с заголовком
`Stored original message failed its checksum.`, если сохраненное содержимое больше не
соответствует контрольной сумме, записанной в момент архивации. Возвращает `403` (problem+json), когда
`Api:AllowMessageDownloads=false`. Создает запись в журнале доступа типа `Download`.

```bash
curl -H "Authorization: Bearer $KEY" -o 9876.eml \
  https://host/api/v1/emails/9876/raw
sha256sum 9876.eml          # matches X-Raw-Message-Sha256
spamassassin -t < 9876.eml  # or: rspamc < 9876.eml
```

### Статистика {#stats}

```
GET /api/v1/stats
```

Возвращает агрегированную статистику архива, доступную вызывающему пользователю: общее количество архивированных писем, количество доступных почтовых аккаунтов, количество вложений в этих письмах и общий размер базы данных PostgreSQL в мегабайтах. Для пользователей без прав администратора значения ограничены только теми почтовыми аккаунтами, которые им назначены (такая же область видимости применяется в веб-панели управления); администраторы видят общие показатели по всей системе.

Для API-ключей без прав администратора `databaseSizeInMB` является пустой строкой: размер базы данных описывает весь экземпляр, а не область видимости ключа. Письма, Аккаунты и Вложения всегда ограничены аккаунтами, к которым ключ имеет доступ.

```bash
curl -H "Authorization: Bearer $KEY" https://host/api/v1/stats
```

```json
{
  "emails": 160132,
  "accounts": 4,
  "attachments": 43540,
  "databaseSizeInMB": "5432"
}
```

### StatsDto {#statsdto}

| Поле | Тип | Примечания |
| --- | --- | --- |
| `emails` | int | Количество архивированных сообщений, видимых вызывающему пользователю |
| `accounts` | int | Количество почтовых аккаунтов, видимых вызывающему пользователю |
| `attachments` | int | Количество вложений в этих видимых сообщениях |
| `databaseSizeInMB` | string | Полный размер базы данных PostgreSQL в МБ; пусто для ключей не администратора |

### Health {#health}

```
GET /api/v1/health/live
GET /api/v1/health/ready
GET /api/v1/health
```

Для всех трех требуется API-ключ администратора. `health/live` отвечает 200, не обращаясь ни к одной
зависимости. `health/ready` проверяет PostgreSQL и схему архива и возвращает 503, если
хотя бы одна из них недоступна. `health` также запускает проверку свежести синхронизации и возвращает `Degraded`
(HTTP 200), если включенная учетная запись не синхронизировалась в течение `Health:SyncStaleMinutes`.

```json
{"status":"Healthy","checks":{"database":"Healthy","sync":"Healthy"}}
```

Полное описание, включая поведение 401/403/404 и проверку состояния Docker (health check), приведено в
**[Health and Metrics](Monitoring.md)**.

### Metrics {#metrics}

```
GET /api/v1/metrics
```

Возвращает данные в формате Prometheus text exposition format. Требуется admin API key и `Metrics:Enabled=true`; в противном случае эндпоинт вернет 404. Названия метрик, метки и примеры алертов приведены в разделе **[Health and Metrics](Monitoring.md)**.

### Access logs {#access-logs}

```
GET /api/v1/logs
```

Возвращает те же записи журналов доступа, что и страница Logs, начиная с самых новых. Требуется **admin API key**; при использовании валидного ключа без прав администратора возвращается `403`. Чтение журнала само по себе не создает запись в журнале доступа.

| Query parameter | Type | Description |
| --- | --- | --- |
| `from` | date | Самая ранняя дата лога (включительно), `YYYY-MM-DD` (UTC). |
| `to` | date | Самая поздняя дата лога (включительно), `YYYY-MM-DD` (UTC, включает весь день). |
| `username` | string | Только записи для этого конкретного имени пользователя. |
| `type` | string | Только записи этого типа журнала доступа, например `Deletion`, `Search`, `Login`. Неизвестное значение возвращает `400`. |
| `page` | int | Номер страницы (начиная с 1, по умолчанию `1`). |
| `pageSize` | int | Количество результатов на страницу (по умолчанию `Api:DefaultPageSize`, ограничено значением `Api:MaxPageSize`). |

Возвращает [paged envelope](#pagination) со списком [`AccessLogDto`](#accesslogdto).

```bash
curl -H "Authorization: Bearer $KEY" \
  "https://host/api/v1/logs?type=Deletion&from=2026-12-01&to=2026-12-18&pageSize=50"
```

```json
{
  "items": [
    {
      "id": 4711,
      "timestamp": "2026-12-18T09:15:00",
      "username": "alice",
      "type": "Deletion",
      "emailId": 9876,
      "emailSubject": "Invoice #4711",
      "emailFrom": "billing@vendor.com",
      "searchParameters": null,
      "mailAccountId": 1,
      "mailAccountName": "Archive",
      "deletionReason": "DSGVO-Löschantrag"
    }
  ],
  "page": 1,
  "pageSize": 50,
  "totalItems": 1,
  "totalPages": 1
}
```

## Типы данных {#data-types}

### MailAccountDto {#mailaccountdto}

| Поле | Тип | Примечания |
| --- | --- | --- |
| `id` | int | |
| `name` | string | |
| `emailAddress` | string | |
| `provider` | string | `IMAP`, `M365`, … |
| `isEnabled` | bool | |
| `lastSync` | datetime | UTC |

Поля учетных данных никогда не сериализуются.

### FolderNodeDto {#foldernodedto}

| Поле | Тип | Примечания |
| --- | --- | --- |
| `name` | string | Имя листа |
| `fullPath` | string | Полный путь |
| `totalCount` | int | Сообщений в папке |
| `level` | int | Глубина вложенности (0 = корень) |
| `children` | FolderNodeDto[] | Подпапки |

### EmailSummaryDto {#emailsummarydto}

| Поле | Тип |
| --- | --- |
| `id` | int |
| `accountId` | int |
| `subject` | string |
| `from` | string |
| `to` | string |
| `sentDate` | datetime |
| `isOutgoing` | bool |
| `hasAttachments` | bool |
| `folderName` | string |

### EmailDetailDto {#emaildetaildto}

Все из [`EmailSummaryDto`](#emailsummarydto) плюс:

| Поле | Тип | Примечания |
| --- | --- | --- |
| `cc` | string | |
| `bcc` | string | |
| `receivedDate` | datetime | |
| `messageId` | string | |
| `textBody` | string | Определено через цепочку резервного копирования тела (body fallback chain) |
| `htmlBody` | string | Определено через цепочку резервного копирования тела (body fallback chain) |
| `attachments` | AttachmentDto[] | Только метаданные |
| `hasRawMessage` | bool | `true`, когда исходное сообщение сохранено и [`/raw`](#download-original-message) возвращает его |

### AttachmentDto {#attachmentdto}

| Поле | Тип | Примечания |
| --- | --- | --- |
| `id` | int | |
| `fileName` | string | |
| `contentType` | string | |
| `size` | long | Байты |

Байты вложения получаются из [endpoint для скачивания](#download-attachment),
а не из этого DTO.

### AccessLogDto {#accesslogdto}

| Поле | Тип | Примечания |
| --- | --- | --- |
| `id` | int | |
| `timestamp` | datetime | UTC |
| `username` | string | Пользователь, которому приписывается действие |
| `type` | string | Тип лога доступа, например `Login`, `Search`, `Deletion` |
| `emailId` | int? | Ссылочное письмо, если действие касается одного из них |
| `emailSubject` | string? | Тема на момент совершения действия |
| `emailFrom` | string? | Отправитель на момент совершения действия |
| `searchParameters` | string? | Сводка поиска или описание фильтра |
| `mailAccountId` | int? | Ссылочный почтовый ящик |
| `mailAccountName` | string? | Разрешенное имя почтового ящика; `null`, когда аккаунт был удален |
| `deletionReason` | string? | Причина, указанная пользователем при ручном удалении; `null`, если причина не требовалась или не была указана |

## Access logging {#access-logging}

Каждый случай доступа к данным через API записывается в тот же журнал доступа, который используется веб-интерфейсом (доступен в разделе **Logs**), и приписывается пользователю, владеющему ключом:

| Endpoint | Logged type |
| --- | --- |
| Search messages | `Search` |
| Get message | `Open` |
| Download attachment | `Download` |
| Download message (.eml) | `Download` |
| Download original message | `Download` |

Чтение самого журнала доступа через [`GET /api/v1/logs`](#access-logs) не записывается, поэтому чтение аудиторского следа не изменяет его.

## OpenAPI и Swagger UI {#openapi-and-swagger-ui}

Когда API включен и `Api:EnableSwaggerUi=true`:

- Документ OpenAPI v1 доступен по адресу **`/apidocs/spec/v1.json`**.
- Swagger UI доступен по адресу **`/apidocs`**.

Оба пути находятся вне `/api/` и, следовательно, защищены обычной веб-аутентификацией (cookie) — для их просмотра требуется сессия авторизованного браузера, и к ним нельзя получить доступ с помощью API key.

### Справочник эндпоинтов на этом сайте {#endpoint-reference-on-this-site}

Эндпоинты и типы данных также публикуются здесь в виде сгенерированной страницы:
**[API Reference](API-Reference.md)**. Она отрисовывается из того же документа OpenAPI — копия хранится в `doc/assets/openapi-v1.json` — с помощью `tools/gen_api_reference.py`. CI завершается ошибкой, если страница и спецификация рассинхронизируются, поэтому справочник всегда описывает API, который поставляется в актуальной версии.

!!! note "Регенерация"
    Эта страница является сгенерированным выводом. Измените API (или генератор), затем запустите `python3 tools/gen_api_reference.py` и закоммитьте результат.

    Обновление самой поставляемой спецификации означает повторный запуск генерации документа во время сборки, описанной в `tools/README.md`.
