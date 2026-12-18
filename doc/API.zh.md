# 只读 REST API (v1) {#read-only-rest-api-v1}

Mail Archiver 提供了一个可选的、**只读**的 REST API，用于以编程方式访问已归档邮件。它专为自动化和集成场景（报告、电子数据展示导出、监控）而设计，无需通过 Web UI。

其核心目的是让脚本或 AI 代理在**无需暴露邮箱凭据或与邮件提供商通信的情况下**读取已归档邮件。一个受限的、针对特定用户的 API 密钥是*读取归档*的能力，而不是*成为邮箱*的凭据 —— 它仅继承其所有者的邮箱权限，不授予任何写入路径，并且可以在不触及底层邮件账户的情况下立即撤销。

> ⚠️ **API 默认是禁用的。** 必须在配置中显式启用（参见 [Enabling the API](#enabling-the-api)）。禁用时，每个 `/api/*` 路由都会返回 `404 Not Found`。

该 API **在设计上是只读的**：它提供账户、文件夹、消息搜索、消息详情和附件下载的访问。它永远不会创建、修改或删除数据。

## 目录 {#table-of-contents}

- [启用 API](#enabling-the-api)
- [身份验证](#authentication)
  - [API key 格式](#api-key-format)
  - [密钥生命周期](#key-lifecycle)
  - [权限模型](#permission-model)
  - [安全原理](#security-rationale)
- [约定](#conventions)
  - [Base URL 与版本控制](#base-url-and-versioning)
  - [分页](#pagination)
  - [错误](#errors)
  - [速率限制](#rate-limiting)
- [端点](#endpoints)
  - [列出 accounts](#list-accounts)
  - [列出 folders](#list-folders)
  - [搜索 messages](#search-messages)
  - [获取 message](#get-message)
  - [下载 attachment](#download-attachment)
  - [下载 message (.eml)](#download-message-eml)
  - [下载 original message](#download-original-message)
  - [Stats](#stats)
  - [Health](#health)
  - [Metrics](#metrics)
  - [Access logs](#access-logs)
- [数据类型](#data-types)
- [访问日志记录](#access-logging)
- [OpenAPI 与 Swagger UI](#openapi-and-swagger-ui)
- [API 参考](API-Reference.md) — 生成的端点与数据类型参考

## Enabling the API {#enabling-the-api}

API 在 `appsettings.json` 的 `Api` 章节下进行配置（或使用等效的环境变量，例如 `Api__Enabled=true`）：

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

1. **Create** — 用户创建一个带有描述性 `Name` 和可选过期时间的密钥。响应中仅会显示一次明文密钥。
2. **Use** — 将密钥作为 bearer token 发送。每个被接受的请求都会刷新密钥的 `LastUsedAt`（写入操作被限制为大约每 5 分钟最多一次，以避免每次调用都进行写入）。
3. **Expire** — 如果设置了 `ExpiresAt` 且该时间已过期，密钥将被拒绝。
4. **Revoke** — 所有者或管理员撤销密钥（设置 `RevokedAt`）；密钥会立即被永久拒绝。

当密钥未被撤销、未过期，**且**其所有者仍然处于活跃状态时，该密钥为**active**。因上述任何原因导致密钥处于非活跃状态时，将返回 `401`。

### Permission model {#permission-model}

API 密钥继承其所有者的完全相同的权限。身份验证后的主体携带与普通 Web 登录相同的 claims，因此所有现有的授权

| Setting | Default | Description |
| --- | --- | --- |
| `Enabled` | `false` | 主开关。当 `false` 时，所有 `/api/*` 路由均返回 `404`，且 OpenAPI 文档 / Swagger UI 不会被映射。 |
| `AllowAttachmentDownloads` | `true` | 当 `false` 时，附件下载端点返回 `403`。关于附件的元数据仍由消息详情端点返回。 |
| `AllowMessageDownloads` | `true` | 当 `false` 时，完整消息端点（`/eml` 和 `/raw`）返回 `403`。完整消息包含其附件，因此**必须同时**开启此开关和 `AllowAttachmentDownloads`（即两者都为 `true`）；关闭其中任何一个都会禁用这两个端点。 |
| `EnableSwaggerUi` | `true` | 当 `true`（且 `Enabled` 为 `true`）时，在 `/apidocs` 挂载 Swagger UI，并在 `/apidocs/spec/v1.json` 挂载 OpenAPI 文档。两者都需要经过身份验证的 **web (cookie) session** — 它们不属于 `/api/`，且无法通过 API 密钥访问。 |
| `DefaultPageSize` | `20` | 当请求省略 `pageSize` 时使用的分页大小。 |
| `MaxPageSize` | `100` | 上限；较大的 `pageSize` 值会被限制在此值。 |
| `RateLimitPerMinute` | `120` | 每个 API 密钥每分钟的固定窗口请求预算（参见 [Rate limiting](#rate-limiting)）。 |

## Authentication {#authentication}

API 通过作为 bearer token 发送的**用户级 API 密钥**进行身份验证：

```
Authorization: Bearer ma_<43 url-safe base64 characters>
```

`/api/v1` **仅**接受 API 密钥。浏览器 Cookie 不会被认可，因此 API 没有 CSRF 攻击面。身份验证失败会返回带有 `WWW-Authenticate: Bearer` 请求头的 `401` 和 [problem+json](#errors) 正文 —— API **绝不会**重定向到登录页面。

密钥通过 Web UI 中的 **API Keys** 进行自助管理（每个用户管理自己的密钥；管理员可以查看并撤销任何用户的密钥）。

### API key format {#api-key-format}

密钥是字符串 `ma_` 后跟 43 个 URL 安全的 base64 字符，用于编码 32 个随机字节（256 位熵）：

```
ma_8Kf3pQ2sV9xT1bN6mW0rZ4yH7jL5dC8gA3eU2iO1kP
└┬┘└──────────────────────┬──────────────────────┘
prefix          43 chars base64url(32 random bytes)
```

存储：

- **`KeyPrefix`** — 前 ~11 个字符（例如 `ma_8Kf3pQ2`），以明文形式存储。用于在 UI 和日志中识别密钥。这不是秘密。
- **`KeyHash`** — 完整密钥经 SHA-256 编码后的十六进制值，存储在**唯一索引**下。明文密钥永远不会被存储。

完整密钥在创建时**仅向用户展示一次**。之后无法检索；丢失的密钥必须撤销并更换。

### Key lifecycle {#key-lifecycle}

1. **Create** — 用户创建一个带有描述性 `Name` 和可选过期时间的密钥。响应会显示一次明文密钥。
2. **Use** — 将密钥作为 bearer token 发送。每个被接受的请求都会刷新密钥的 `LastUsedAt`（写入操作被限制为大约每 5 分钟最多一次，以避免每次调用都进行写入）。
3. **Expire** — 如果设置了 `ExpiresAt` 且已过期，密钥将被拒绝。
4. **Revoke** — 所有者或管理员撤销密钥（设置 `RevokedAt`）；密钥会立即被永久拒绝。

当密钥未被撤销、未过期，**且**其所有者仍处于活跃状态时，该密钥处于**活跃 (active)** 状态。因上述任何原因导致密钥处于非活跃状态时，请求将被 `401` 拒绝。

### Permission model {#permission-model}

API 密钥继承其所有者的精确权限。经过身份验证的主体携带与普通 Web 登录相同的 Claims，因此所有现有的授权逻辑都保持不变：

- **Administrators** (`IsAdmin`) 可以查看所有邮件账户和所有消息。
- **Regular users** 只能看到分配给他们的邮件账户 (`UserMailAccount`)。该集合之外的账户和消息将被视为**不存在**：针对它们的请求会返回 `404` 而不是 `403`，因此 API 不会泄露调用者无法看到的账户存在性。

### Security rationale {#security-rationale}

- **2FA bypass.** API 密钥在设计上绕过了双重身份验证 —— 这是非交互式 Token 的固有特性（GitHub/GitLab 上的个人访问令牌也是如此）。通过以下方式缓解风险：密钥**默认关闭**、可撤销、可选择过期、受限于用户的权限，并且每次访问都会记录在 [access log](#access-logging) 中。
- **No cookies on `/api`.** `/api` 路由不接受 Cookie 身份验证，从而消除了 API 的 CSRF 担忧。
- **Transport.** 在生产环境中始终通过 HTTPS 提供 API 服务，以确保 bearer token 不会在网络传输中暴露。

## Conventions {#conventions}

### Base URL and versioning {#base-url-and-versioning}

所有端点都位于 `/api/v1` 下。版本号位于路径中，因此未来的破坏性变更可以作为 `/api/v2` 发布，而不会干扰现有客户端。

除非另有说明，否则响应均为 `application/json`（附件下载返回附件自身的 content type）。所有时间戳均为 UTC，符合 ISO 8601 (`2026-06-11T09:30:00Z`)。

### Pagination {#pagination}

列表端点返回一个分页封装：

```json
{
  "items": [ /* ... */ ],
  "page": 1,
  "pageSize": 20,
  "totalItems": 137,
  "totalPages": 7
}
```

- `page` 是从 1 开始计数的。超出范围的页面将返回一个空的 `items` 数组（而不是错误）。
- `pageSize` 默认为 `Api:DefaultPageSize`，并被限制在 `[1, Api:MaxPageSize]` 范围内。

### Errors {#errors}

错误使用 [RFC 7807](https://datatracker.ietf.org/doc/html/rfc7807) `application/problem+json`：

```json
{
  "type": "https://datatracker.ietf.org/doc/html/rfc7231#section-6.5.1",
  "title": "Bad Request",
  "status": 400,
  "detail": "Unknown sortBy value 'foo'.",
  "instance": "/api/v1/emails"
}
```

| Status | When |
| --- | --- |
| `400 Bad Request` | 参数格式错误（例如无法解析的日期、无效的 `sortBy`）。 |
| `401 Unauthorized` | 缺失、格式错误、过期、撤销或其他无效的密钥。包括 `WWW-Authenticate: Bearer`。 |
| `403 Forbidden` | 在 `AllowAttachmentDownloads=false` 时请求下载附件，或在 `AllowMessageDownloads=false` 时下载消息。 |
| `404 Not Found` | 资源不存在 **或** 超出了调用者允许的账户范围。此外，当 `Api:Enabled=false` 时，每个 `/api/*` 路由也会返回此错误。 |
| `429 Too Many Requests` | 超过速率限制。 |
| `500 Internal Server Error` | 意外的服务器错误 (problem+json，绝不是 HTML 错误页面)。 |

### Rate limiting {#rate-limiting}

请求受每分钟 `Api:RateLimitPerMinute` 次请求的固定窗口策略限制（默认为 `120`），并按 API key 前缀进行分区（在没有 key 时回退到客户端 IP）。超过配额将返回 `429`。

## 端点 {#endpoints}

> 所有示例均假设 API 已启用，且 `$KEY` 持有一个有效的密钥。

### 列出账户 {#list-accounts}

```
GET /api/v1/accounts
```

返回调用者可见的邮件账户。凭据字段（IMAP/OAuth username, password, client secret, …）**绝不会**被包含在内。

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

### 列出文件夹 {#list-folders}

```
GET /api/v1/accounts/{id}/folders
```

以嵌套结构返回一个账户的文件夹树。如果账户不存在或对调用者不可见，则返回 `404`。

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

### 搜索消息 {#search-messages}

```
GET /api/v1/emails
```

搜索归档消息，具备与 Web UI 相同的检索能力。

| 查询参数 | 类型 | 描述 |
| --- | --- | --- |
| `q` | string | 对主题 (subject)、正文 (body)、发件人 (from)、收件人 (to)、抄送 (cc)、密送 (bcc) 进行全文查询。支持字段语法，例如 `subject:invoice`, `from:alice@example.com`。 |
| `from` | date | 最早发送日期（包含），`YYYY-MM-DD`。 |
| `to` | date | 最晚发送日期（包含），`YYYY-MM-DD`。 |
| `accountId` | int | 限制为一个账号（必须对调用者可见）。 |
| `folder` | string | 通过完整路径限制为一个文件夹。 |
| `direction` | string | `incoming` 或 `outgoing`。 |
| `page` | int | 从 1 开始的页码（默认 `1`）。 |
| `pageSize` | int | 每页结果数（默认 `Api:DefaultPageSize`，上限为 `Api:MaxPageSize`）。 |
| `sortBy` | string | `sentDate`（默认）、`receivedDate`、`subject`、`from`、`to` 中的一个。 |
| `sortOrder` | string | `asc` 或 `desc`（默认 `desc`）。 |

返回 [`EmailSummaryDto`](#emailsummarydto) 的 [分页封装 (paged envelope)](#pagination)。
记录一条类型为 `Search` 的 [访问日志 (access log)](#access-logging) 条目。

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

### 获取消息 {#get-message}

```
GET /api/v1/emails/{id}
```

返回包含正文的完整消息。正文使用与 Web UI 相同的回退链：`OriginalBodyHtml` (原始字节) → `BodyUntruncatedHtml` → `HtmlBody`，文本正文亦然。如果消息不存在或属于调用者权限之外的账户，则返回 `404`。记录一条类型为 `Open` 的访问日志条目。

返回 [`EmailDetailDto`](#emaildetaildto)。

### 下载附件 {#download-attachment}

```
GET /api/v1/emails/{id}/attachments/{attachmentId}
```

流式传输附件字节及其存储的内容类型和文件名。如果消息或附件不存在或对调用者不可见，则返回 `404`。当 `Api:AllowAttachmentDownloads=false` 时，返回 `403` (problem+json)。
记录类型为 `Download` 的访问日志条目。

```bash
curl -H "Authorization: Bearer $KEY" -OJ \
  https://host/api/v1/emails/9876/attachments/12
```

### 下载消息 (.eml) {#download-message-eml}

```
GET /api/v1/emails/{id}/eml
```

将消息作为 `message/rfc822` 返回，该消息是从存档字段重建的：
addresses、存储的原始标头 (`Received`, `Authentication-Results`,
`X-Spam-*`, …)、bodies 和 attachments。适用于每封存档的电子邮件。它与 Web UI 的账户导出所生成的重建方式相同，因此它与接收到的内容在字节层面并不完全一致：DKIM 签名无法通过验证。
请使用 [`/raw`](#download-original-message) 进行此类操作。

如果消息不存在或对调用者不可见，则返回 `404`；当 `Api:AllowMessageDownloads=false` 时，返回 `403` (problem+json)。记录一条类型为 `Download` 的访问日志条目。

```bash
curl -H "Authorization: Bearer $KEY" -OJ \
  https://host/api/v1/emails/9876/eml
```

### 下载原始邮件 {#download-original-message}

```
GET /api/v1/emails/{id}/raw
```

返回接收到的原始邮件 (`message/rfc822`)，用于垃圾邮件分析、
DKIM 验证或取证检查。仅当邮件归档时设置了
`RawMessages:Enabled`，才会存储原始邮件；请参阅
[Original Message Storage Settings](Setup.md#-original-message-storage-settings)。
邮件是否包含原始邮件由 [`EmailDetailDto`](#emaildetaildto) 中的 `hasRawMessage` 显示。

| 响应头 | 含义 |
| --- | --- |
| `X-Raw-Message-Sha256` | 返回字节的 SHA-256 值，在邮件存储时记录 |
| `X-Raw-Message-Source` | `imap`、`graph`、`eml-file` (精确副本) 或 `serialized` (由解析器重写，行尾归一化为 CRLF) |
| `X-Raw-Message-Storage` | `postgres` 或 `filesystem` — 字节读取自何处 (参见 [Storage backend](RawMessages.md#storage-backend)) |

字节可能存在于数据库或文件中，具体取决于邮件归档时的
`RawMessages:Storage`；该端点会针对每条邮件进行解析，因此两种类型都以相同方式提供。
在使用 `RawMessages:FileSystem:VerifyChecksumOnRead` (默认 `true`) 时，文件在发送前会
重新计算哈希值，如果邮件内容不再与
记录的校验和匹配，则**不会**提供该邮件。

如果邮件不存在或对调用者不可见，则返回 `404`；
当邮件存在但没有原始邮件时，返回带有问题标题 `No original message is stored for this email.` 的 `404`；
当存储的内容不再与归档时记录的校验和匹配时，返回带有标题
`Stored original message failed its checksum.` 的 `500`。当 `Api:AllowMessageDownloads=false` 时，返回 `403` (problem+json)。记录类型为 `Download` 的访问日志条目。

```bash
curl -H "Authorization: Bearer $KEY" -o 9876.eml \
  https://host/api/v1/emails/9876/raw
sha256sum 9876.eml          # matches X-Raw-Message-Sha256
spamassassin -t < 9876.eml  # or: rspamc < 9876.eml
```

### Stats {#stats}

```
GET /api/v1/stats
```

返回调用者可见的聚合存档统计数据：已存档的电子邮件总数、可见的邮件账户数、这些电子邮件中的附件数，以及以兆字节（MB）为单位的 PostgreSQL 数据库总大小。对于非管理员用户，计数范围仅限于分配给他们的邮件账户（与 Web 控制面板采用相同的范围限制）；管理员则可以看到全局总量。

对于非管理员 API 密钥，`databaseSizeInMB` 为空字符串：数据库大小描述的是整个实例，而非该密钥的范围。电子邮件（Emails）、账户（Accounts）和附件（Attachments）始终受限于该密钥可能访问的账户范围。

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

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `emails` | int | 调用者可见的已归档消息数 |
| `accounts` | int | 调用者可见的邮件账户数 |
| `attachments` | int | 这些可见消息中的附件数 |
| `databaseSizeInMB` | string | 整个 PostgreSQL 数据库的大小（单位：MB）；非管理员密钥返回为空 |

### Health {#health}

```
GET /api/v1/health/live
GET /api/v1/health/ready
GET /api/v1/health
```

这三个都需要 admin API key。`health/live` 在不触碰任何依赖的情况下返回 200。`health/ready` 会检查 PostgreSQL 和 archive schema，当其中任何一个不可用时返回 503。`health` 还会运行同步新鲜度检查，当已启用的账户在 `Health:SyncStaleMinutes` 内未进行同步时返回 `Degraded` (HTTP 200)。

```json
{"status":"Healthy","checks":{"database":"Healthy","sync":"Healthy"}}
```

完整的描述，包括 401/403/404 行为和 Docker health check，请参阅 **[Health and Metrics](Monitoring.md)**。

### Metrics {#metrics}

```
GET /api/v1/metrics
```

返回 Prometheus 文本展示格式。需要 admin API key 和 `Metrics:Enabled=true`；否则该端点将返回 404。指标名称、标签和告警示例见 **[Health and Metrics](Monitoring.md)**。

### Access logs {#access-logs}

```
GET /api/v1/logs
```

返回与 Logs 页面显示相同的访问日志条目，按时间倒序排列（最新的在前）。需要 **admin API key**；有效的非 admin key 会得到 `403`。读取日志本身不会写入访问日志条目。

| Query parameter | Type | Description |
| --- | --- | --- |
| `from` | date | 最早的日志日期（包含），`YYYY-MM-DD` (UTC)。 |
| `to` | date | 最晚的日志日期（包含），`YYYY-MM-DD` (UTC，包含整天)。 |
| `username` | string | 仅限此精确用户名的条目。 |
| `type` | string | 仅限此访问日志类型的条目，例如 `Deletion`, `Search`, `Login`。未知值将返回 `400`。 |
| `page` | int | 从 1 开始的页码（默认 `1`）。 |
| `pageSize` | int | 每页结果数（默认 `Api:DefaultPageSize`，限制在 `Api:MaxPageSize` 以内）。 |

返回 [`AccessLogDto`](#accesslogdto) 的 [分页封装](#pagination)。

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

## 数据类型 {#data-types}

### MailAccountDto {#mailaccountdto}

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `id` | int | |
| `name` | string | |
| `emailAddress` | string | |
| `provider` | string | `IMAP`, `M365`, … |
| `isEnabled` | bool | |
| `lastSync` | datetime | UTC |

凭据字段永远不会被序列化。

### FolderNodeDto {#foldernodedto}

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `name` | string | 叶节点名称 |
| `fullPath` | string | 完整路径 |
| `totalCount` | int | 文件夹中的邮件数量 |
| `level` | int | 嵌套深度 (0 = 根目录) |
| `children` | FolderNodeDto[] | 子文件夹 |

### EmailSummaryDto {#emailsummarydto}

| 字段 | 类型 |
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

包含 [`EmailSummaryDto`](#emailsummarydto) 的所有内容，外加：

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `cc` | string | |
| `bcc` | string | |
| `receivedDate` | datetime | |
| `messageId` | string | |
| `textBody` | string | 通过正文回退链解析 |
| `htmlBody` | string | 通过正文回退链解析 |
| `attachments` | AttachmentDto[] | 仅包含元数据 |
| `hasRawMessage` | bool | 当原始邮件被存储且 [`/raw`](#download-original-message) 返回它时，为 `true` |

### AttachmentDto {#attachmentdto}

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `id` | int | |
| `fileName` | string | |
| `contentType` | string | |
| `size` | long | 字节数 |

附件字节通过 [download endpoint](#download-attachment) 获取，而不是从此 DTO 中获取。

### AccessLogDto {#accesslogdto}

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `id` | int | |
| `timestamp` | datetime | UTC |
| `username` | string | 该操作归属于的用户 |
| `type` | string | 访问日志类型，例如 `Login`, `Search`, `Deletion` |
| `emailId` | int? | 被引用的邮件，当操作涉及邮件时 |
| `emailSubject` | string? | 操作时的主题 |
| `emailFrom` | string? | 操作时的发件人 |
| `searchParameters` | string? | 搜索摘要或过滤器描述 |
| `mailAccountId` | int? | 被引用的邮箱 |
| `mailAccountName` | string? | 解析后的邮箱名称；当账户已被删除时为 `null` |
| `deletionReason` | string? | 用户提供的手动删除原因；当无需提供或未提供时为 `null` |

## Access logging {#access-logging}

通过 API 进行的所有数据访问都会记录在与 Web UI 使用相同的访问日志中（可在 **Logs** 下查看），并归属于该密钥的所有者用户：

| Endpoint | Logged type |
| --- | --- |
| Search messages | `Search` |
| Get message | `Open` |
| Download attachment | `Download` |
| Download message (.eml) | `Download` |
| Download original message | `Download` |

通过 [`GET /api/v1/logs`](#access-logs) 读取访问日志本身不会被记录，因此读取审计追踪不会改变它。

## OpenAPI and Swagger UI {#openapi-and-swagger-ui}

当 API 已启用且 `Api:EnableSwaggerUi=true` 时：

- OpenAPI v1 文档在 **`/apidocs/spec/v1.json`** 提供服务。
- Swagger UI 在 **`/apidocs`** 提供服务。

这两个路径都位于 `/api/` 之外，因此受常规 Web (cookie) 身份验证的限制 —— 需要已登录的浏览器会话才能查看它们，且无法通过 API key 进行访问。

### 本站上的端点参考 {#endpoint-reference-on-this-site}

端点和数据类型也作为生成的页面在此发布：
**[API Reference](API-Reference.md)**。它是由 `tools/gen_api_reference.py` 根据相同的 OpenAPI 文档（副本保存在 `doc/assets/openapi-v1.json`）渲染而成的。当页面与规范不同步时，CI 会失败，因此该参考文档始终描述实际发布的 API。

!!! note "重新生成"
    该页面是生成的输出。更改 API（或生成器）后，请运行
    `python3 tools/gen_api_reference.py` 并提交结果。

    刷新本身提供的规范意味着重新运行 `tools/README.md` 中描述的构建时
    文档生成过程。
