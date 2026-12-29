# 🛠️ Mail Archiver Setup Guide {#mail-archiver-setup-guide}

[← Back to Documentation Index](index.md)

## 📋 概述 {#overview}

本指南提供了使用 Docker Compose 设置 Mail Archiver 应用程序的详细说明。

## 🛠️ 前提条件 {#prerequisites}

- [Docker](https://www.docker.com/products/docker-desktop)
- [Docker Compose](https://docs.docker.com/compose/install/)

## 🚀 安装步骤 {#installation-steps}

1. 在您的系统上安装前置依赖。

2. 创建一个包含以下内容的 `docker-compose.yml` 文件：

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

      # MCP Server Settings (Model Context Protocol for AI agents, read-only, disabled by default)
      - Mcp__Enabled=false
      - Mcp__AllowAttachmentDownloads=true
      - Mcp__DefaultPageSize=20
      - Mcp__MaxResults=100
      - Mcp__MaxAttachmentBytes=10000000
      - Mcp__AllowMessageDownloads=true
      - Mcp__MaxMessageBytes=10000000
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

3. 编辑 `docker-compose.yml` 中的数据库配置，并在 `POSTGRES_PASSWORD` 变量和 `ConnectionString` 中设置一个安全的密码。

4. 如果您想使用身份验证（强烈建议），请定义用于管理员用户的 `Authentication__Username` 和 `Authentication__Password`。

5. 调整 `TimeZone__DisplayTimeZoneId` 环境变量以匹配您偏好的时区（默认为 "Etc/UCT"）。您可以使用任何 IANA 时区标识符（例如 "Europe/Berlin"、"Asia/Tokyo"）。

6. 可选配置 `Logging__LogLevel` 环境变量以控制应用程序日志的详细程度。有关可用选项，请参阅下文的 Logging Settings 部分。

7. 配置您选择的带有 https 和身份验证的反向代理，以确保访问应用程序的安全。

> ⚠️ **注意**：应用程序本身不提供通过 https 的加密访问！必须通过反向代理进行设置！

8. 首次启动容器：
```bash
docker compose up -d
```

9. 重启容器：
```bash
docker compose restart
```

10. 访问应用程序

11. 使用您定义的凭据登录并添加您的第一个电子邮件账户：
   - 导航至 "Email Accounts" 部分
   - 点击 "New Account"
   - 输入您的服务器详情和凭据
   - 保存并开始归档！
   - 如果需要，可以创建其他用户并分配账户。

## 📚 环境变量说明 {#environment-variable-explanations}

### 🗄️ 数据库连接 {#database-connection}
- `ConnectionStrings__DefaultConnection`: 连接到 PostgreSQL 数据库的连接字符串。根据需要修改 `Host`、`Database`、`Username` 和 `Password` 的值。

### 🔐 Authentication Settings {#authentication-settings}

- `Authentication__Username`: 管理员账户的用户名。
- `Authentication__Password`: 管理员账户的密码。
- `Authentication__SessionTimeoutMinutes`: 会话超时时间（以分钟为单位）。这适用于非持久性登录 Cookie；在登录表单上勾选 **Remember Me** 的用户将获得一个有效期为固定 7 天的持久性 Cookie。请参阅 [User Management → Remember Me](UserManagement.md#staying-signed-in-the-remember-me-checkbox)。
- `Authentication__CookieName`: 身份验证 Cookie 的名称。
- `Authentication__CookieSameSite`: 配置身份验证、会话和 CSRF 保护 Cookie 的 SameSite 属性。有效值为：
  - `Strict` (默认): 最高安全性。Cookie 仅在同站请求中发送。从外部链接（例如点击另一个网站的链接）导航到应用程序时可能会导致问题，因为现有会话将无法被识别。
  - `Lax`: 使用反向代理时推荐使用。Cookie 会随顶级导航和同站请求一起发送，允许用户通过外部链接访问应用程序，同时保持对 POST 请求的 CSRF 保护。
  - `None`: Cookie 会随所有请求发送。需要 HTTPS 和 `Secure` 属性。仅在您有特定的跨站需求并了解安全影响时才使用此项。

### 🔌 REST API Settings {#rest-api-settings}

可选的只读 REST API **默认是禁用状态**。完整参考请参见 [REST API guide](API.md)。
- `Api__Enabled`: 只读 REST API 的主开关（默认 `false`）。当为 `false` 时，所有 `/api/*` 路由均返回 `404`。
- `Api__AllowAttachmentDownloads`: 允许通过 API 下载附件字节（默认 `true`）。当为 `false` 时，附件端点返回 `403`。
- `Api__AllowMessageDownloads`: 允许通过 API 下载完整邮件，包括重建的 `/eml` 和原始的 `/raw`（默认 `true`）。当为 `false` 时，两个端点均返回 `403`。完整邮件包含其附件，因此该开关与 `Api__AllowAttachmentDownloads` **都必须** 设置为 `true`；关闭其中任何一个都会禁用这两个端点。
- `Api__EnableSwaggerUi`: 在 `/apidocs` 暴露 Swagger UI，并在 `/apidocs/spec/v1.json` 暴露 OpenAPI 文档（默认 `true`）。两者都需要已登录的浏览器会话。
- `Api__DefaultPageSize`: 未指定时，列表端点的默认分页大小（默认 `20`）。
- `Api__MaxPageSize`: 允许的最大分页大小；较大的请求将被限制（默认 `100`）。
- `Api__RateLimitPerMinute`: 每个 API 密钥每分钟的固定窗口请求预算（默认 `120`）。

### 🤖 MCP Server Settings {#mcp-server-settings}

可选的 MCP (Model Context Protocol) 服务器通过 Streamable HTTP 传输层向 AI 代理提供与 REST API 相同的只读邮件访问权限。它**默认是禁用的**。完整参考请参见 [MCP guide](MCP.md)。MCP 复用与 REST API 完全相同的 API 密钥（`ma_...` bearer tokens）以及相同的每个用户的账户访问范围限制。
- `Mcp__Enabled`: MCP 服务器的主开关（默认 `false`）。当 `false` 时，`/mcp` 端点返回 `404`。
- `Mcp__AllowAttachmentDownloads`: 允许 `get_attachment` 工具返回附件字节（默认 `true`）。当 `false` 时，该工具会返回错误。
- `Mcp__DefaultPageSize`: 当调用者省略 `pageSize` 时，`search_emails` 使用的默认分页大小（默认 `20`）。
- `Mcp__MaxResults`: `search_emails` 分页大小的上限；较大的值会被限制（默认 `100`）。
- `Mcp__MaxAttachmentBytes`: `get_attachment` 工具将以 base64 形式内联返回的最大附件大小（以字节为单位）；较大的附件将被拒绝（默认 `10000000` ≈ 10 MB）。
- `Mcp__AllowMessageDownloads`: 允许 `get_email_eml` 和 `get_email_raw` 工具返回完整消息（默认 `true`）。当 `false` 时，工具会返回错误。完整消息包含其附件，因此该开关和 `Mcp__AllowAttachmentDownloads` **都**必须为 `true`；关闭其中任何一个都会禁用这两个工具。
- `Mcp__MaxMessageBytes`: `get_email_eml` 和 `get_email_raw` 工具将内联返回的最大消息大小（以字节为单位）；较大的消息将被拒绝（默认 `10000000` ≈ 10 MB）。
- `Mcp__RateLimitPerMinute`: 每个 API 密钥每分钟的固定窗口请求预算（默认 `120`）。

### 📨 MailSync Settings {#mailsync-settings}
- `MailSync__IntervalMinutes`: 电子邮件同步之间的间隔（分钟）。这是全局默认值；每个账户都可以在 Create/Edit 页面单独覆盖此设置（留空则使用此默认值）。
- `MailSync__FullSyncIntervalHours`: 可选的自动全量同步全局默认值，单位为小时。如果未设置（默认值），除非在 Create/Edit 页面设置了针对每个账户的 `FullSyncIntervalHours` 值，否则不会运行自动全量同步。针对每个账户的值会覆盖此全局默认值。
- `MailSync__TimeoutMinutes`: 每个账户的同步超时时间（分钟）。运行时间过长的同步会在下一个消息边界处停止，保留其检查点并在下次运行时恢复；该任务将被报告为 `Timed Out`，且 `LastSync` 不会推进。此设置仅适用于计划同步，从 UI 启动的同步（手动同步或全量同步）不会有超时限制。`0`（默认值）或任何非正值表示不设置超时。如果您同步大型邮箱，请在升级前检查此值。参见 [Synchronization.md](Synchronization.md#-stopping-a-sync-early)。
- `MailSync__ConnectionTimeoutSeconds`: IMAP 连接的连接超时时间（秒）。
- `MailSync__CommandTimeoutSeconds`: IMAP 命令的命令超时时间（秒）。
- `MailSync__AlwaysForceFullSync`: 是否始终强制进行全量同步 (true/false)。
- `MailSync__IgnoreSelfSignedCert`: 是否忽略自签名证书 (true/false)。
- `MailSync__MaxConcurrentSyncs`: 可以同时运行多少个账户同步。默认值为 `1`（顺序执行，向后兼容）。调度器会在插槽空闲时立即填充，而不是等待整个批次完成，因此一个缓慢的邮箱不再会阻塞其他邮箱。增加此值可以并发同步多个账户 —— 请注意服务商的速率限制和本地资源占用。参见 [Synchronization.md](Synchronization.md#-how-accounts-are-scheduled)。
- `MailSync__InterAccountDelaySeconds`: 可选的错峰延迟（秒），应用于每个账户同步任务结束时。默认值为 `0`（无延迟）。用于避免在 `MaxConcurrentSyncs > 1` 时出现爆发式启动。
- `MailSync__MaxIssuesPerKind`: 每个账户页面记录每种类型问题的数量。失败的文件夹、缺失的文件夹和失败的消息是分别计数的，因此某一类型的激增不会挤掉其他类型的记录；超出预算的内容将仅计数而不保留详情。默认值为 `20`。将 `0` 切换开启可关闭详情，仅保留计数器。参见 [Synchronization.md](Synchronization.md#-observing-the-sync)。
- `MailSync__GlobalExcludedFolders__<n>`: 除了每个账户自身的排除文件夹列表外，**所有**账户都排除的文件夹。默认为空，因此不会影响现有设置。这两个列表是**累加**的 —— 如果文件夹匹配其中任何一个，就会被跳过 —— 并且两者使用相同的匹配规则：完整路径精确匹配、文件夹名称精确匹配、路径后缀匹配（因此 `Drafts` 也会匹配 `INBOX/Drafts` 和 `INBOX.Drafts`），以及当 `MailSync__ExcludeSubfolders` 开启时，匹配条目文件夹下的所有内容。匹配时不区分大小写。当从同一服务器导入多个邮箱时非常有用，否则另一种选择是在每个账户上维护完全相同的排除列表。默认情况下不排除任何文件夹；哪些名称值得列出取决于服务器及其语言。以下是包含日历和联系人文件夹的邮箱树示例：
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
- `MailSync__ExcludeSubfolders`: 排除条目是否也涵盖其名称文件夹下的子文件夹。这同时适用于每个账户的列表和安装范围内的全局列表，并适用于两种提供商。默认值为 `false`，与该选项存在之前的行为一致：条目 `Deleted Items` 仅匹配该文件夹，若要将整个树排除在存档之外，需要命名其根目录及其下方的每个文件夹。设置为 `true` 可使条目同时涵盖其下方的树 —— 此时条目 `Deleted Items` 也会将 `Deleted Items/2024` 及该分支的其他部分排除在存档之外。规则锚定在路径分隔符上，因此它匹配的是整个文件夹，而不是名称的一部分：`Archive` 涵盖 `Archive` 和 `Archive/Team`，但不会影响名为 `Team Archive Review` 的邮件文件夹。`.` 也被视为分隔符，处理方式与路径后缀规则相同。

### 📧 原始消息存储设置 {#original-message-storage-settings}

默认情况下，归档仅保留电子邮件的解析部分，因此导出的 `.eml` 是一个重构版本：传输编码、MIME 边界和标头折叠与接收到的消息不同，且 DKIM 签名不再有效。通过 `RawMessages:Enabled`，完整的原始消息也会被存储。

| 参数 | 默认值 | 用途 |
|-----------|---------|---------|
| `RawMessages__Enabled` | `false` | 存储每封新归档电子邮件的原始版本。 |
| `RawMessages__Storage` | `postgres` | 字节存储位置：`postgres` 或 `filesystem`。 |
| `RawMessages__MaxMessageSizeMb` | `50` | 较大的消息将不带原始版本进行归档。`0` = 无限制。 |
| `RawMessages__IncludeGraph` | `true` | 同时为 Microsoft 365 (Graph) 账户存储原始版本。 |
| `RawMessages__FileSystem__BasePath` | `RawMessages` | 消息文件的目录。必须指向 Docker 中的挂载卷。 |
| `RawMessages__FileSystem__ShardDepth` | `2` | 电子邮件 ID 所分布的目录层级。 |
| `RawMessages__FileSystem__VerifyChecksumOnRead` | `true` | 在每次下载时验证 SHA-256。 |
| `RawMessages__FileSystem__OrphanCleanupEnabled` | `true` | 删除没有任何电子邮件引用的消息文件。 |
| `RawMessages__FileSystem__OrphanCleanupIntervalHours` | `24` | 该清理任务运行的频率。 |
| `RawMessages__FileSystem__OrphanCleanupGraceHours` | `24` | 早于此时间的文件的永不被删除。 |
| `RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds` | `300` | 启动后第一次清理前的延迟，以防止正在写入的导入过程被收集。 |
| `RawMessages__IntegrityCheck__Enabled` | `false` | 对每个存储的原始版本运行定期的完整性检查。 |
| `RawMessages__IntegrityCheck__IntervalHours` | `168` | 全量检查运行的频率。 |
| `RawMessages__IntegrityCheck__BatchSize` | `200` | 每批次验证的消息数量；检查点按批次推进。 |
| `RawMessages__IntegrityCheck__StartupDelaySeconds` | `300` | 启动后第一次检查前的延迟。 |

通过 `RawMessages__IntegrityCheck__Enabled`，后台任务会对每个存储的原始版本进行哈希处理，并将其与归档时记录的校验和进行比较，同时在两种存储后端上进行。该任务是分批次且具备重启安全性（restart-safe）的：游标和计数器存在于单行状态记录中，因此重启后会从上次停止的地方继续，完成后的任务会在 `IntervalHours` 后重新开始。不匹配、文件缺失以及无法读取或解压缩的原始版本将以 error 级别记录并附带电子邮件 ID。失败的任务将在五分钟后从其检查点重试。

!!! warning "文件系统后端需要挂载卷"
    使用 `RawMessages__Storage=filesystem` 时，消息文件存储在数据库之外。
    如果没有绑定挂载（bind mount），它们将存在于容器的可写层中，并在下次重新创建容器时丢失，而数据库行会保留。请务必将该目录与数据库转储（dump）一起备份。

有关完整描述，请参阅 **[Original Message Storage](RawMessages.md)**：包括原始版本提供的位置、存储后端、如何使用 `--migrate-raw-storage` 在它们之间移动现有消息，以及需要备份的内容。

### 📈 Monitoring Settings {#monitoring-settings}

| Parameter | Default | Purpose |
|-----------|---------|---------|
| `Health__SyncStaleMinutes` | `0` | 启用早于此时间的账户将导致 `/api/v1/health` 报告 `Degraded`。`0` 会禁用此检查。 |
| `Metrics__Enabled` | `false` | 启用 Prometheus metrics 端点及其刷新循环。 |
| `Metrics__RefreshMinutes` | `5` | metrics 快照重建的频率。小于 1 的值将被提升至 1。 |

健康检查和 metrics 端点需要一个 admin API key 和 `Api__Enabled=true`。
容器自身的 liveness check 是无需身份验证的，且不需要配置。有关端点、metric 名称、Prometheus 配置和 Docker health check 的详细信息，请参阅 **[Health and Metrics](Monitoring.md)**。

### 📤 BatchRestore 设置 {#batchrestore-settings}

- `BatchRestore__AsyncThreshold`: 触发异步处理的邮件数量。
- `BatchRestore__MaxSyncEmails`: 同步处理的最大邮件数量。
- `BatchRestore__MaxAsyncEmails`: 异步处理的最大邮件数量。
- `BatchRestore__SessionTimeoutMinutes`: 批量恢复的会话超时时间（分钟）。
- `BatchRestore__DefaultBatchSize`: 邮件操作的默认批次大小。

### 🏢 租户管理设置 {#tenant-management-settings}

- `TenantManagement__MaxSelectedMailboxes`: 单次租户管理操作中可以添加的最大邮箱数量。默认值为 `1000`。对于规模极大的租户，可以增加此值；或者降低此值以防止意外的大规模导入。如果超过限制，操作将被拒绝并返回验证错误，且不会创建任何账户。详情请参阅 [M365 Tenant Import Guide](M365TenantImport.md)。

### 🐄 Mailcow 设置 {#mailcow-settings}

- `Mailcow__MaxSelectedMailboxes`: 单次 Mailcow 激活运行中可以配置的最大邮箱数量。默认值为 `1000`。降低此值可防止意外的大规模配置，或针对大型实例增加此值。如果超过限制，则不会创建任何账户。详情请参阅 [Mailcow Instances](Mailcow.md)。
- Mailcow 集成还需要 `Security__CredentialEncryptionKey`（参见 [Security Settings](#-security-settings)）。在禁用凭据加密时，连接实例和激活邮箱都会被拒绝，因此 API 密钥和生成的应用密码永远不会以明文形式存储。
- 需要对 Mailcow HTTPS API 以及通过 TLS 连接的 IMAP 主机（通常为端口 `993`）进行出站访问。

### 📦 BatchOperation Settings {#batchoperation-settings}
- `BatchOperation__BatchSize`: 电子邮件操作的批处理大小。
- `BatchOperation__PauseBetweenEmailsMs`: 每封电子邮件之间的暂停时间（毫秒）。
- `BatchOperation__PauseBetweenBatchesMs`: 批次之间的暂停时间（毫秒）。

### 📤 Offload Settings {#offload-settings}

[date-windowed offload](Offload.md) 的设置。所有默认值都还原了该功能存在之前的应用程序行为，因此未配置此部分的安装不会受到影响。
- `Offload__MaxConcurrentJobs`: 可以同时运行多少个还原或卸载 (offload) 作业。默认值为 `1`，这保持了作业队列一直使用的严格串行处理方式。无论此值如何，每个目标邮箱最多只能运行一个作业。
- `Offload__PrefetchMaxMessages`: 用于重复检测的目标邮箱中索引的消息数量上限。默认值为 `500000`。超过此值后，检查将缩小到单个文件夹，并记录范围已缩小的日志。
- `Offload__ExcludedSourceFolders__0`, `__1`, ...: 永远不会被卸载的源文件夹，在重命名之前进行匹配并涵盖子文件夹。默认为空。
- `Offload__FolderRenameMap__<SourceFolder>`: 重写源文件夹路径的前导段，例如 `Offload__FolderRenameMap__Sent Items=Sent`。默认为空。
- `Offload__MarkAsSeen`: 追加的邮件是否被标记为已读。默认值为 `true`，与现有的还原行为一致。

两个文件夹设置特意保持为空：在未经请求的情况下重写或丢弃文件夹会令任何已经在执行还原路径的用户感到意外。因此，在没有任何配置的情况下运行会迁移所有内容（包括垃圾邮件文件夹），并在目标文件夹旁边创建第二套特殊文件夹。

### 📊 带宽追踪设置 {#bandwidth-tracking-settings}

- `BandwidthTracking__Enabled`: 启用或禁用用于 IMAP 速率限制处理的带宽追踪 (true/false)。默认值为 `false`。启用后，系统会追踪每个账户的带宽使用情况，并在达到提供商限制时暂停同步。有关详细信息，请参阅 [Rate Limit Handling](RateLimitHandling.md)。
- `BandwidthTracking__DailyLimitMb`: 每个账户每日下载限制（单位：MB）。默认值为 `25000` (25 GB)。对于有带宽限制的提供商，请将其设置为与其速率限制相匹配的值（例如，对于每日限制约为 2500 MB 的提供商，设置为 `2500`）。当达到此限制时，系统将暂停同步。
- `BandwidthTracking__WarningThresholdPercent`: 记录警告消息的每日限制百分比。默认值为 `80`。当带宽使用率达到此百分比时，系统会记录警告，以帮助监控即将达到的限制。
- `BandwidthTracking__PauseHoursOnLimit`: 达到每日限制时暂停同步的小时数。默认值为 `24`。在此期间结束后，限制标志会自动清除并恢复同步。
- `BandwidthTracking__TrackUploadBytes`: 是否也追踪上传带宽 (true/false)。默认值为 `false`。大多数 IMAP 提供商仅限制下载，因此通常不需要此项。

### 🎯 Selection Settings {#selection-settings}
- `Selection__MaxSelectableEmails`: 一次最多可以选择的电子邮件数量。

### 👁️ View Settings (Privacy & Display) {#view-settings-privacy-display}
- `View__DefaultToPlainText`: 控制用于隐私和追踪防护的默认电子邮件视图模式 (true/false)。默认值为 `false`。
  - 当设置为 `true` 时：电子邮件默认以纯文本视图打开，防止自动加载追踪像素、外部图像和网络信标。这对于关注电子邮件追踪和隐私的用户是推荐的。
  - 当设置为 `false` 时：电子邮件默认以 HTML 视图打开，显示带有图像和样式的格式化电子邮件。
  - 用户可以使用电子邮件详情页面中的按钮在 HTML 和纯文本视图之间切换（仅在两种格式都可用时可见）。
  - “Full View”链接会遵循当前选择的视图模式。

- `View__BlockExternalResources`: 在 HTML 电子邮件视图中阻止外部资源（远程图像、外部 CSS、外部脚本、网络字体等），以防止追踪并提高隐私 (true/false)。默认值为 `false`。
  - 当设置为 `true` 时：在显示 HTML 电子邮件时会过滤掉外部资源。仅显示内联内容和 data URIs（包括通过 `cid:` 引用引用的内联附件）。
  - 当设置为 `false` 时：HTML 电子邮件将显示其所有原始外部资源。
  - **重要提示**：此设置仅影响电子邮件的**显示**。归档的电子邮件以完全未更改的状态存储在数据库中，保留所有原始内容。
  - 被阻止的资源包括：
    - 远程图像（追踪像素、托管在服务器上的外部图像）
    - 外部 CSS 样式表
    - 通过 @font-face 使用的外部字体
    - 通过 @import 使用的外部 CSS 导入
    - 外部背景图像
  - 允许的资源：
    - 作为 data: URIs 嵌入的内联图像
    - 通过 cid: URIs 引用的内联附件
    - 内联 CSS 样式和 style 标签
  - 此设置独立于 `DefaultToPlainText` 运行，在查看 HTML 电子邮件时提供额外的隐私保护层。

### 📊 Dashboard Settings {#dashboard-settings}

- `Dashboard__ShowDirectionSplits`: 计数卡片是否包含其收件和发件部分，以及账户卡片是否包含不同域的数量。默认值为 `true`。设置为 `false` 时，这些数字将不再进行计算，而是直接读取：计数器读取一个纯计数，且附件计数将停止与所关联的邮件进行连接（这是这些部分增加的唯一查询）。
- `Dashboard__SelectablePeriods`: 控制面板图表是否提供分辨率、周期以及用于移动分辨率的箭头。默认值为 `true`。设置为 `false` 时，图表将按月显示过去十二个月的数据以及整个存档的发件人，图表端点将视其不存在进行响应，且不会查找最早的发送日期。
- `Dashboard__CacheSeconds`: 计算后的控制面板统计数据（包含收件和发件拆分的总量、每个账户的计数、图表序列、热门发件人、最近邮件、数据库大小）在服务器内存缓存中保留的时间。默认值为 `60` 秒。设置为 `0` 可禁用缓存并始终重新计算统计数据。每个分辨率和周期的图表选择都会单独缓存，因此在不同选择之间切换的控制面板会为每个选择保留一个条目。在大型环境中，较高的值可以减轻数据库负载，但代价是数据可能不够实时。同步状态徽章、存储值和最近邮件列表始终实时获取，不受此缓存影响。
- `Dashboard__RefreshIntervalMinutes`: `DashboardStatsRefreshService` 后台服务重新计算昂贵的控制面板聚合数据（包含收件和发件拆分的总量、每个账户的计数、账户域的数量、带有热门发件人的默认图表序列、数据库大小）并写入 `DashboardStatsCache` 数据库表的时间间隔。在拥有数百万封邮件的安装环境中，控制面板会读取这些预处理后的值，而不是在请求路径中聚合整个存档，这能将约 10 秒的首次加载时间缩短至毫秒级。图表端点会从同一行返回默认选择（一年内的月份、收件发件人、当前周期）的数据，因此返回该选择时会显示首次绘制时的数字；所有其他选择都会在请求时进行计算，并保留在上述内存缓存中。默认值为 `15` 分钟。设置为 `0` 可禁用后台刷新；届时控制面板将再次实时计算统计数据（同时仍应用上述内存缓存）。显示的值可能会比实际存档状态滞后多达配置的间隔时间。如果计算出的行使用的 `ShowDirectionSplits` 或 `SelectablePeriods` 值与当前值不同，则不会使用该行；控制面板将一直进行实时计算，直到下一次刷新。

### 🔄 Jobs Settings {#jobs-settings}
- `Jobs__RefreshSeconds`: 当浏览器标签页打开时，后台任务页面自动刷新的频率。默认值为 `30` 秒。设置为 `0` 可关闭自动刷新，改为手动刷新。每次刷新都会从所有八个任务源重新构建页面，因此在拥有多个账户的安装环境中，设置较长的间隔可以降低负载，该负载会随着页面上打开的每个标签页而倍增。

### 🗃️ Npgsql Settings {#npgsql-settings}
- `Npgsql__CommandTimeout`: 数据库命令的超时时间（以秒为单位）。

### 📥 上传设置 {#upload-settings}
- `Upload__MaxFileSizeGB`: 上传文件的最大限制（单位：GB）。
- `Upload__KeepAliveTimeoutHours`: 上传的保持存活超时时间（单位：小时）。
- `Upload__RequestHeadersTimeoutHours`: 请求头的超时时间（单位：小时）。

### 📂 本地导入设置 {#local-import-settings}
- `LocalImport__AllowedPaths__0`, `LocalImport__AllowedPaths__1` 等：CLI 导入命令 (`--import-mbox`, `--import-eml`) 允许读取文件的本地目录白名单。每个条目都是容器内的路径。您必须使用 Docker volumes 将您的导入文件挂载到这些目录之一中。默认值：`/data/import` (自动设置为 `/app/uploads` 作为回退)。
  - 当使用 `docker exec` 运行导入命令时，通过 `--file` 提供的文件路径必须位于这些允许的路径之一之内。
  - 此安全措施可防止通过 CLI 命令进行任意文件系统访问。
  - 可以为不同的导入源配置多个路径。
  - 详细的使用说明请参阅 [CLI commands](CLI.md)。

### 📬 SMTP Ingest Settings {#smtp-ingest-settings}

可选的 SMTP 监听器接受由上游 MTA 推送的邮件，并将其归档到映射的账户中。它默认是禁用的，并且永远不会发送邮件。有关映射规则、Mailcow 日志记录演练和 TLS 的详细信息，请参阅 [SMTP Ingest guide](SmtpIngest.md)。
- `SmtpIngest__Enabled`: 开启监听器（默认 `false`）。
- `SmtpIngest__Endpoints__0__Address`, `SmtpIngest__Endpoints__0__Port`, 等: 监听套接字。若有多个端点，请重复该区块。默认地址 `127.0.0.1`，默认端口 `2525`。
- `SmtpIngest__Endpoints__0__ImplicitTls`: `true` 期望从第一个字节开始就是 TLS (SMTPS)；带有证书的 `false` 提供 STARTTLS（默认 `false`）。
- `SmtpIngest__Endpoints__0__CertificatePath`, `SmtpIngest__Endpoints__0__CertificatePassword`: PFX/PKCS#12 证书及其密码。如果没有证书，端口将使用明文。
- `SmtpIngest__MaxMessageSizeMb`: 允许的最大消息大小，单位为 MB（默认 `100`）。
- `SmtpIngest__DefaultFolder`: 存储在归档邮件中的文件夹名称（默认 `INBOX`）。
- `SmtpIngest__AcceptUnknownRecipients`: `true` 接受未映射的收件人，并在 DATA 之后通过 `250` 响应丢弃消息；`false` 则在 RCPT 阶段通过 `550` 拒绝它（默认 `true`）。
- `SmtpIngest__RequireAuthentication`, `SmtpIngest__Username`, `SmtpIngest__Password`: 要求使用单个配置凭据进行 AUTH（默认 `false`）。每个端点都需要证书（`CertificatePath`）：`AUTH` 仅在 TLS 上提供，且如果没有证书，每条消息都会被 `530` 拒绝。请参阅 [Authentication needs TLS](SmtpIngest.md#authentication-needs-tls)。
- `SmtpIngest__DeliveryLogRetentionDays`: 交付日志中的行被数据库维护移除时的天数（默认 `30`，`0` 会保留它们）。

### 📄 CSV Import Settings {#csv-import-settings}
- `CsvImport__MaxRows`: 单次批量导入中处理的 CSV 行数（邮箱）的最大数量。默认值为 `5000`。对于大规模部署，请增加此值；若要限制单次导入运行对数据库负载的影响，请降低此值。
- `CsvImport__MaxFileSizeBytes`: 上传的 CSV 文件的最大允许大小（以字节为单位）。默认值为 `10000000` (10 MB)。如果需要，请调整此值以匹配您的上传限制。
- 有关通过 CSV 进行批量 IMAP 账户导入的详细使用说明，请参阅 [Account Import Guide](Account-Import.md)。

### 📤 审计导出设置 {#audit-export-settings}

审计数据导出页面的设置（仅限管理员，可从 Logs 页面访问）。导出功能会从现有存档中生成一个包含表格化海量数据（INDEX.XML + CSV 表格 + DTD）的 ZIP 包，用于外部审计工具。使用详情请参阅 [Audit Data Export Guide](AuditExport.md)。

- `AuditExport__DataSupplierName`：用于“Data supplier name”表单字段的默认值，用于在导出的索引文件中标识您的组织。默认值：空。
- `AuditExport__DataSupplierLocation`：用于“Data supplier location”表单字段（例如公司所在地）的默认值。默认值：空。
- `AuditExport__Comment`：用于“Comment”表单字段的默认值，该字段以自由文本形式包含在导出的索引文件中。默认值：空。
- `AuditExport__OutputDirectory`：生成的 ZIP 文件存储目录。相对路径相对于应用内容根目录进行解析。默认值：`exports/audit`。
- `AuditExport__RetentionDays`：完成导出的文件在被每日清理程序删除前的天数。默认值：`30`。
- `AuditExport__MaxRangeYears`：导出周期开始日期与结束日期之间允许的最大跨度。默认值：`10`。
- 表单字段会根据这些默认值进行预填充，但可以针对每次导出进行编辑。
- 每次导出都会向访问日志（类型为 "Audit Data Export"）写入一条开始条目和一条结果条目，因此无需任何 DB schema 更改即可实现历史记录的版本安全。

### 🔒 Deletion Policy Settings {#deletion-policy-settings}
- `DeletionPolicy__DeletionAllowed`: 控制是否允许手动删除已归档的电子邮件 (true/false)。默认值为 `true`。当设置为 `false` 时：
  - 所有已归档的电子邮件在启动时都会通过数据库合规触发器被锁定 (`IsLocked = true`)，从而防止在数据库层面进行任何修改或删除。
  - 在应用层面，手动删除（单个和批量）会被拦截并显示错误消息。
  - 列默认值会进行调整，使得新导入的电子邮件也会被锁定。
  - 当前策略状态会在每次启动时记录到 AccessLogs 表中（在 Logs 页面上显示为 "Deletion Policy" 条目），以供审计。
  - 本地保留期删除不受限制：属于配置的保留期内的电子邮件仍会被删除（在保留流程中，它们会在删除前立即被解锁）。
- `DeletionPolicy__MaxBulkDeleteEmails`: 基于过滤器的单次批量删除（*Delete all matches*）的上限。默认值为 `100000`。如果过滤器匹配了过多的电子邮件，系统会拒绝该操作并提示缩小范围；任务绝不会在静默状态下截断。被保留策略锁定的电子邮件会被跳过并在任务状态中报告，而不会被解锁。任务在启动时会重新检查此限制和 `DeletionPolicy__DeletionAllowed`，因此在策略更改前排队的任务会停止运行，而不是使用旧设置运行。
- `DeletionPolicy__RequireReason`: 当 `true` 时，每次手动删除电子邮件（单个删除、删除所选、删除所有匹配项）都需要输入一个不超过 500 个字符的非空原因。修剪后的原因会存储在删除操作的访问日志条目中 (`AccessLogs.DeletionReason`)，显示在 Logs 页面并由 admin REST API 返回。默认值为 `false`，保持现有的删除流程不变。
- **Immutability protection:** 当 `IsLocked = true` 时，数据库合规触发器 (`prevent_locked_email_changes`) 会阻止对电子邮件行的任何修改 —— 所有列都受到保护，而不仅仅是固定的字段列表。唯一的例外列是 `IsLocked` 本身（以便在保留期删除和启动策略应用时能够进行解锁）以及 `FolderName`（以便在服务器端移动电子邮件时，IMAP 同步可以更新文件夹）。该保护是与列无关的（基于 JSONB 的比较），并会自动涵盖未来新增的模式 (schema)。

### 🕐 时区设置 {#timezone-settings}
- `TimeZone__DisplayTimeZoneId`: 用于在 UI 中显示电子邮件时间戳的时区。使用 IANA 时区标识符（例如 "Europe/Berlin"、"Asia/Tokyo"）。为了向后兼容，默认值为 "Etc/UCT"。在导入电子邮件时，时间戳将被转换为此时区以用于显示。

### 🎉 ReleaseNotes Settings (Version Update Splash Screen) {#releasenotes-settings-version-update-splash-screen}

- `ReleaseNotes__AppVersion`: 此实例报告的版本字符串。它将与 GitHub release 标签进行匹配，以决定是否存在更新的版本。当为空时，变更日志将回退到编译后的程序集版本，且更新提示保持关闭状态。
- `ReleaseNotes__Enabled`: 启用或禁用版本更新启动界面 (true/false)。默认值为 `true`。启用后，管理员在应用程序更新后将看到一个一次性的变更日志模态框，显示从 GitHub Releases 获取的当前版本的发行说明。每位管理员可以关闭该模态框，且它仅在有新版本时才会再次出现。设置为 `false` 可完全禁用此功能，包括更新提示。
- `ReleaseNotes__UpdateHintEnabled`: 当 GitHub 发布了比当前安装版本更新的稳定版本时，在右下角向管理员显示一个小型 toast 通知 (true/false)。默认值为 `true`。该 toast 会链接到该版本，并在浏览器中按版本进行忽略。草稿 (Drafts) 和预发布版本 (Prereleases) 会被忽略。需要 `ReleaseNotes__AppVersion`；若没有它，则不会显示任何提示。
- `ReleaseNotes__UpdateCheckIntervalHours`: GitHub 版本列表刷新的频率，单位为小时。默认值为 `6`。较短的间隔使长时间运行的实例能更快看到新版本，较长的间隔则减少 GitHub API 的调用。最小值为 `1`。
- `ReleaseNotes__RequestTimeoutSeconds`: 单次 GitHub API 请求的超时时间，单位为秒。默认值为 `10`。当超时发生时，变更日志和更新提示将保持关闭状态，而不是保持请求开启；下次检查时会进行重试。

### 🔧 数据库维护设置 {#database-maintenance-settings}
- `DatabaseMaintenance__Enabled`: 启用或禁用每日自动数据库维护 (true/false)。默认值为 `false`。启用后，系统将自动运行 VACUUM ANALYZE 操作，以优化数据库性能并防止膨胀。更多详情请参见 [Database Maintenance Guide](DatabaseMaintenance.md)。
- `DatabaseMaintenance__DailyExecutionTime`: 数据库维护运行的具体时间，采用 24 小时制 (HH:mm)。默认值为 `02:00`。请选择系统活动较低的时段。
- `DatabaseMaintenance__TimeoutMinutes`: 允许维护操作运行的最大分钟数。默认值为 `30`。对于较大的数据库，请增加此值。

### 🧬 附件去重设置 {#attachment-deduplication-settings}

附件去重仅存储一次每个唯一的附件负载（通过 SHA-256 进行内容寻址），这是一项**始终启用的核心功能** —— 故意没有设置开关。只有下方的批处理/调度参数可以进行调整。详见 [Attachment Deduplication Guide](AttachmentDeduplication.md) 以获取完整细节。

- `AttachmentDeduplication__BatchSize`: 在对现有数据进行一次性后台迁移期间，每个事务迁移的现有附件数量。默认值为 `200`。较大的值迁移速度更快，但每个批次消耗更多内存/数据库负载。
- `AttachmentDeduplication__DelayBetweenBatchesMs`: 可选的迁移批次间暂停时间（以毫秒为单位），用于在繁忙系统中限制数据库负载。默认值为 `0`（无暂停）。
- `AttachmentDeduplication__StartupDelaySeconds`: 应用程序启动后在后台迁移开始前的延迟时间（以秒为单位），为架构迁移完成提供时间。默认值为 `20`。
- `AttachmentDeduplication__OrphanCleanupIntervalHours`: 始终运行的垃圾回收间隔（以小时为单位），用于移除不再被任何电子邮件引用的附件负载。默认值为 `12`。此操作独立于 `DatabaseMaintenance__Enabled` 运行。
- `AttachmentDeduplication__CommandTimeoutSeconds`: 迁移批处理操作（带有 SHA-256 哈希的 INSERT 和 UPDATE）的数据库命令超时时间（以秒为单位）。默认值为 `300`（5 分钟）。对于非常大的数据库或附件，请增加此值；如果您希望更快地检测到失败，请降低此值。如果批处理仍然超时，服务会自动以一半的批次大小进行重试。

### 💾 Account Storage Settings {#account-storage-settings}

每个账户的存储显示在 Dashboard 的 "Account Overview" 表和 MailAccounts 的 "Show All" 表中展示了每个账户的数据库存储使用情况（所有邮件字段 + 附件）。一个 autark 后台服务 (`AccountStorageRefreshService`) 通过累加每列的 PostgreSQL `pg_column_size`（涵盖邮件的所有字段而不读取邮件正文）来计算这些值，并将其缓存到 `AccountStorageCache` 表中。该服务独立于 `DatabaseMaintenance__Enabled` 运行。

- `AccountStorage__Enabled`: 启用或禁用存储刷新服务 (true/false)。默认值为 `true`。启用时，该服务会在启动时对待处理账户进行可恢复的 backfill（通过 `AccountStorageBackfillState` 实现崩溃安全），此后每天进行一次全量刷新。禁用时，仅在邮件同步、导入或删除时才会更新存储值，但显示的数值可能会随时间推移而变得陈旧。
- `AccountStorage__DailyExecutionTime`: 所有账户每日全量刷新的时间点（24 小时制 `HH:mm`）。默认值为 `02:30`。请选择系统活动较低的时段。
- `AccountStorage__BackfillDelayMs`: 启动时初始 backfill 期间账户之间的延迟（以毫秒为单位）。默认值为 `5000`。较低的值可以加快 backfill 速度，但会增加数据库负载；对于非常大的归档，请提高此值以避免数据库过载。
- `AccountStorage__RefreshBatchDelayMs`: 每日全量刷新期间账户之间的延迟（以毫秒为单位）。默认值为 `1000`。较低的值可以加快刷新速度，但会增加数据库负载；对于非常大的归档，请提高此值。
- `AccountStorage__CommandTimeoutSeconds`: 每个账户存储计算的数据库命令超时时间（以秒为单位）（针对一个账户的所有行执行 `pg_column_size`）。默认值为 `300`（5 分钟）。计算会读取包括 TOAST 数据在内的每一行邮件，对于非常大的归档（25 万封以上邮件），这可能需要超过一分钟；之前 30 秒的 Npgsql 默认值会导致刷新静默失败，并使 Dashboard 显示陈旧的值。如果您的归档在计算时仍然超时，请提高此值。

> 💡 **Note**: 存储值在每次邮件同步、导入或保留策略删除后会立即刷新，因此即使没有每日刷新，显示的数值也能保持最新。每日刷新是一个安全网，用于捕获边缘情况（例如直接进行的数据库更改）。

### 📝 日志设置 {#logging-settings}
- `Logging__LogLevel__Default`: 应用程序的默认日志级别。可用级别包括：`Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical`, `None`。默认值为 `Information`。
- `Logging__LogLevel__Microsoft_AspNetCore`: ASP.NET Core 框架消息的日志级别。默认值为 `Warning`。
- `Logging__LogLevel__Microsoft_EntityFrameworkCore_Database_Command`: Entity Framework 数据库命令的日志级别。默认值为 `Warning`。

### 🛡️ 安全设置 {#security-settings}

- `AllowedHosts`: 一个由分号分隔的主机名列表，允许应用程序提供服务。这有助于防止 HTTP Host header 攻击。示例：`AllowedHosts=mailarchiver.example.com;www.mailarchiver.example.com`。**重要提示**：请勿在生产环境中使用 `*`，因为它会禁用 host header 验证。

#### 🔐 凭据静态加密 {#credential-encryption-at-rest}

邮件账户凭据（IMAP 密码、M365 client secret 和 MSA OAuth tokens）可以在数据库中进行加密。加密密钥保存在数据库**之外**（环境变量 / Docker secret），因此仅凭数据库转储文件不足以读取凭据。

- `Security__CredentialEncryptionKey`: Base64 编码的 256 位（32 字节）密钥加密密钥。使用以下命令生成：
  ```bash
  openssl rand -base64 32
  ```
  将该值设置为环境变量（推荐：在您的 compose 文件或容器环境中使用 `Security__CredentialEncryptionKey`）。应用程序不支持 `_FILE` 风格的 Docker secrets —— 如果您使用 Docker secret，请将其挂载并将其内容加载到 entrypoint 的环境变量中。切勿将密钥提交到 `appsettings.json`。当配置了密钥时，凭据会在写入时进行加密，并且后台服务会执行一次对现有明文凭据的加密。
- `Security__EncryptAccountCredentials`: 启用或禁用新/更新凭据值的加密（true/false）。默认值为 `true`。当未配置密钥时，凭据以明文形式存储，并在启动时记录警告 —— 在提供密钥之前，现有的安装不会受到影响。
- `Security__CredentialEncryptionBackfill`: 后台服务是否应在启动时加密现有的明文凭据（true/false）。默认值为 `true`。如果没有配置密钥，则此项无效。
- `Security__CredentialEncryptionKeyPrevious`: 可选的旧密钥，仅用于解密使用该密钥加密的值（用于密钥轮转）。新值始终使用 `Security__CredentialEncryptionKey` 进行加密。

  > ⚠️ **密钥轮转**：轮转后，请保持 `Security__CredentialEncryptionKeyPrevious` 已配置，**直到每个凭据都被重写**（例如，通过编辑账户或自动 OAuth token 刷新）—— 使用旧密钥加密的现有值*不会*自动使用新密钥重新加密。一旦您移除了旧密钥，任何仍使用该密钥加密的凭据都将变得无法读取，必须重新输入。只要它处于配置状态，就必须像当前密钥一样安全。

> ⚠️ **保护密钥安全**：如果没有密钥，加密的凭据将无法恢复，必须重新输入。请将其与数据库备份一起（但要分开）进行备份。
>
> 💡 **现有安装**：安全升级 —— 只要未设置 `Security__CredentialEncryptionKey`，一切都不会改变。在您准备好时设置密钥；现有的明文凭据保持可读状态，并在后台进行加密。

### 🔐 OIDC 配置 {#oidc-configuration}

有关 OpenID Connect 身份验证的详细设置说明，请参阅 [OIDC Implementation Guide](OIDC_Implementation.md)。

#### 基础 OIDC 设置 {#basic-oidc-settings}
- `OAuth__Enabled`: Enable or disable OIDC authentication (true/false)
- `OAuth__Authority`: OpenID Connect 权威机构 URL (例如，Azure AD 为 https://sts.windows.net/{TENANT-ID}/)
- `OAuth__ClientId`: 身份提供商分配的 client ID
- `OAuth__ClientSecret`: 身份提供商分配的 client secret
- `OAuth__DisplayName`: 显示在 OIDC 登录按钮和自动重定向页面上的可选显示名称 (例如，`PocketID SSO`)。如果省略，则使用通用的 "Login with OAuth" 标签。
- `OAuth__ClientScopes__0`: 向身份提供商请求的第一个 scope (openid)
- `OAuth__ClientScopes__1`: 向身份提供商请求的第二个 scope (profile)
- `OAuth__ClientScopes__2`: 向身份提供商请求的第三个 scope (email)
- `OAuth__ResponseMode`: 授权请求的可选响应模式 (`query`, `fragment` 或 `form_post`)。默认为 `form_post`，即 ASP.NET Core 的默认值。对于不支持 `form_post` 的提供商（例如 Synology SSO Server），请设置为 `query`。请参阅 [Provider Compatibility](OIDC_Implementation.md#provider-compatibility)。
- `OAuth__AutoApproveUsers`: 自动批准新的 OIDC 用户，无需管理员手动批准 (true/false)。默认为 `false`。

#### 用户置备设置 {#user-provisioning-settings}
- `OAuth__AutoApproveUsers`: 自动批准新的 OIDC 用户，无需管理员手动批准 (true/false)。默认为 `false`。启用时，通过 OIDC 提供商进行身份验证的用户将立即被激活并可以访问应用程序。禁用时（默认），新的 OIDC 用户将被创建为非活动状态，需要由管理员手动激活。有关详细信息，请参阅 [Auto-Approve OIDC Users](OIDC_Implementation.md#auto-approve-oidc-users)。
- `OAuth__AdminEmails__0`, `OAuth__AdminEmails__1`, 等: 应自动置备为管理员的电子邮件地址。具有这些电子邮件地址的用户在首次 OAuth 登录时将被创建为活动管理员，从而绕过正常的审批流程。电子邮件匹配不区分大小写。

#### 无密码登录设置 {#passwordless-login-settings}
- `OAuth__DisablePasswordLogin`: 禁用用户名/密码登录 (true/false)。默认为 `false`。启用时，密码表单将被隐藏 **且** 服务器将拒绝所有密码 POST 请求，因此仅保留 OAuth 登录可用。需要 `OAuth__Enabled=true`。如果 OAuth 被禁用，此设置将不起作用。
- `OAuth__AutoRedirect`: 自动将用户重定向到 OAuth 提供商 (true/false)。默认为 `false`。需要 `OAuth__DisablePasswordLogin` 设置为 `true`。用户在被重定向之前会看到一个短暂的加载屏幕。

#### 示例：完整的 OIDC 优先配置 {#example-full-oidc-first-configuration}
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

## 🔐 Kestrel HTTPS Configuration (Optional) {#kestrel-https-configuration-optional}

虽然应用程序旨在通过带有 HTTPS 的反向代理进行访问，但您也可以配置 Kestrel Web 服务器以使用 SSL/TLS 证书。这可以在反向代理与应用程序容器之间提供端到端加密。

### Configuration Steps {#configuration-steps}

1. **Generate or obtain an SSL certificate** 以 PFX 格式（例如 `localhost.pfx`）

2. **Add the following environment variables** 到您的 `docker-compose.yml` 中的 `mailarchive-app` 服务：

```yaml
environment:
  # Kestrel HTTPS Settings
  - Kestrel__Endpoints__Http__Url=http://0.0.0.0:5000
  - Kestrel__Endpoints__Https__Url=https://0.0.0.0:5001
  - Kestrel__Endpoints__Https__Certificate__Path=/https/localhost.pfx
  - Kestrel__Endpoints__Https__Certificate__Password=MyPassword
```

3. **Update the ports mapping** 在 `mailarchive-app` 服务中：

```yaml
ports:
  - "5000:5000"
  - "5001:5001"  # HTTPS port
```

4. **Add a volume mapping** 用于证书：

```yaml
volumes:
  - ./data-protection-keys:/app/DataProtection-Keys
  - ./certs:/https  # Certificate directory
```

5. **Place your certificate file**（例如 `localhost.pfx`）放在宿主机系统的 `./certs` 目录中。

### Environment Variable Explanations {#environment-variable-explanations}

- `Kestrel__Endpoints__Http__Url`: HTTP endpoint URL（默认：http://0.0.0.0:5000）
- `Kestrel__Endpoints__Https__Url`: HTTPS endpoint URL（默认：https://0.0.0.0:5001）
- `Kestrel__Endpoints__Https__Certificate__Path`: 容器内 PFX 证书文件的路径
- `Kestrel__Endpoints__Https__Certificate__Password`: PFX 证书文件的密码

> 💡 **Note**: 此配置是可选的。如果您正在使用带有 HTTPS 的反向代理（推荐），反向代理与应用程序之间的通信可以保持 HTTP。但是，为了在敏感环境中实现最高安全性，您可能也希望在 Kestrel 上启用 HTTPS，以加密整个通信路径。

## 🔑 生产环境的 Secrets 管理 {#secrets-management-for-production}

将数据库密码、管理员凭据和 OAuth client secrets 等敏感数据直接硬编码在 `docker-compose.yml` 中存在安全风险，尤其是当该文件被提交到版本控制时。推荐的方法是将这些值外部化到 Docker Compose 会自动加载的 `.env` 文件中。

### 📄 `.env` 文件 {#the-env-file}

在与您的 `docker-compose.yml` 相同的目录中创建一个 `.env` 文件，内容如下：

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

**重要提示**：Docker Compose 会自动从同一目录读取 `.env` 文件 —— 您 **不需要** 手动引用它。在 `.env` 中定义的所有变量都可以通过 `${VARIABLE_NAME}` 语法在 `docker-compose.yml` 中使用。

### 🐳 适配后的 `docker-compose.yml` {#adapted-docker-composeyml}

应将安装步骤中的 `docker-compose.yml` 进行适配，使用占位符代替硬编码的 secrets：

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

### 📋 管理员 `.env.example` 模板 {#envexample-template-for-administrators}

在您的仓库中创建一个 `.env.example` 文件，作为其他管理员的模板。它包含占位符值和文档，但 **不包含真实的 secrets**：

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

### ✅ 最佳实践 {#best-practices}

- **使用 `.env.example` 作为模板**
- **设置严格的文件权限** — 限制对 `.env` 文件的访问：
  ```bash
  chmod 600 .env
  ```
- **使用强密码** — 生成长且随机的密码（至少 16 个字符），并混合使用字母、数字和特殊字符。
- **限制 `.env` 文件的访问** — 只有运行 Docker Compose 的用户才应具有对 `.env` 文件的读取权限。

## 🔒 安全注意事项 {#security-notes}

- 使用强密码并更改默认凭据。密码长度应至少为 12 个字符，并包含大写字母、小写字母、数字和特殊字符的组合。避免使用常用词汇或易于猜测的信息。
- 在生产环境中，请考虑通过反向代理实现 HTTPS。
- 建议定期备份 PostgreSQL 数据库。有关详细的备份和恢复程序，请参阅 [Backup and Restore Guide](BackupRestore.md)。
