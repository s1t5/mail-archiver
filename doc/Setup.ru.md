# 🛠️ Mail Archiver Setup Guide {#mail-archiver-setup-guide}

[← Back to Documentation Index](index.md)

## 📋 Overview {#overview}

В данном руководстве приведены подробные инструкции по настройке приложения Mail Archiver с использованием Docker Compose.

## 🛠️ Prerequisites {#prerequisites}

- [Docker](https://www.docker.com/products/docker-desktop)
- [Docker Compose](https://docs.docker.com/compose/install/)

## 🚀 Шаги установки {#installation-steps}

1. Установите необходимые компоненты в вашей системе.

2. Создайте файл `docker-compose.yml` со следующим содержимым:

```yaml
services:
  mailarchive-app:
    image: s1t5/mailarchiver:latest
    restart: always
    environment:
      # Database Connection
      - ConnectionStrings__DefaultConnection=Host=postgres;Database=MailArchiver;Username=mailuser;Password=masterkey;

      # Authentication Settings
      - Authentication__Username=admin
      - Authentication__Password=secure123!
      - Authentication__SessionTimeoutMinutes=60
      - Authentication__CookieName=MailArchiverAuth
      - Authentication__CookieSameSite=Lax

      # REST API Settings (read-only, disabled by default)
      - Api__Enabled=false
      - Api__AllowAttachmentDownloads=true
      - Api__AllowMessageDownloads=true
      - Api__EnableSwaggerUi=true
      - Api__DefaultPageSize=20
      - Api__MaxPageSize=100
      - Api__RateLimitPerMinute=120

      # MCP Server Settings (Model Context Protocol for AI agents, disabled by default; create_draft is the only write tool)
      - Mcp__Enabled=false
      - Mcp__AllowAttachmentDownloads=true
      - Mcp__DefaultPageSize=20
      - Mcp__MaxResults=100
      - Mcp__MaxAttachmentBytes=10000000
      - Mcp__AllowMessageDownloads=true
      - Mcp__MaxMessageBytes=10000000
      - Mcp__AllowDraftCreation=false
      - Mcp__MaxDraftBytes=10000000
      - Mcp__RateLimitPerMinute=120

      # MailSync Settings
      - MailSync__IntervalMinutes=15
      - MailSync__TimeoutMinutes=0
      - MailSync__ConnectionTimeoutSeconds=180
      - MailSync__CommandTimeoutSeconds=300
      - MailSync__AlwaysForceFullSync=false
      - MailSync__IgnoreSelfSignedCert=false
      - MailSync__MaxConcurrentSyncs=1
      - MailSync__InterAccountDelaySeconds=0
      - MailSync__MaxIssuesPerKind=20
      - MailSync__FullSyncIntervalHours=24
      - MailSync__ExcludeSubfolders=false
      - MailSync__GlobalExcludedFolders__0=Calendar
      - MailSync__GlobalExcludedFolders__1=Contacts

      # Original Message Storage (complete .eml per email, disabled by default)
      - RawMessages__Enabled=false
      - RawMessages__Storage=postgres
      - RawMessages__MaxMessageSizeMb=50
      - RawMessages__IncludeGraph=true
      - RawMessages__FileSystem__BasePath=RawMessages
      - RawMessages__FileSystem__ShardDepth=2
      - RawMessages__FileSystem__VerifyChecksumOnRead=true
      - RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds=300
      - RawMessages__IntegrityCheck__Enabled=false
      - RawMessages__IntegrityCheck__IntervalHours=168

      # BatchRestore Settings
      - BatchRestore__AsyncThreshold=50
      - BatchRestore__MaxSyncEmails=150
      - BatchRestore__MaxAsyncEmails=50000
      - BatchRestore__SessionTimeoutMinutes=30
      - BatchRestore__DefaultBatchSize=50

      # Tenant Management Settings
      - TenantManagement__MaxSelectedMailboxes=1000

      # Mailcow Settings
      - Mailcow__MaxSelectedMailboxes=1000

      # BatchOperation Settings
      - BatchOperation__BatchSize=50
      - BatchOperation__PauseBetweenEmailsMs=50
      - BatchOperation__PauseBetweenBatchesMs=250

      # Bandwidth Tracking Settings (for IMAP rate limit handling)
      - BandwidthTracking__Enabled=false
      - BandwidthTracking__DailyLimitMb=25000
      - BandwidthTracking__WarningThresholdPercent=80
      - BandwidthTracking__PauseHoursOnLimit=24
      - BandwidthTracking__TrackUploadBytes=false

      # Selection Settings
      - Selection__MaxSelectableEmails=250

      # View Settings (Privacy & Display)
      - View__DefaultToPlainText=true
      - View__BlockExternalResources=false

      # Dashboard Settings (statistics cache, counter parts, chart periods)
      - Dashboard__CacheSeconds=60
      - Dashboard__RefreshIntervalMinutes=15
      - Dashboard__ShowDirectionSplits=true
      - Dashboard__SelectablePeriods=true

      # Jobs Settings (background jobs page)
      - Jobs__RefreshSeconds=30

      # Npgsql Settings
      - Npgsql__CommandTimeout=900

      # Upload Settings for MBox and EML files
      - Upload__MaxFileSizeGB=10
      - Upload__KeepAliveTimeoutHours=4
      - Upload__RequestHeadersTimeoutHours=2

      # Local Import Settings (for CLI imports from mounted volumes)
      - LocalImport__AllowedPaths__0=/data/import

      # CSV Import Settings (for bulk IMAP account import)
      - CsvImport__MaxRows=5000
      - CsvImport__MaxFileSizeBytes=10000000

      # Deletion Policy Settings (Optional - controls whether email deletion is allowed)
      - DeletionPolicy__DeletionAllowed=true
      - DeletionPolicy__RequireReason=false

      # TimeZone Settings
      - TimeZone__DisplayTimeZoneId=Etc/UCT

      # Database Maintenance Settings (Optional)
      - DatabaseMaintenance__Enabled=false
      - DatabaseMaintenance__DailyExecutionTime=02:00
      - DatabaseMaintenance__TimeoutMinutes=30

      # Attachment Deduplication Settings (Optional - feature is always on)
      - AttachmentDeduplication__BatchSize=200
      - AttachmentDeduplication__DelayBetweenBatchesMs=0
      - AttachmentDeduplication__StartupDelaySeconds=20
      - AttachmentDeduplication__OrphanCleanupIntervalHours=12
      - AttachmentDeduplication__CommandTimeoutSeconds=300

      # Account Storage Settings (Optional - per-account storage display)
      - AccountStorage__Enabled=true
      - AccountStorage__DailyExecutionTime=02:30
      - AccountStorage__BackfillDelayMs=5000
      - AccountStorage__RefreshBatchDelayMs=1000
      - AccountStorage__CommandTimeoutSeconds=300

      # ReleaseNotes Settings (Version Update Splash Screen)
      - ReleaseNotes__Enabled=true
      - ReleaseNotes__UpdateHintEnabled=true
      - ReleaseNotes__UpdateCheckIntervalHours=6
      - ReleaseNotes__RequestTimeoutSeconds=10

      # Logging Settings (Optional - defaults to Information level)
      - Logging__LogLevel__Default=Information
      - Logging__LogLevel__Microsoft_AspNetCore=Warning
      - Logging__LogLevel__Microsoft_EntityFrameworkCore_Database_Command=Warning

      # Security Settings
      - AllowedHosts=mailarchiver.example.com;www.mailarchiver.example.com

      # OIDC Configuration (see OIDC_Implementation.md for detailed setup)
      - OAuth__Enabled=true
      - OAuth__Authority=https://example.com
      - OAuth__ClientId=YOUR-CLIENT-ID
      - OAuth__ClientSecret=YOUR-CLIENT-SECRET
      - OAuth__DisplayName=PocketID SSO
      - OAuth__ClientScopes__0=openid
      - OAuth__ClientScopes__1=profile
      - OAuth__ClientScopes__2=email
      - OAuth__DisablePasswordLogin=false
      - OAuth__AutoRedirect=false
      - OAuth__AutoApproveUsers=false
      - OAuth__AdminEmails__0=admin@example.com
    ports:
      - "5000:5000"
    networks:
      - postgres
    volumes:
      # Uncomment the following line to mount a directory for local file imports
      # (also configure LocalImport__AllowedPaths__0=/data/import in environment variables)
      # - /path/to/your/mbox/files:/data/import
      - ./data-protection-keys:/app/DataProtection-Keys
      # Only with RawMessages__Storage=filesystem: keep the original messages outside the
      # container, otherwise they are lost when the container is recreated.
      # - ./raw-messages:/app/RawMessages
    depends_on:
      postgres:
        condition: service_healthy

  postgres:
    image: postgres:17-alpine
    restart: always
    environment:
      POSTGRES_DB: MailArchiver
      POSTGRES_USER: mailuser
      POSTGRES_PASSWORD: masterkey
    volumes:
      - ./postgres-data:/var/lib/postgresql/data
    networks:
      - postgres
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U mailuser -d MailArchiver"]
      interval: 10s
      timeout: 5s
      retries: 5
      start_period: 10s

networks:
  postgres:
```

3. Отредактируйте конфигурацию базы данных в `docker-compose.yml` и установите безопасный пароль в переменной `POSTGRES_PASSWORD` и `ConnectionString`.

4. Если вы хотите использовать аутентификацию (что настоятельно рекомендуется), определите `Authentication__Username` и `Authentication__Password`, которые используются для администратора.

5. Настройте переменную окружения `TimeZone__DisplayTimeZoneId` в соответствии с вашим часовым поясом (по умолчанию "Etc/UCT"). Вы можете использовать любой идентификатор часового пояса IANA (например, "Europe/Berlin", "Asia/Tokyo").

6. Опционально настройте переменные окружения `Logging__LogLevel` для управления детализацией логов приложения. Доступные варианты см. в разделе "Настройки логирования" ниже.

7. Настройте обратный прокси по вашему выбору с поддержкой https и аутентификации для обеспечения безопасного доступа к приложению. 

> ⚠️ **Внимание**: Само приложение не обеспечивает зашифрованный доступ через https! Это должно быть настроено через обратный прокси!

8. Первый запуск контейнеров:
```bash
docker compose up -d
```

9. Перезапуск контейнеров:
```bash
docker compose restart
```

10. Доступ к приложению

11. Войдите в систему, используя заданные учетные данные, и добавьте свой первый почтовый аккаунт:
   - Перейдите в раздел "Email Accounts"
   - Нажмите "New Account"
   - Введите данные вашего сервера и учетные данные
   - Сохраните и начните архивацию!
   - При желании создайте других пользователей и назначьте им аккаунты.

## 📚 Объяснение переменных окружения {#environment-variable-explanations}

### 🗄️ Database Connection {#database-connection}
- `ConnectionStrings__DefaultConnection`: Строка подключения к базе данных PostgreSQL. Измените значения `Host`, `Database`, `Username` и `Password` по мере необходимости.

### 🔐 Authentication Settings {#authentication-settings}

- `Authentication__Username`: Имя пользователя для учетной записи администратора.
- `Authentication__Password`: Пароль для учетной записи администратора.
- `Authentication__SessionTimeoutMinutes`: Время ожидания сессии в минутах. Это относится к неперсистентному файлу cookie для входа; пользователи, отметившие **Remember Me** в форме входа, вместо этого получают персистентный файл cookie, действительный в течение фиксированных 7 дней. См. [User Management → Remember Me](UserManagement.md#staying-signed-in-the-remember-me-checkbox).
- `Authentication__CookieName`: Имя файла cookie аутентификации.
- `Authentication__CookieSameSite`: Настраивает атрибут SameSite для файлов cookie аутентификации, сессии и защиты CSRF. Допустимые значения:
  - `Strict` (по умолчанию): Максимальная безопасность. Файлы cookie отправляются только при запросах внутри одного сайта (same-site). Это может вызвать проблемы при переходе в приложение по внешним ссылкам (например, при нажатии на ссылку с другого веб-сайта), так как существующая сессия не будет распознана.
  - `Lax`: Рекомендуется при использовании обратного прокси (reverse proxy). Файлы cookie отправляются при навигации верхнего уровня (top-level navigations) и запросах внутри одного сайта, что позволяет пользователям переходить по внешним ссылкам в приложение, сохраняя защиту CSRF для POST-запросов.
  - `None`: Файлы cookie отправляются со всеми запросами. Требуется HTTPS и атрибут `Secure`. Используйте это только в том случае, если у вас есть специфические требования к межсайтовым (cross-site) взаимодействиям и вы понимаете последствия для безопасности.

### 🔌 Настройки REST API {#rest-api-settings}

Необязательный REST API в режиме «только для чтения» **отключен по умолчанию**. См. [руководство по REST API](API.md) для получения полной справочной информации.
- `Api__Enabled`: Главный переключатель для REST API в режиме «только для чтения» (по умолчанию `false`). Когда `false`, все маршруты `/api/*` возвращают `404`.
- `Api__AllowAttachmentDownloads`: Разрешить скачивание байтов вложений через API (по умолчанию `true`). Когда `false`, эндпоинт вложений возвращает `403`.
- `Api__AllowMessageDownloads`: Разрешить скачивание полных сообщений через API, как пересобранного `/eml`, так и оригинального `/raw` (по умолчанию `true`). Когда `false`, оба эндпоинта возвращают `403`. Полное сообщение содержит свои вложения, поэтому **и** этот переключатель, и `Api__AllowAttachmentDownloads` должны быть `true`; отключение любого из них отключает оба эндпоинта.
- `Api__EnableSwaggerUi`: Открыть Swagger UI по адресу `/apidocs` и документ OpenAPI по адресу `/apidocs/spec/v1.json` (по умолчанию `true`). Оба требуют активной сессии в браузере.
- `Api__DefaultPageSize`: Размер страницы по умолчанию для эндпоинтов списка, если не указано иное (по умолчанию `20`).
- `Api__MaxPageSize`: Максимально допустимый размер страницы; запросы большего размера будут ограничены (по умолчанию `100`).
- `Api__RateLimitPerMinute`: Бюджет запросов в фиксированное окно на один API ключ в минуту (по умолчанию `120`).

### 🤖 Настройки MCP-сервера {#mcp-server-settings}

Необязательный MCP (Model Context Protocol) сервер предоставляет тот же доступ к почте, что и REST API, ИИ-агентам через транспорт Streamable HTTP. По умолчанию он **отключен**. Все инструменты доступны только для чтения, за исключением необязательного инструмента записи `create_draft`, доступ к которому ограничен `Mcp__AllowDraftCreation`, и который никогда не отправляет письма. Полную справочную информацию см. в [руководстве по MCP](MCP.md). MCP повторно использует те же API-ключи, что и REST API (bearer-токены `ma_...`), и ту же область видимости доступа к учетным записям для каждого пользователя.
- `Mcp__Enabled`: Главный переключатель для MCP-сервера (по умолчанию `false`). Если `false`, эндпоинт `/mcp` возвращает `404`.
- `Mcp__AllowAttachmentDownloads`: Разрешить инструменту `get_attachment` возвращать байты вложений (по умолчанию `true`). Если `false`, инструмент возвращает ошибку.
- `Mcp__DefaultPageSize`: Размер страницы по умолчанию, используемый `search_emails`, если вызывающая сторона опускает `pageSize` (по умолчанию `20`).
- `Mcp__MaxResults`: Верхний предел размера страницы для `search_emails`; большие значения ограничиваются (по умолчанию `100`).
- `Mcp__MaxAttachmentBytes`: Максимальный размер вложения (в байтах), которое инструмент `get_attachment` будет возвращать inline в формате base64; вложения большего размера отклоняются (по умолчанию `10000000` ≈ 10 MB).
- `Mcp__AllowMessageDownloads`: Разрешить инструментам `get_email_eml` и `get_email_raw` возвращать полные сообщения (по умолчанию `true`). Если `false`, инструменты возвращают ошибку. Полное сообщение содержит свои вложения, поэтому **оба** этого переключателя и `Mcp__AllowAttachmentDownloads` должны быть `true`; отключение любого из них отключает оба инструмента.
- `Mcp__MaxMessageBytes`: Максимальный размер сообщения (в байтах), который инструменты `get_email_eml` и `get_email_raw` будут возвращать inline; сообщения большего размера отклоняются (по умолчанию `10000000` ≈ 10 MB).
- `Mcp__AllowDraftCreation`: Главный переключатель для инструмента записи `create_draft` (по умолчанию `false`). Если `false`, инструмент возвращает ошибку. Черновики попадают в папку черновиков живого почтового ящика, и ничего никогда не отправляется.
- `Mcp__MaxDraftBytes`: Верхний предел тела черновика, принимаемого `create_draft` (по умолчанию `10000000` ≈ 10 MB); тела большего размера отклоняются.
- `Mcp__RateLimitPerMinute`: Бюджет запросов в фиксированном окне на один API-ключ в минуту (по умолчанию `120`).

### 📨 MailSync Settings {#mailsync-settings}
- `MailSync__IntervalMinutes`: Интервал в минутах между синхронизациями электронной почты. Это глобальное значение по умолчанию; для каждого аккаунта его можно переопределить индивидуально на странице Create/Edit (оставьте пустым, чтобы использовать это значение по умолчанию).
- `MailSync__FullSyncIntervalHours`: Необязательное глобальное значение по умолчанию для автоматических полных ресинхронизаций, в часах. Если не установлено (по умолчанию), автоматическая полная синхронизация не запускается, если на странице Create/Edit не задано значение `FullSyncIntervalHours` для конкретного аккаунта. Значения для отдельных аккаунтов переопределяют это глобальное значение по умолчанию.
- `MailSync__TimeoutMinutes`: Таймаут синхронизации для отдельного аккаунта в минутах. Синхронизация, которая выполняется дольше положенного, останавливается на границе следующего сообщения, сохраняет свои контрольные точки и возобновляется при следующем запуске; задача помечается как `Timed Out`, и `LastSync` не продвигается. Применяется только к запланированным синхронизациям; синхронизация, запущенная из UI (ручная синхронизация или полная ресинхронизация), выполняется без таймаута. `0` (по умолчанию) или любое неположительное значение означает отсутствие таймаута. Проверьте это значение перед обновлением, если вы синхронизируете большие почтовые ящики. См. [Synchronization.md](Synchronization.md#-stopping-a-sync-early).
- `MailSync__ConnectionTimeoutSeconds`: Таймаут соединения для IMAP-соединений в секундах.
- `MailSync__CommandTimeoutSeconds`: Таймаут выполнения команд для IMAP-команд в секундах.
- `MailSync__AlwaysForceFullSync`: Всегда принудительно выполнять полную синхронизацию (true/false).
- `MailSync__IgnoreSelfSignedCert`: Игнорировать самоподписанные сертификаты (true/false).
- `MailSync__MaxConcurrentSyncs`: Количество одновременно выполняемых синхронизаций аккаунтов. По умолчанию `1` (последовательно, с обратной совместимостью). Планировщик заполняет свободные слоты по мере их освобождения, а не ждет завершения всей группы, поэтому один медленный почтовый ящик больше не задерживает остальные. Увеличьте это значение для одновременной синхронизации нескольких аккаунтов — учитывайте лимиты провайдеров и использование локальных ресурсов. См. [Synchronization.md](Synchronization.md#-how-accounts-are-scheduled).
- `MailSync__InterAccountDelaySeconds`: Необязательная задержка (stagger delay) в секундах, применяемая в конце каждой задачи синхронизации аккаунта. По умолчанию `0` (без задержки). Полезно для предотвращения всплесков нагрузки при `MaxConcurrentSyncs > 1`.
- `MailSync__MaxIssuesPerKind`: Количество проблем каждого типа, которые задача синхронизации запоминает для страницы аккаунта. Ошибки в папках, отсутствующие папки и ошибки сообщений учитываются отдельно, поэтому поток проблем одного типа не вытеснит из вида другие; всё, что превышает лимит, просто подсчитывается, а не сохраняется в списке. По умолчанию `20`. `0` отключает детализацию и оставляет только счетчики. См. [Synchronization.md](Synchronization.md#-observing-the-sync).
- `MailSync__GlobalExcludedFolders__<n>`: Папки, исключенные из синхронизации для **каждого** аккаунта, в дополнение к собственному списку исключенных папок каждого аккаунта. По умолчанию пусто, поэтому существующие настройки не затронуты. Два списка являются **аддитивными** — папка пропускается, если она соответствует любому из них — и оба используют одни и те же правила сопоставления: точное совпадение полного пути, точное совпадение имени папки, совпадение суффикса пути (так что `Drafts` также соответствует `INBOX/Drafts` и `INBOX.Drafts`), а также всё содержимое ниже папки, указанной в записи, если включен `MailSync__ExcludeSubfolders`. Сопоставление нечувствительно к регистру. Полезно при импорте множества почтовых ящиков с одного и того же сервера, когда альтернативой является ведение идентичного списка исключений для каждого аккаунта. По умолчанию ни одна папка не исключается; какие имена стоит перечислить, зависит от сервера и его языка. Пример для дерева почтового ящика, которое также содержит папки календаря и контактов:
  ```yaml
      - MailSync__GlobalExcludedFolders__0=Calendar
      - MailSync__GlobalExcludedFolders__1=Calendars
      - MailSync__GlobalExcludedFolders__2=Contacts
      - MailSync__GlobalExcludedFolders__3=AddressBook
      - MailSync__GlobalExcludedFolders__4=Tasks
      - MailSync__GlobalExcludedFolders__5=TaskList
      - MailSync__GlobalExcludedFolders__6=Notes
      - MailSync__GlobalExcludedFolders__7=NoteList
      - MailSync__GlobalExcludedFolders__8=Journal
  ```
- `MailSync__ExcludeSubfolders`: Распространяется ли запись исключения также на папки ниже указанной ею папки. Применяется как к списку для отдельного аккаунта, так и к общесистемному списку, и к обоим провайдерам. По умолчанию `false`, что соответствует поведению до появления этой опции: запись `Deleted Items` соответствует только этой папке, и дерево исключается из архива путем указания его корня и каждой папки ниже него. Установите `true`, чтобы запись охватывала и дерево под ней — в этом случае запись `Deleted Items` также исключит `Deleted Items/2024` и остальную часть этой ветки из архива. Правило привязывается к разделителю пути, поэтому оно захватывает целые папки и никогда не часть имени: `Archive` охватывает `Archive` и `Archive/Team`, но не затрагивает почтовую папку с именем `Team Archive Review`. `.` также считается разделителем, так же как правило суффикса пути обрабатывает его.

### 📧 Настройки хранения оригинальных сообщений {#original-message-storage-settings}

По умолчанию архив сохраняет только обработанные части электронного письма, поэтому экспортируемый `.eml` является реконструкцией: кодировки передачи, границы MIME и перенос заголовков отличаются от полученного сообщения, а подписи DKIM больше не проходят проверку. С помощью `RawMessages:Enabled` сохраняется также и полный оригинал.

| Параметр | По умолчанию | Назначение |
|-----------|---------|---------|
| `RawMessages__Enabled` | `false` | Сохранять оригинал каждого нового архивируемого письма. |
| `RawMessages__Storage` | `postgres` | Где хранятся байты: `postgres` или `filesystem`. |
| `RawMessages__MaxMessageSizeMb` | `50` | Сообщения больше этого размера архивируются без оригинала. `0` = без ограничений. |
| `RawMessages__IncludeGraph` | `true` | Также сохранять оригиналы для учетных записей Microsoft 365 (Graph). |
| `RawMessages__FileSystem__BasePath` | `RawMessages` | Директория для файлов сообщений. Должна указывать на смонтированный том в Docker. |
| `RawMessages__FileSystem__ShardDepth` | `2` | Уровни директорий, на которые распределяется id письма. |
| `RawMessages__FileSystem__VerifyChecksumOnRead` | `true` | Проверять SHA-256 при каждом скачивании. |
| `RawMessages__FileSystem__OrphanCleanupEnabled` | `true` | Удалять файлы сообщений, на которые не ссылается ни одно письмо. |
| `RawMessages__FileSystem__OrphanCleanupIntervalHours` | `24` | Как часто запускается эта очистка. |
| `RawMessages__FileSystem__OrphanCleanupGraceHours` | `24` | Файлы моложе этого возраста никогда не удаляются. |
| `RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds` | `300` | Задержка перед первой очисткой после запуска, чтобы не удалять сообщения, которые все еще записываются при импорте. |
| `RawMessages__IntegrityCheck__Enabled` | `false` | Запускать плановую проверку целостности каждого сохраненного оригинала. |
| `RawMessages__IntegrityCheck__IntervalHours` | `168` | Как часто запускается полная проверка. |
| `RawMessages__IntegrityCheck__BatchSize` | `200` | Сообщения проверяются пачками; контрольная точка (checkpoint) продвигается по завершении каждой пачки. |
| `RawMessages__IntegrityCheck__StartupDelaySeconds` | `300` | Задержка перед первым проходом после запуска. |

При включении `RawMessages__IntegrityCheck__Enabled` фоновый процесс вычисляет хеши всех сохраненных оригиналов и сравнивает их с контрольной суммой, записанной в момент архивации, на обоих типах хранилищ. Проход выполняется пачками и устойчив к перезапускам: указатель и счетчики хранятся в одной строке состояния, поэтому после перезапуска процесс возобновляется с того места, где остановился предыдущий запуск, а завершенный проход начинается заново через `IntervalHours`. Несоответствия, отсутствующие файлы и оригиналы, которые невозможно прочитать или декомпрессировать, записываются в лог на уровне error вместе с id письма. При сбое проход будет повторен через пять минут с его контрольной точки.

!!! warning "Файловому бэкенду требуется смонтированный том"
    При использовании `RawMessages__Storage=filesystem` файлы сообщений находятся вне базы данных.
    Без bind mount они будут находиться в записываемом слое контейнера и будут потеряны при следующем пересоздании контейнера, в то время как строки базы данных выживут. Резервное копирование директории необходимо выполнять вместе с дампом базы данных.

См. **[Original Message Storage](RawMessages.md)** для полного описания: где предоставляется оригинал, типы хранилищ, как перемещать существующие сообщения между ними с помощью `--migrate-raw-storage` и что именно нужно архивировать.

### 📈 Настройки мониторинга {#monitoring-settings}

| Параметр | Значение по умолчанию | Назначение |
|-----------|---------|---------|
| `Health__SyncStaleMinutes` | `0` | Включенные аккаунты старше этого значения создают отчет `/api/v1/health` `Degraded`. `0` отключает проверку. |
| `Metrics__Enabled` | `false` | Включить эндпоинт метрик Prometheus и цикл его обновления. |
| `Metrics__RefreshMinutes` | `5` | Как часто перестраивается снимок метрик. Значения ниже 1 поднимаются до 1. |

Для доступа к эндпоинтам состояния (health) и метрик требуется API-ключ администратора и `Api__Enabled=true`. Собственная проверка liveness-состояния контейнера не требует аутентификации и не требует настройки. См. **[Health and Metrics](Monitoring.md)** для получения информации об эндпоинтах, именах метрик, конфигурации Prometheus и Docker health check.

### 📤 Настройки BatchRestore {#batchrestore-settings}
- `BatchRestore__AsyncThreshold`: Количество писем, которое запускает асинхронную обработку.
- `BatchRestore__MaxSyncEmails`: Максимальное количество писем для синхронной обработки.
- `BatchRestore__MaxAsyncEmails`: Максимальное количество писем для асинхронной обработки.
- `BatchRestore__SessionTimeoutMinutes`: Время ожидания сессии для пакетного восстановления в минутах.
- `BatchRestore__DefaultBatchSize`: Размер пакета по умолчанию для операций с электронной почтой.

### 🏢 Настройки управления тенантами {#tenant-management-settings}
- `TenantManagement__MaxSelectedMailboxes`: Максимальное количество почтовых ящиков, которые можно добавить за одну операцию управления тенантом (Tenant Management). По умолчанию: `1000`. Увеличьте это значение для очень крупных тенантов или уменьшите его, чтобы предотвратить случайный массовый импорт. Если лимит превышен, операция отклоняется с ошибкой валидации, и учетные записи не создаются. Подробности см. в [M365 Tenant Import Guide](M365TenantImport.md).

### 🐄 Mailcow Settings {#mailcow-settings}
- `Mailcow__MaxSelectedMailboxes`: Максимальное количество почтовых ящиков, которые могут быть созданы за один запуск активации Mailcow. По умолчанию установлено `1000`. Уменьшите это значение, чтобы предотвратить случайное массовое создание ящиков, или увеличьте его для крупных инстансов. Если лимит превышен, аккаунты не будут созданы. Подробности см. в разделе [Mailcow Instances](Mailcow.md).
- Для интеграции с Mailcow дополнительно требуется `Security__CredentialEncryptionKey` (см. [Security Settings](#-security-settings)). Подключение инстанса и активация почтовых ящиков будут отклонены, пока шифрование учетных данных отключено, поэтому API key и сгенерированные app passwords никогда не могут храниться в виде открытого текста.
- Требуется исходящий доступ к Mailcow HTTPS API и к IMAP хосту через TLS (обычно порт `993`).

### 📦 Настройки BatchOperation {#batchoperation-settings}
- `BatchOperation__BatchSize`: Размер пакета для операций с электронной почтой.
- `BatchOperation__PauseBetweenEmailsMs`: Пауза между отдельными письмами в миллисекундах.
- `BatchOperation__PauseBetweenBatchesMs`: Пауза между пакетами в миллисекундах.

### 📤 Настройки выгрузки {#offload-settings}
Настройки для [выгрузки по временному окну](Offload.md). Все значения по умолчанию воспроизводят поведение, которое было у приложения до появления этой функции, поэтому установка, в которой этот раздел не настроен, не претерпит изменений.
- `Offload__MaxConcurrentJobs`: Количество одновременно выполняемых задач восстановления или выгрузки. По умолчанию установлено `1`, что сохраняет строго последовательную обработку, которую очередь задач использовала всегда. Независимо от этого значения, для каждого целевого почтового ящика выполняется не более одной задачи.
- `Offload__PrefetchMaxMessages`: Верхний предел количества сообщений, индексируемых из целевого почтового ящика для обнаружения дубликатов. По умолчанию `500000`. При превышении этого значения проверка сужается до одной папки, и в лог записывается, что область поиска была уменьшена.
- `Offload__ExcludedSourceFolders__0`, `__1`, ...: Исходные папки, которые никогда не выгружаются; проверяются перед переименованием и охватывают подпапки. По умолчанию пусты.
- `Offload__FolderRenameMap__<SourceFolder>`: Переписывает начальные сегменты пути исходной папки, например `Offload__FolderRenameMap__Sent Items=Sent`. По умолчанию пусто.
- `Offload__MarkAsSeen`: Помечается ли добавленная почта как прочитанная. По умолчанию `true`, что соответствует существующему поведению при восстановлении.

Обе настройки папок намеренно поставляются пустыми: переименование или удаление папок без запроса пользователя могло бы удивить тех, кто уже использует процесс восстановления. Таким образом, запуск без конфигурации переносит всё, включая папки со спамом, и создает второй набор специальных папок рядом с собственными папками целевого ящика.

### 📊 Настройки отслеживания пропускной способности {#bandwidth-tracking-settings}
- `BandwidthTracking__Enabled`: Включить или выключить отслеживание пропускной способности для обработки ограничений скорости IMAP (true/false). По умолчанию установлено `false`. При включении система отслеживает использование пропускной способности для каждого аккаунта и может приостанавливать синхронизацию при достижении лимитов провайдера. См. [Rate Limit Handling](RateLimitHandling.md) для получения подробной информации.
- `BandwidthTracking__DailyLimitMb`: Ежедневный лимит загрузки в мегабайтах на аккаунт. По умолчанию `25000` (25 GB). Для провайдеров с ограничениями пропускной способности установите это значение в соответствии с их лимитом (например, `2500` для провайдеров с суточным лимитом ~2500 MB). Система приостановит синхронизацию при достижении этого лимита.
- `BandwidthTracking__WarningThresholdPercent`: Процент от дневного лимита, при достижении которого регистрируются предупреждения. По умолчанию `80`. Когда использование пропускной способности достигает этого процента, в лог записываются предупреждения, чтобы помочь контролировать приближение к лимитам.
- `BandwidthTracking__PauseHoursOnLimit`: Количество часов для приостановки синхронизации при достижении дневного лимита. По умолчанию `24`. По истечении этого периода флаг лимита автоматически сбрасывается и синхронизация возобновляется.
- `BandwidthTracking__TrackUploadBytes`: Нужно ли также отслеживать пропускную способность при исходящем трафике (true/false). По умолчанию `false`. Большинство IMAP-провайдеров ограничивают только загрузку, поэтому это обычно не требуется.

### 🎯 Selection Settings {#selection-settings}
- `Selection__MaxSelectableEmails`: Максимальное количество электронных писем, которые можно выбрать одновременно.

### 👁️ Настройки просмотра (Конфиденциальность и отображение) {#view-settings-privacy-display}
- `View__DefaultToPlainText`: Управляет режимом просмотра электронных писем по умолчанию для обеспечения конфиденциальности и предотвращения отслеживания (true/false). По умолчанию установлено `false`.
  - Если установлено `true`: Письма по умолчанию открываются в текстовом режиме (plain-text), что предотвращает автоматическую загрузку пикселей отслеживания, внешних изображений и веб-маяков. Это рекомендуется пользователям, заботящимся о конфиденциальности и защите от отслеживания.
  - Если установлено `false`: Письма по умолчанию открываются в режиме HTML, отображая форматированное письмо с изображениями и стилями.
  - Пользователи могут переключаться между режимами HTML и plain-text с помощью кнопки на странице с деталями письма (видна только в том случае, если доступны оба формата).
  - Ссылка «Полный просмотр» (Full View) учитывает текущий выбранный режим просмотра.

- `View__BlockExternalResources`: Блокирует внешние ресурсы (удаленные изображения, внешние CSS, внешние скрипты, веб-шрифты и т. д.) в HTML-письмах для предотвращения отслеживания и повышения конфиденциальности (true/false). По умолчанию установлено `false`.
  - Если установлено `true`: Внешние ресурсы фильтруются при отображении HTML-писем. Отображается только встроенный контент и data URIs (включая встроенные вложения через ссылки `cid:`).
  - Если установлено `false`: HTML-письма отображаются со всеми их оригинальными внешними ресурсами.
  - **Важно**: Эта настройка влияет только на **отображение** писем. Архивные письма хранятся в базе данных полностью неизменными, со всем оригинальным контентом.
  - Блокируемые ресурсы включают:
    - Удаленные изображения (пиксели отслеживания, внешние изображения, размещенные на серверах)
    - Внешние таблицы стилей CSS
    - Внешние шрифты через @font-face
    - Внешние импорты CSS через @import
    - Внешние фоновые изображения
  - Разрешенные ресурсы:
    - Встроенные изображения, внедренные как data: URIs
    - Встроенные вложения, на которые ссылаются через cid: URIs
    - Встроенные стили CSS и теги style
  - Эта настройка работает независимо от `DefaultToPlainText` и обеспечивает дополнительный уровень защиты конфиденциальности при просмотре HTML-писем.

### 📊 Настройки панели управления {#dashboard-settings}
- `Dashboard__ShowDirectionSplits`: Содержат ли карточки счетчиков свои входящие и исходящие части, а карточка аккаунта — количество различных доменов. По умолчанию установлено `true`. Если установить `false`, эти числа не вычисляются, а вместо этого скрываются: счетчики показывают простое значение, а счетчик вложений перестает объединяться с письмом, к которому он прикреплен, что является единственным запросом, который добавляют эти части.
- `Dashboard__SelectablePeriods`: Предлагают ли графики панели управления разрешение, период и стрелки для перемещения по ним. По умолчанию установлено `true`. Если установить `false`, графики будут показывать последние двенадцать месяцев по месяцам и отправителей всего архива; эндпоинт графика отвечает так, как будто этого не существует, а самая ранняя дата отправки не ищется.
- `Dashboard__CacheSeconds`: Как долго вычисленная статистика панели управления (общие суммы с разделением на входящие и исходящие, количество по аккаунтам, серии графиков, топ отправителей, недавние письма, размер базы данных) хранится в кэше сервера в оперативной памяти. По умолчанию `60` секунд. Установите `0`, чтобы отключить кэширование и всегда пересчитывать статистику заново. Каждое сочетание разрешения и периода для графика кэшируется отдельно, поэтому панель управления, переключающаяся между вариантами, хранит одну запись для каждого выбора. Более высокие значения снижают нагрузку на базу данных в больших средах ценой более устаревших данных. Значки статуса синхронизации, значения хранилища и список недавних писем всегда запрашиваются в реальном времени и не зависят от этого кэша.
- `Dashboard__RefreshIntervalMinutes`: Как часто фоновая служба `DashboardStatsRefreshService` пересчитывает ресурсоемкие агрегаты панели управления (общие количества с разделением на входящие и исходящие, количества по аккаунтам, количество доменов аккаунтов, стандартную серию графиков с ее топ отправителями, размер базы данных) в таблицу базы данных `DashboardStatsCache`. В инсталляциях с несколькими миллионами писем панель управления считывает эти подготовленные значения вместо агрегации всего архива в пути запроса, что превращает первую загрузку длительностью ~10 секунд в миллисекунды. Эндпоинт графика отвечает на выбор по умолчанию (месяцы за один год, входящие отправители, текущий период) из той же строки, поэтому при возврате к нему отображаются числа первой отрисовки; любой другой выбор вычисляется по запросу и хранится в вышеупомянутом кэше в оперативной памяти. По умолчанию `15` минут. Установите `0`, чтобы отключить фоновое обновление; в этом случае панель управления снова будет вычислять статистику в реальном времени (с применением вышеупомянутого кэша в оперативной памяти). Отображаемые значения могут отставать от фактического состояния архива на величину, равную настроенному интервалу. Строка, вычисленная с другими значениями `ShowDirectionSplits` или `SelectablePeriods`, отличными от текущих, не используется; панель управления вычисляет данные в реальном времени до следующего обновления.

### 🔄 Jobs Settings {#jobs-settings}
- `Jobs__RefreshSeconds`: Как часто страница фоновых задач перезагружается сама по себе, пока открыта вкладка браузера. По умолчанию установлено `30` секунд. Установите `0`, чтобы отключить автоматическую перезагрузку и обновлять страницу вручную. Каждая перезагрузка перестраивает страницу из всех восьми источников задач, поэтому при установках с большим количеством аккаунтов более длительный интервал снижает нагрузку, которая умножается на каждую открытую вкладку на этой странице.

### 🗃️ Настройки Npgsql {#npgsql-settings}
- `Npgsql__CommandTimeout`: Таймаут для команд базы данных в секундах.

### 📥 Настройки загрузки {#upload-settings}
- `Upload__MaxFileSizeGB`: Максимальный размер файла для загрузки в ГБ.
- `Upload__KeepAliveTimeoutHours`: Время ожидания (keep alive timeout) для загрузок в часах.
- `Upload__RequestHeadersTimeoutHours`: Время ожидания для заголовков запроса в часах.

### 📂 Настройки локального импорта {#local-import-settings}
- `LocalImport__AllowedPaths__0`, `LocalImport__AllowedPaths__1` и т. д.: Белый список локальных директорий, из которых командам импорта CLI (`--import-mbox`, `--import-eml`) разрешено считывать файлы. Каждая запись представляет собой путь внутри контейнера. Вы должны смонтировать ваши файлы для импорта в одну из этих директорий, используя Docker volumes. По умолчанию: `/data/import` (автоматически устанавливается `/app/uploads` в качестве резервного варианта).
  - При использовании `docker exec` для запуска команды импорта путь к файлу, переданный через `--file`, должен находиться в пределах одного из этих разрешенных путей.
  - Эта мера безопасности предотвращает произвольный доступ к файловой системе из команд CLI.
  - Для различных источников импорта можно настроить несколько путей.
  - Подробные инструкции по использованию см. в разделе [CLI commands](CLI.md).

### 📬 SMTP Ingest Settings {#smtp-ingest-settings}

Необязательный SMTP-слушатель принимает почту, передаваемую вышестоящим MTA, и архивирует её в сопоставленные аккаунты. По умолчанию он отключен и никогда не отправляет почту. См. [SMTP Ingest guide](SmtpIngest.md) для ознакомления с правилами сопоставления, пошаговым руководством по журналированию Mailcow и TLS.
- `SmtpIngest__Enabled`: Включает слушатель (по умолчанию `false`).
- `SmtpIngest__Endpoints__0__Address`, `SmtpIngest__Endpoints__0__Port` и т. д.: Слушающие сокеты. Повторите блок для создания более чем одной конечной точки. Адрес по умолчанию `127.0.0.1`, порт по умолчанию `2525`.
- `SmtpIngest__Endpoints__0__ImplicitTls`: `true` ожидает TLS с первого байта (SMTPS); `false` с сертификатом предлагает STARTTLS (по умолчанию `false`).
- `SmtpIngest__Endpoints__0__CertificatePath`, `SmtpIngest__Endpoints__0__CertificatePassword`: Сертификат PFX/PKCS#12 и его пароль. Без сертификата порт работает в режиме plain text.
- `SmtpIngest__MaxMessageSizeMb`: Максимально допустимый размер сообщения в МБ (по умолчанию `100`).
- `SmtpIngest__DefaultFolder`: Имя папки, в которой хранится архивированное письмо (по умолчанию `INBOX`).
- `SmtpIngest__AcceptUnknownRecipients`: `true` принимает несопоставленного получателя и сбрасывает сообщение с ответом `250` после DATA; `false` отклоняет его на этапе RCPT с ответом `550` (по умолчанию `true`).
- `SmtpIngest__RequireAuthentication`, `SmtpIngest__Username`, `SmtpIngest__Password`: Требуют AUTH с использованием одной настроенной учетной записи (по умолчанию `false`). Каждая конечная точка требует сертификата (`CertificatePath`): `AUTH` предлагается только через TLS, а без сертификата каждое сообщение отклоняется с ответом `530`. См. [Authentication needs TLS](SmtpIngest.md#authentication-needs-tls).
- `SmtpIngest__DeliveryLogRetentionDays`: Возраст в днях, после которого строки в журнале доставки удаляются при обслуживании базы данных (по умолчанию `30`, `0` сохраняет их).

### 📄 Настройки импорта CSV {#csv-import-settings}
- `CsvImport__MaxRows`: Максимальное количество строк CSV (почтовых ящиков), обрабатываемых за один массовый импорт. По умолчанию установлено `5000`. Увеличьте это значение для крупных развертываний; уменьшите его, чтобы ограничить влияние одного запуска импорта на нагрузку базы данных.
- `CsvImport__MaxFileSizeBytes`: Максимально допустимый размер (в байтах) загружаемого CSV-файла. По умолчанию установлено `10000000` (10 MB). При необходимости измените это значение, чтобы оно соответствовало вашим лимитам загрузки.
- Подробные инструкции по использованию массового импорта IMAP-аккаунтов через CSV см. в [Account Import Guide](Account-Import.md).

### 📤 Настройки экспорта аудита {#audit-export-settings}
Настройки для страницы экспорта данных аудита (только для администраторов, доступна со страницы Logs). Экспорт создает ZIP-пакет с табличными массовыми данными (INDEX.XML + таблицы CSV + DTD) из существующего архива для внешних инструментов аудита. Подробности использования см. в [Audit Data Export Guide](AuditExport.md).
- `AuditExport__DataSupplierName`: Значение по умолчанию для поля формы "Data supplier name", которое идентифицирует вашу организацию в экспортируемом индексном файле. По умолчанию: пусто.
- `AuditExport__DataSupplierLocation`: Значение по умолчанию для поля формы "Data supplier location" (например, местонахождение компании). По умолчанию: пусто.
- `AuditExport__Comment`: Значение по умолчанию для поля формы "Comment", которое включается в виде свободного текста в экспортируемый индексный файл. По умолчанию: пусто.
- `AuditExport__OutputDirectory`: Директория, где хранятся сгенерированные ZIP-файлы. Относительные пути разрешаются относительно корня контента приложения. По умолчанию: `exports/audit`.
- `AuditExport__RetentionDays`: Количество дней, по истечении которых завершенные файлы экспорта удаляются ежедневной очисткой. По умолчанию: `30`.
- `AuditExport__MaxRangeYears`: Максимально допустимый интервал между датой начала и датой окончания периода экспорта. По умолчанию: `10`.
- Поля формы заполняются на основе этих значений по умолчанию, но могут быть изменены для каждого отдельного экспорта.
- Каждый экспорт записывает запись о начале и запись о результате в лог доступа (тип "Audit Data Export"), поэтому история является безопасной с точки зрения версий без каких-либо изменений схемы БД.

### 🔒 Deletion Policy Settings {#deletion-policy-settings}
- `DeletionPolicy__DeletionAllowed`: Определяет, разрешено ли ручное удаление архивированных писем (true/false). По умолчанию установлено `true`. При значении `false`:
  - Все архивированные письма блокируются (`IsLocked = true`) при запуске через триггер комплаенса базы данных, что предотвращает любое изменение или удаление на уровне базы данных.
  - Ручное удаление (единичное и массовое) блокируется на уровне приложения с выводом сообщения об ошибке.
  - Значение по умолчанию для столбца корректируется таким образом, чтобы вновь импортированные письма также блокировались.
  - Текущее состояние политики записывается в таблицу AccessLogs при каждом запуске (отображается на странице Logs как записи "Deletion Policy") для обеспечения возможности аудита.
  - Удаление по локальному сроку хранения (retention) является исключением: письма, подпадающие под настроенный период хранения, по-прежнему удаляются (они разблокируются непосредственно перед удалением в процессе выполнения retention).
- `DeletionPolicy__MaxBulkDeleteEmails`: Верхний предел для одного массового удаления на основе фильтра (*Delete all matches*). По умолчанию `100000`. Если фильтр находит больше писем, чем разрешено, он отклоняется с сообщением о необходимости сузить область поиска; задача никогда не обрезает список молча. Письма, заблокированные политикой хранения, пропускаются и фиксируются в статусе задачи, а не разблокируются. Задача повторно проверяет этот лимит и `DeletionPolicy__DeletionAllowed` при запуске, поэтому задача, поставленная в очередь до изменения политики, остановится, а не будет выполнена со старой настройкой.
- `DeletionPolicy__RequireReason`: Когда `true`, каждое ручное удаление письма (одиночное удаление, удаление выбранных, удаление всех совпадений) требует указания непустой причины длиной не более 500 символов. Обрезанная причина сохраняется в записи лога доступа при удалении (`AccessLogs.DeletionReason`), отображается на странице Logs и возвращается через admin REST API. По умолчанию `false`, что оставляет существующий процесс удаления без изменений.
- **Immutability protection:** Когда `IsLocked = true`, триггер комплаенса базы данных (`prevent_locked_email_changes`) блокирует ЛЮБОЕ изменение строки письма — защищены все столбцы, а не только фиксированный список полей. Единственными исключениями являются столбцы `IsLocked` (чтобы оставалась возможность разблокировки для удаления по сроку хранения и применения политики при запуске) и `FolderName` (чтобы IMAP-синхронизация могла обновить папку при перемещении письма на стороне сервера). Защита не зависит от конкретных столбцов (сравнение на основе JSONB) и автоматически охватывает будущие изменения схемы.

### 🕐 Настройки часового пояса {#timezone-settings}
- `TimeZone__DisplayTimeZoneId`: Часовой пояс, используемый для отображения временных меток электронных писем в интерфейсе. Используются идентификаторы часовых поясов IANA (например, "Europe/Berlin", "Asia/Tokyo"). По умолчанию установлено "Etc/UCT" для обеспечения обратной совместимости. При импорте писем временные метки будут преобразованы в этот часовой пояс для целей отображения.

### 🎉 ReleaseNotes Settings (Version Update Splash Screen) {#releasenotes-settings-version-update-splash-screen}
- `ReleaseNotes__AppVersion`: Строка версии, которую сообщает этот экземпляр. Она сопоставляется с тегами релизов GitHub и определяет, существует ли более новая версия. Если поле пустое, для списка изменений используется версия скомпилированной сборки, а подсказка об обновлении остается выключенной.
- `ReleaseNotes__Enabled`: Включить или выключить всплывающее окно обновления версии (true/false). По умолчанию установлено `true`. При включении администраторы увидят одноразовое модальное окно со списком изменений после обновления приложения, в котором отображаются примечания к релизу, полученные из GitHub Releases для текущей версии. Каждый администратор может закрыть это окно, и оно появится снова только для новой версии. Установите `false`, чтобы полностью отключить эту функцию, включая подсказку об обновлении.
- `ReleaseNotes__UpdateHintEnabled`: Показывать администраторам небольшое уведомление (toast) в нижнем правом углу, когда GitHub публикует более новый стабильный релиз, чем установленная версия (true/false). По умолчанию установлено `true`. Уведомление содержит ссылку на этот релиз и закрывается в браузере для каждой версии отдельно. Черновики (drafts) и предварительные релизы (prereleases) игнорируются. Требуется `ReleaseNotes__AppVersion`; без этого параметра подсказка не будет показана.
- `ReleaseNotes__UpdateCheckIntervalHours`: Как часто обновляется список релизов GitHub, в часах. По умолчанию установлено `6`. Более короткий интервал позволяет быстрее увидеть новый релиз в работающем в длительное время экземпляре, более длинный — сокращает количество вызовов GitHub API. Минимум — `1`.
- `ReleaseNotes__RequestTimeoutSeconds`: Тайм-аут для одного запроса к GitHub API, в секундах. По умолчанию установлено `10`. Если время истекает, список изменений и подсказка об обновлении остаются выключенными для этой попытки вместо удержания запроса открытым; следующая проверка будет выполнена повторно.

### 🔧 Настройки обслуживания базы данных {#database-maintenance-settings}
- `DatabaseMaintenance__Enabled`: Включить или отключить автоматическое ежедневное обслуживание базы данных (true/false). По умолчанию — `false`. При включении система будет автоматически выполнять операции VACUUM ANALYZE для оптимизации производительности базы данных и предотвращения разрастания (bloat). Для получения более подробной информации см. [Руководство по обслуживанию базы данных](DatabaseMaintenance.md).
- `DatabaseMaintenance__DailyExecutionTime`: Время суток, в которое должно выполняться обслуживание базы данных, в 24-часовом формате (HH:mm). По умолчанию — `02:00`. Выбирайте время с низкой активностью системы.
- `DatabaseMaintenance__TimeoutMinutes`: Максимальное время, разрешенное для операций обслуживания, в минутах. По умолчанию — `30`. Увеличьте это значение для более крупных баз данных.

### 🧬 Attachment Deduplication Settings {#attachment-deduplication-settings}

Дедупликация вложений сохраняет полезную нагрузку каждого уникального вложения только один раз (с использованием адресации по содержимому через SHA-256) и является **основной функцией, которая всегда включена** — переключатель вкл/выкл намеренно отсутствует. Можно настраивать только параметры пакетной обработки/планирования, приведенные ниже. Полную информацию см. в [Attachment Deduplication Guide](AttachmentDeduplication.md).

- `AttachmentDeduplication__BatchSize`: Количество существующих вложений, переносимых за одну транзакцию во время разовой фоновой миграции ранее существовавших данных. По умолчанию — `200`. Большие значения ускоряют миграцию, но увеличивают потребление памяти и нагрузку на БД за один пакет.
- `AttachmentDeduplication__DelayBetweenBatchesMs`: Необязательная пауза (в миллисекундах) между пакетами миграции для ограничения нагрузки на базу данных в нагруженных системах. По умолчанию — `0` (без паузы).
- `AttachmentDeduplication__StartupDelaySeconds`: Задержка (в секундах) после запуска приложения перед началом фоновой миграции, чтобы дать время на завершение миграции схемы. По умолчанию — `20`.
- `AttachmentDeduplication__OrphanCleanupIntervalHours`: Интервал (в часах) постоянно работающей сборки мусора, которая удаляет полезную нагрузку вложений, на которые больше не ссылается ни одно электронное письмо. По умолчанию — `12`. Этот процесс выполняется независимо от `DatabaseMaintenance__Enabled`.
- `AttachmentDeduplication__CommandTimeoutSeconds`: Тайм-аут команды базы данных (в секундах) для операций пакетов миграции (INSERT с хешированием SHA-256 и UPDATE). По умолчанию — `300` (5 минут). Увеличьте это значение для очень больших баз данных или вложений, или уменьшите его, если хотите более быстрого обнаружения ошибок. Если пакет все равно завершается по тайм-ауту, служба автоматически повторяет попытку, уменьшив размер пакета вдвое.

### 💾 Настройки хранения аккаунтов {#account-storage-settings}

Отображение хранилища для каждого аккаунта показывает использование дискового пространства базы данных (все поля почты + вложения) для каждого аккаунта в таблице "Account Overview" на Dashboard и в таблице "Show All" в MailAccounts. Фоновая служба autark (`AccountStorageRefreshService`) вычисляет значения, суммируя PostgreSQL `pg_column_size` по каждой колонке (охватывая все поля письма без чтения тел писем), и кэширует их в таблице `AccountStorageCache`. Эта служба работает независимо от `DatabaseMaintenance__Enabled`.

- `AccountStorage__Enabled`: Включить или выключить службу обновления данных о хранилище (true/false). По умолчанию — `true`. Если служба включена, при запуске она выполняет возобновляемое заполнение (backfill) для ожидающих аккаунтов (безопасно при сбоях благодаря `AccountStorageBackfillState`), а затем проводит ежедневное полное обновление. Если служба выключена, значения хранилища обновляются только при синхронизации, импорте или удалении электронных писем, но отображаемые значения со временем могут устареть.
- `AccountStorage__DailyExecutionTime`: Время суток (24-часовой формат `HH:mm`) для ежедневного полного обновления всех аккаунтов. По умолчанию — `02:30`. Выбирайте время в периоды низкой активности системы.
- `AccountStorage__BackfillDelayMs`: Задержка (в миллисекундах) между аккаунтами во время начального заполнения при запуске. По умолчанию — `5000`. Меньшие значения ускоряют заполнение, но увеличивают нагрузку на базу данных; увеличьте это значение для очень больших архивов, чтобы избежать перегрузки базы данных.
- `AccountStorage__RefreshBatchDelayMs`: Задержка (в миллисекундах) между аккаунтами во время ежедневного полного обновления. По умолчанию — `1000`. Меньшие значения ускоряют обновление, но увеличивают нагрузку на базу данных; увеличьте это значение для очень больших архивов.
- `AccountStorage__CommandTimeoutSeconds`: Тайм-аут команды базы данных (в секундах) для расчета хранилища по каждому аккаунту (`pg_column_size` по всем строкам аккаунта). По умолчанию — `300` (5 минут). Расчет считывает каждую строку письма, включая данные TOAST, что может занять более минуты на очень больших архивах (250k+ писем); предыдущее значение по умолчанию Npgsql в 30 секунд приводило к незаметному сбою обновления, из-за чего на панели управления отображались устаревшие значения. Увеличьте это значение, если расчет все еще завершается по тайм-ауту в вашем архиве.

> 💡 **Примечание**: Значения хранилища обновляются сразу после каждой синхронизации, импорта или удаления по правилам хранения, поэтому отображаемые значения остаются актуальными даже без ежедневного обновления. Ежедневное обновление служит страховкой, которая обрабатывает исключительные случаи (например, прямые изменения в базе данных).

### 📝 Logging Settings {#logging-settings}

- `Logging__LogLevel__Default`: Уровень логирования по умолчанию для приложения. Доступные уровни: `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical`, `None`. По умолчанию установлен `Information`.
- `Logging__LogLevel__Microsoft_AspNetCore`: Уровень логирования для сообщений фреймворка ASP.NET Core. По умолчанию установлен `Warning`.
- `Logging__LogLevel__Microsoft_EntityFrameworkCore_Database_Command`: Уровень логирования для команд базы данных Entity Framework. По умолчанию установлен `Warning`.

### 🛡️ Security Settings {#security-settings}
- `AllowedHosts`: Список имен хостов, разделенных точкой с запятой, которым разрешено обслуживаться приложением. Это помогает предотвратить атаки через HTTP Host header. Пример: `AllowedHosts=mailarchiver.example.com;www.mailarchiver.example.com`. **Важно**: Не используйте `*` в производственных средах, так как это отключает проверку заголовка host.

#### 🔐 Credential Encryption at Rest {#credential-encryption-at-rest}
Учетные данные почтовых аккаунтов (пароль IMAP, client secret M365 и токены MSA OAuth) могут быть зашифрованы в базе данных. Ключ шифрования хранится **вне** базы данных (переменная окружения / Docker secret), поэтому одного дампа базы данных недостаточно для чтения учетных данных.

- `Security__CredentialEncryptionKey`: Ключ шифрования в формате Base64, 256 бит (32 байта). Сгенерируйте его с помощью:
  ```bash
  openssl rand -base64 32
  ```
  Установите значение как переменную окружения (рекомендуется: `Security__CredentialEncryptionKey` в вашем compose file или окружении контейнера). Приложение не поддерживает Docker secrets в стиле `_FILE` — если вы используете Docker secret, смонтируйте его и загрузите его содержимое в переменную окружения в вашем entrypoint. Никогда не фиксируйте ключ в `appsettings.json`. Когда ключ настроен, учетные данные шифруются при записи, а фоновая служба один раз шифрует существующие учетные данные в открытом виде.
- `Security__EncryptAccountCredentials`: Включить или отключить шифрование новых/обновленных значений учетных данных (true/false). По умолчанию — `true`. Если ключ не настроен, учетные данные хранятся в виде открытого текста, и при запуске записывается предупреждение — существующие установки не пострадают до тех пор, пока не будет предоставлен ключ.
- `Security__CredentialEncryptionBackfill`: Должна ли фоновая служба шифровать существующие учетные данные в открытом виде при запуске (true/false). По умолчанию — `true`. Без настроенного ключа действие не выполняется.
- `Security__CredentialEncryptionKeyPrevious`: Необязательный предыдущий ключ, используется только для расшифровки значений, зашифрованных им (для ротации ключей). Новые значения всегда шифруются с помощью `Security__CredentialEncryptionKey`.

  > ⚠️ **Key rotation**: после ротации держите `Security__CredentialEncryptionKeyPrevious` настроенным **до тех пор, пока каждая учетная запись не будет перезаписана** (например, путем редактирования аккаунта или автоматического обновления токена OAuth) — существующие значения, зашифрованные старым ключом, *не* перешифровываются автоматически новым ключом. Как только вы удалите предыдущий ключ, любые учетные данные, все еще зашифрованные им, станут нечитаемыми, и их придется вводить заново. Пока он настроен, его нужно хранить так же надежно, как и текущий ключ.

> ⚠️ **Keep the key safe**: Без ключа зашифрованные учетные данные невозможно восстановить, их придется вводить заново. Делайте резервную копию ключа вместе с (но отдельно от) резервными копиями вашей базы данных.
>
> 💡 **Existing installations**: Обновляйтесь безопасно — пока `Security__CredentialEncryptionKey` не установлен, ничего не меняется. Установите ключ, когда будете готовы; существующие учетные данные в открытом виде останутся доступными и будут зашифрованы в фоновом режиме.

### 🔐 OIDC Configuration {#oidc-configuration}

Для получения подробных инструкций по настройке аутентификации OpenID Connect см. [OIDC Implementation Guide](OIDC_Implementation.md).

#### Basic OIDC Settings {#basic-oidc-settings}
- `OAuth__Enabled`: Включить или выключить аутентификацию OIDC (true/false)
- `OAuth__Authority`: URL-адрес authority OpenID Connect (например, https://sts.windows.net/{TENANT-ID}/ для Azure AD)
- `OAuth__ClientId`: client ID, назначенный вашим поставщиком удостоверений
- `OAuth__ClientSecret`: client secret, назначенный вашим поставщиком удостоверений
- `OAuth__DisplayName`: Необязательное отображаемое имя, которое будет показано на кнопке входа OIDC и странице автоматического перенаправления (например, `PocketID SSO`). Если не указано, используется стандартная метка "Login with OAuth".
- `OAuth__ClientScopes__0`: Первый scope, запрашиваемый у поставщика удостоверений (openid)
- `OAuth__ClientScopes__1`: Второй scope, запрашиваемый у поставщика удостоверений (profile)
- `OAuth__ClientScopes__2`: Третий scope, запрашиваемый у поставщика удостоверений (email)
- `OAuth__ResponseMode`: Необязательный response mode запроса авторизации (`query`, `fragment` или `form_post`). По умолчанию используется `form_post`, значение по умолчанию для ASP.NET Core. Установите `query` для провайдеров, которые не поддерживают `form_post`, таких как Synology SSO Server. См. [Provider Compatibility](OIDC_Implementation.md#provider-compatibility).
- `OAuth__AutoApproveUsers`: Автоматически одобрять новых OIDC-пользователей без необходимости ручного подтверждения администратором (true/false). По умолчанию `false`.

#### User Provisioning Settings {#user-provisioning-settings}
- `OAuth__AutoApproveUsers`: Автоматически одобрять новых OIDC-пользователей без необходимости ручного подтверждения администратором (true/false). По умолчанию `false`. Если включено, пользователи, прошедшие аутентификацию через OIDC-провайдера, немедленно активируются и получают доступ к приложению. Если выключено (по умолчанию), новые OIDC-пользователи создаются как неактивные и требуют ручной активации администратором. См. [Auto-Approve OIDC Users](OIDC_Implementation.md#auto-approve-oidc-users) для получения подробной информации.
- `OAuth__AdminEmails__0`, `OAuth__AdminEmails__1` и т. д.: Адреса электронной почты, которые должны быть автоматически назначены администраторами. Пользователи с этими адресами электронной почты будут созданы как активные администраторы при первом входе через OAuth, минуя обычный процесс одобрения. Сопоставление адресов электронной почты нечувствительно к регистру.

#### Passwordless Login Settings {#passwordless-login-settings}
- `OAuth__DisablePasswordLogin`: Отключить вход по имени пользователя/паролю (true/false). По умолчанию `false`. Если включено, форма пароля скрывается, **и** сервер отклоняет каждый POST-запрос пароля, поэтому доступен только вход через OAuth. Требуется `OAuth__Enabled=true`. Если OAuth отключен, эта настройка не имеет эффекта.
- `OAuth__AutoRedirect`: Автоматически перенаправлять пользователей к OAuth-провайдеру (true/false). По умолчанию `false`. Требуется, чтобы `OAuth__DisablePasswordLogin` было установлено в `true`. Перед перенаправлением пользователи увидят короткий экран загрузки.

#### Example: Full OIDC-First Configuration {#example-full-oidc-first-configuration}
```yaml
environment:
  - OAuth__Enabled=true
  - OAuth__Authority=https://login.microsoftonline.com/YOUR_TENANT_ID/v2.0
  - OAuth__ClientId=your-client-id
  - OAuth__ClientSecret=your-client-secret
  - OAuth__DisplayName=PocketID SSO
  - OAuth__ClientScopes__0=openid
  - OAuth__ClientScopes__1=profile
  - OAuth__ClientScopes__2=email
  - OAuth__DisablePasswordLogin=true
  - OAuth__AutoRedirect=true
  - OAuth__AutoApproveUsers=true
  - OAuth__AdminEmails__0=admin@example.com
  - OAuth__AdminEmails__1=manager@example.com
```

## 🔐 Конфигурация Kestrel HTTPS (необязательно) {#kestrel-https-configuration-optional}

Хотя приложение предназначено для доступа через обратный прокси-сервер с HTTPS, вы также можете настроить веб-сервер Kestrel на использование сертификатов SSL/TLS. Это обеспечит сквозное шифрование между обратным прокси-сервером и контейнером приложения.

### Шаги конфигурации {#configuration-steps}

1. **Сгенерируйте или получите SSL-сертификат** в формате PFX (например, `localhost.pfx`)

2. **Добавьте следующие переменные окружения** в ваш `docker-compose.yml` для сервиса `mailarchive-app`:

```yaml
environment:
  # Kestrel HTTPS Settings
  - Kestrel__Endpoints__Http__Url=http://0.0.0.0:5000
  - Kestrel__Endpoints__Https__Url=https://0.0.0.0:5001
  - Kestrel__Endpoints__Https__Certificate__Path=/https/localhost.pfx
  - Kestrel__Endpoints__Https__Certificate__Password=MyPassword
```

3. **Обновите сопоставление портов** в сервисе `mailarchive-app`:

```yaml
ports:
  - "5000:5000"
  - "5001:5001"  # HTTPS port
```

4. **Добавьте сопоставление томов** для сертификата:

```yaml
volumes:
  - ./data-protection-keys:/app/DataProtection-Keys
  - ./certs:/https  # Certificate directory
```

5. **Поместите файл вашего сертификата** (например, `localhost.pfx`) в директорию `./certs` на вашей хост-системе.

### Объяснение переменных окружения {#environment-variable-explanations}

- `Kestrel__Endpoints__Http__Url`: URL-адрес конечной точки HTTP (по умолчанию: http://0.0.0.0:5000)
- `Kestrel__Endpoints__Https__Url`: URL-адрес конечной точки HTTPS (по умолчанию: https://0.0.0.0:5001)
- `Kestrel__Endpoints__Https__Certificate__Path`: Путь к файлу сертификата PFX внутри контейнера
- `Kestrel__Endpoints__Https__Certificate__Password`: Пароль для файла сертификата PFX

> 💡 **Примечание**: Эта конфигурация является необязательной. Если вы используете обратный прокси-сервер с HTTPS (рекомендуется), взаимодействие между обратным прокси-сервером и приложением может оставаться по HTTP. Однако для обеспечения максимальной безопасности в критически важных средах вы можете захотеть включить HTTPS также и на Kestrel, чтобы зашифровать весь путь передачи данных.

## 🔑 Управление секретами для продакшена {#secrets-management-for-production}

Жесткое кодирование конфиденциальных данных, таких как пароли базы данных, учетные данные администратора и секреты OAuth client, непосредственно в `docker-compose.yml` является риском безопасности, особенно если файл попадает в систему контроля версий. Рекомендуемый подход — вынести эти значения во внешний `.env` файл, который Docker Compose загружает автоматически.

### 📄 Файл `.env` {#the-env-file}

Создайте `.env` файл в том же каталоге, что и ваш `docker-compose.yml`, со следующим содержимым:

```env
# Database
POSTGRES_PASSWORD=YourSecureDBPassword123!

# Admin Account
AUTH_USERNAME=admin
AUTH_PASSWORD=YourSecureAdminPassword456!

# OIDC / OAuth Secrets
OAUTH_CLIENT_SECRET=YourOAuthClientSecret

# Credential Encryption at Rest (generate with: openssl rand -base64 32)
CREDENTIAL_ENCRYPTION_KEY=YourBase64Encoded32ByteKey

# Kestrel HTTPS (optional)
KESTREL_CERT_PASSWORD=YourCertPassword
```

**Важно**: Docker Compose автоматически считывает `.env` файл из того же каталога — вам **не нужно** ссылаться на него вручную. Все переменные, определенные в `.env`, доступны в `docker-compose.yml` через синтаксис `${VARIABLE_NAME}`.

### 🐳 Адаптированный `docker-compose.yml` {#adapted-docker-composeyml}

`docker-compose.yml` из шагов установки следует адаптировать, чтобы использовать плейсхолдеры вместо жестко закодированных секретов:

```yaml
services:
  mailarchive-app:
    image: s1t5/mailarchiver:latest
    restart: always
    environment:
      # Database Connection
      - ConnectionStrings__DefaultConnection=Host=postgres;Database=MailArchiver;Username=mailuser;Password=${POSTGRES_PASSWORD}

      # Authentication Settings
      - Authentication__Username=${AUTH_USERNAME}
      - Authentication__Password=${AUTH_PASSWORD}
      # ... other settings remain unchanged ...

      # OIDC Configuration
      - OAuth__ClientSecret=${OAUTH_CLIENT_SECRET}

      # Credential Encryption at Rest
      - Security__CredentialEncryptionKey=${CREDENTIAL_ENCRYPTION_KEY}
    # ... ports, volumes, networks ...

  postgres:
    image: postgres:17-alpine
    restart: always
    environment:
      POSTGRES_DB: MailArchiver
      POSTGRES_USER: mailuser
      POSTGRES_PASSWORD: ${POSTGRES_PASSWORD}
    # ... volumes, networks ...
```

### 📋 Шаблон `.env.example` для администраторов {#envexample-template-for-administrators}

Создайте `.env.example` файл в вашем репозитории, который будет служить шаблоном для других администраторов. Он содержит значения-заполнители и документацию, но **не содержит реальных секретов**:

```env
# ============================================
# Mail Archiver - Environment Configuration
# ============================================
# Copy this file to .env and fill in your values.
# Never commit the actual .env file to version control!

# --- PostgreSQL ---
POSTGRES_PASSWORD=change_me_db_password

# --- Admin Account ---
AUTH_USERNAME=admin
AUTH_PASSWORD=change_me_admin_password

# --- OIDC / OAuth ---
OAUTH_CLIENT_SECRET=change_me_client_secret

# --- Credential Encryption at Rest ---
# Generate with: openssl rand -base64 32
CREDENTIAL_ENCRYPTION_KEY=change_me_base64_32_byte_key

#...and so on
```

### ✅ Лучшие практики {#best-practices}

- **Используйте `.env.example` в качестве шаблона**
- **Установите строгие права доступа к файлам** — Ограничьте доступ к файлу `.env`:
  ```bash
  chmod 600 .env
  ```
- **Используйте сложные пароли** — Генерируйте длинные случайные пароли (минимум 16 символов) с использованием букв, цифр и специальных символов.
- **Ограничьте доступ к файлу `.env`** — Только пользователь, запускающий Docker Compose, должен иметь права на чтение файла `.env`.

## 🔒 Security Notes {#security-notes}

- Используйте сложные пароли и меняйте учетные данные по умолчанию. Пароли должны быть длиной не менее 12 символов и включать в себя сочетание заглавных и строчных букв, цифр и специальных символов. Избегайте использования распространенных слов или легко угадываемой информации.
- В рабочей среде (production) рассмотрите возможность внедрения HTTPS с использованием обратного прокси-сервера.
- Рекомендуется регулярно создавать резервные копии базы данных PostgreSQL. Подробные процедуры резервного копирования и восстановления см. в [Backup and Restore Guide](BackupRestore.md).
