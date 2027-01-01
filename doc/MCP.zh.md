# MCP Server (Model Context Protocol) {#mcp-server-model-context-protocol}

Mail Archiver 提供了一个可选的 **MCP (Model Context Protocol) 服务器**，通过可流式传输的 HTTP 传输层将归档邮件暴露给 AI 代理。它镜像了只读的 [REST API](API.md)：相同的数据、相同的用户级权限模型、相同的访问日志 —— 只是将其封装为 MCP 工具而非 REST 端点，以便 LLM 代理可以直接发现并调用它们。

其目的是让 AI 代理在**无需暴露邮箱凭据或与邮件提供商通信**的情况下处理归档邮件。受限的单用户 API 密钥是一项*使用归档数据*的能力，而不是*成为邮箱*的凭据 —— 它仅继承其所有者的邮箱权限，可以在不触及底层邮件账户的情况下立即撤销，并且每次调用都会记录在访问日志中。

> ⚠️ **MCP 服务器默认处于禁用状态。** 必须在配置中显式启用（参见 [Enabling the MCP server](#enabling-the-mcp-server)）。
> 当禁用时，`/mcp` 端点返回 `404 Not Found`。

MCP 服务器在设计上对归档数据是**只读的**：它提供列出账户、列出文件夹、搜索消息、读取消息和下载附件的工具。它绝不会创建、修改或删除归档数据。唯一的例外是可选的写入工具 `create_draft`，该工具受 `Mcp:AllowDraftCreation`（默认关闭）控制，用于将一份新的草稿存储在实时邮箱的草稿文件夹中，且绝不会发送任何内容。

## AI Agent 使用 Mail Archiver MCP 可以做什么 {#what-an-ai-agent-can-do-with-the-mail-archiver-mcp}

通过一个受限范围的 API 密钥，Agent 即可将整个存档作为一组可发现的工具进行获取，无需邮箱密码，无需 IMAP 或 Graph 访问权限，也无需自定义集成代码。典型的端到端任务包括：

| 任务 | Agent 工作流 |
| --- | --- |
| 查找任何内容 | `list_accounts`，然后通过全文、日期范围、账户、文件夹或方向进行 `search_emails`，接着通过 `get_email` 获取完整正文。 |
| 回答关于邮件的问题 | 搜索、阅读命中结果，并从存档的文本和 HTML 正文中进行总结，同时附带发件人、收件人和日期。 |
| 追踪发票和提醒 | 扫描发票、提醒和付款通知，提取到期日期和金额，并将其传递给日历或任务系统。 |
| 追踪预约 | 扫描预约确认信息，提取日期和时间，并创建带有提醒的日历条目。 |
| 处理附件 | `get_email` 列出附件元数据，`get_attachment` 将字节以 base64 形式返回，例如用于读取 PDF 发票或日历邀请。 |
| 取证与信任检查 | `get_email_eml` 从存档字段中重建消息，`get_email_raw` 准确返回接收时的原始存储内容，从而使 DKIM、SPF 和 ARC 检查能够得到实际验证。 |
| 起草回复 | `list_folders` 识别草稿文件夹，针对原邮件进行 `get_email`，然后通过 `create_draft` 将线程回复草稿存储在实时邮箱中，供人工审查并发送。没有任何内容会自动发送。 |
| 审计 Agent 的行为 | 每次调用都会记录在访问日志中，并带有所属用户名，可在 Logs 页面中与 REST 和 web-UI 活动并列显示。 |

简而言之：存档仍然是唯一的真理来源（single source of truth），Agent 通过工具而非直接打开邮箱来读取它，且它唯一能写回的内容是仍需由人工发送的草稿。

## 目录 {#table-of-contents}

- [AI Agent 使用 Mail Archiver MCP 可以做什么](#what-an-ai-agent-can-do-with-the-mail-archiver-mcp)
- [启用 MCP 服务器](#enabling-the-mcp-server)
- [身份验证](#authentication)
- [传输与端点](#transport-and-endpoint)
- [工具](#tools)
  - [list_accounts](#list_accounts)
  - [list_folders](#list_folders)
  - [search_emails](#search_emails)
  - [get_email](#get_email)
  - [get_attachment](#get_attachment)
  - [get_email_eml](#get_email_eml)
  - [get_email_raw](#get_email_raw)
  - [create_draft](#create_draft)
- [速率限制](#rate-limiting)
- [访问日志](#access-logging)
- [连接 Agent](#connecting-an-agent)
- [互联网暴露的安全指南](#security-guidance-for-internet-exposure)

## Enabling the MCP server {#enabling-the-mcp-server}

MCP server 在 `appsettings.json` 的 `Mcp` 部分进行配置（或使用等效的环境变量，例如 `Mcp__Enabled=true`）：

```json
"Mcp": {
  "Enabled": false,
  "AllowAttachmentDownloads": true,
  "DefaultPageSize": 20,
  "MaxResults": 100,
  "MaxAttachmentBytes": 10000000,
  "AllowMessageDownloads": true,
  "MaxMessageBytes": 10000000,
  "AllowDraftCreation": false,
  "MaxDraftBytes": 10000000,
  "RateLimitPerMinute": 120
}
```

| Setting | Default | Description |
| --- | --- | --- |
| `Enabled` | `false` | 主开关。当 `false` 时，`/mcp` 端点返回 `404`。 |
| `AllowAttachmentDownloads` | `true` | 当 `false` 时，`get_attachment` 会返回错误而不是附件字节。`get_email` 仍会返回有关附件的元数据。 |
| `DefaultPageSize` | `20` | 当调用方省略 `pageSize` 时，`search_emails` 使用的分页大小。 |
| `MaxResults` | `100` | `search_emails` 分页大小的上限；较大的值会被截断。 |
| `MaxAttachmentBytes` | `10000000` | `get_attachment` 将以 base64 格式内联返回的最大附件大小（以字节为单位）；较大的附件将被拒绝。 |
| `AllowMessageDownloads` | `true` | 当 `false` 时，`get_email_eml` 和 `get_email_raw` 会返回错误而不是消息。完整消息会携带其附件，因此该开关和 `AllowAttachmentDownloads` **都**必须为 `true`；关闭其中任何一个都会禁用这两个工具。 |
| `MaxMessageBytes` | `10000000` | `get_email_eml` 和 `get_email_raw` 将内联返回的最大消息大小（以字节为单位）；较大的消息将被拒绝。 |
| `AllowDraftCreation` | `false` | 写入工具 `create_draft` 的主开关。默认关闭：草稿会进入实时邮箱，而不是存档。 |
| `MaxDraftBytes` | `10000000` | `create_draft` 接受的正文上限；较大的正文将被拒绝。 |
| `RateLimitPerMinute` | `120` | 每个 API 密钥每分钟的固定窗口请求预算（参见 [Rate limiting](#rate-limiting)）。 |

## Authentication {#authentication}

MCP server 使用与 **REST API 相同的用户级 API 密钥**进行身份验证，并以 bearer token 的形式发送：

```
Authorization: Bearer ma_<43 url-safe base64 characters>
```


API 密钥在 Web UI 的 **API Keys** 下创建和管理。密钥会继承其所有者的确切权限（管理员可以看到所有账户；受限用户只能看到其分配的账户）。密钥可以独立于底层邮件账户进行撤销或过期。有关完整的密钥生命周期和权限模型，请参阅 [REST API authentication section](API.md#authentication) —— MCP 密钥并非独立的凭据存储库。

当 MCP server 被禁用，或者未提供/提供了无效的 bearer token 时，端点会分别返回 `404` / `401`（它永远不会重定向到登录页面）。

## 传输与端点 {#transport-and-endpoint}

MCP 服务器使用 **Streamable HTTP** 传输，并挂载在：

```
POST /mcp
```

它以 **stateless**（无状态）模式运行（每个 HTTP 请求对应一个 JSON-RPC 请求），这是对于不需要服务器向客户端发起请求（如 sampling 或 elicitation）的服务器所推荐的模式。工具通过标准的 MCP `tools/list` 请求进行发现，并通过 `tools/call` 进行调用。

## Tools {#tools}

### list_accounts {#list_accounts}

列出当前 API key 允许访问的邮件账户。返回 `id`, `name`, `emailAddress`, `provider`, `isEnabled` 和 `lastSync`。

**Parameters:** 无。

**Result:** 账户对象数组。请将返回的 `id` 与 `list_folders` 和 `search_emails` 一起使用。

### list_folders {#list_folders}

列出单个邮件账户的文件夹树，并包含每个文件夹的邮件计数。

**参数：**

| 名称 | 类型 | 必填 | 描述 |
| --- | --- | --- | --- |
| `accountId` | integer | yes | 邮件账户 ID (来自 `list_accounts`)。 |

**结果：** 文件夹对象的数组，每个对象包含 `name`、`fullPath`、`totalCount`、
`level` 和递归的 `children`。如果账户不存在或该密钥未获得授权，则返回空列表。

### search_emails {#search_emails}

通过全文查询、日期范围、账户、文件夹和方向搜索已归档的电子邮件。

**参数：**

| 名称 | 类型 | 是否必填 | 描述 |
| --- | --- | --- | --- |
| `q` | string | 否 | 全文搜索查询（主题、正文、发件人/收件人）。 |
| `from` | string (ISO-8601) | 否 | 发送日期在或晚于该 UTC 日期/时间的过滤器。 |
| `to` | string (ISO-8601) | 否 | 发送日期在或早于该 UTC 日期/时间的过滤器。 |
| `accountId` | integer | 否 | 限制为单个邮件账户 id。 |
| `folder` | string | 否 | 限制为单个文件夹完整路径（例如 `INBOX`）。 |
| `direction` | string | 否 | `incoming` 或 `outgoing`。 |
| `page` | integer | 否 | 从 1 开始的页码（默认为 `1`）。 |
| `pageSize` | integer | 否 | 每页大小；限制在 `[1, MaxResults]` 以内。`0` 使用 `DefaultPageSize`。 |
| `sortBy` | string | 否 | `sentdate`（默认）、`receiveddate`、`subject`、`from`、`to`。 |
| `sortOrder` | string | 否 | `asc` 或 `desc`（默认为 `desc`）。 |

**结果：** 一个包含 `items`（电子邮件摘要数组）、`page`、`pageSize`、`totalItems`、`totalPages` 的分页对象。每个摘要携带 `id`、`accountId`、`subject`、`from`、`to`、`sentDate`、`isOutgoing`、`hasAttachments` 和 `folderName`。将返回的 `id` 传递给 `get_email` 以获取完整正文和附件列表。

### get_email {#get_email}

获取单个已归档电子邮件的完整内容。

**参数：**

| 名称 | 类型 | 必填 | 描述 |
| --- | --- | --- | --- |
| `id` | integer | yes | 已归档的电子邮件 ID（来自 `search_emails`）。 |

**结果：** 一个包含所有摘要字段以及 `cc`、`bcc`、`receivedDate`、`messageId`、`textBody`、`htmlBody` 和 `attachments`（`{ id, fileName, contentType, size }` 数组）以及 `hasRawMessage`（是否 `get_email_raw` 可以返回原始版本）的单个电子邮件对象。如果电子邮件不存在或该密钥未获得其账户的授权，则返回 `null`。

### get_attachment {#get_attachment}

将单个电子邮件附件下载为 base64 blob。

**参数：**

| 名称 | 类型 | 是否必填 | 描述 |
| --- | --- | --- | --- |
| `id` | integer | yes | 附件所属的存档电子邮件 id。 |
| `attachmentId` | integer | yes | 附件 id（来自 `get_email` 的 `attachments`）。 |

**结果：** 一个包含 `id`、`emailId`、`fileName`、`contentType`、`size` 和 `base64Data`（原始附件字节，base64 编码）的对象。当 `Mcp:AllowAttachmentDownloads=false`、当附件超过 `Mcp:MaxAttachmentBytes` 或当密钥未获得该电子邮件账户授权时，该工具将返回错误。

### get_email_eml {#get_email_eml}

返回一个完整的 RFC 5322 消息 (`.eml`) 格式的电子邮件，该消息由存档字段重建而成：存储的标头 (`Received`, `Authentication-Results`, `X-Spam-*`, …)、正文和附件。适用于所有存档的电子邮件，但结果与接收到的原始字节并不完全一致，因此 DKIM 签名无法通过验证 —— 请为此使用 [`get_email_raw`](#get_email_raw)。镜像自 `GET /api/v1/emails/{id}/eml`。

**参数：**

| 名称 | 类型 | 是否必填 | 描述 |
| --- | --- | --- | --- |
| `id` | integer | yes | 存档的电子邮件 ID (来自 `search_emails`)。 |

**结果：** 一个包含 `emailId`、`kind` (`eml`)、`source` (`null`)、`sha256`、`size`、`encoding` 和 `content` 的对象。当 `encoding` 为 `utf-8` 时，`content` 是消息文本；当 `encoding` 为 `base64` 时，消息为 base64 编码（针对非有效 UTF-8 的消息，因此不会更改任何字节）。当 `Mcp:AllowMessageDownloads=false`、消息超过 `Mcp:MaxMessageBytes` 或密钥未获得该电子邮件账户授权时，该工具将返回错误。

### get_email_raw {#get_email_raw}

返回接收到的原始消息，用于垃圾邮件分析、DKIM/SPF/ARC 检查或取证。仅在存档时存储了原始消息的情况下可用（`RawMessages:Enabled`，参见 [Original Message Storage Settings](Setup.md#-original-message-storage-settings)）；`get_email` 将其报告为 `hasRawMessage`。镜像自 `GET /api/v1/emails/{id}/raw`。

**参数：**

| 名称 | 类型 | 是否必填 | 描述 |
| --- | --- | --- | --- |
| `id` | integer | yes | 存档的电子邮件 ID（来自 `search_emails`）。 |

**结果：** 与 `get_email_eml` 相同的对象，但具有 `kind` `raw`，并将 `source` 设置为原始捕获时的状态（`imap`、`graph`、`eml-file` — 确切的副本 — 或 `serialized`，由解析器重写并将换行符归一化为 CRLF）以及 `sha256` 存档时记录的校验和。返回与 `get_email_eml` 相同的错误，如果该电子邮件没有存储原始消息，则返回错误。

字节从存储位置读取 — 数据库或文件，取决于存档时的 `RawMessages:Storage`（参见 [Storage backend](RawMessages.md#storage-backend)）。使用 `RawMessages:FileSystem:VerifyChecksumOnRead`（默认 `true`）时，文件在返回前会重新计算哈希值；如果消息内容不再与记录的校验和匹配，则会报错拒绝返回，而不是直接返回。

### create_draft {#create_draft}

在活动邮箱的草稿文件夹中创建一个草稿邮件。这是唯一的写入工具。它永远不会发送邮件：草稿会留在邮箱中，等待人工审核、编辑并发送。

代理回复存档邮件的工作流程：

1. 调用 `list_accounts` 来查找账户。
2. 为该账户调用 `list_folders` 并选择标记为草稿的文件夹（众所周知的草稿文件夹、IMAP special-use `\Drafts`，或类似于 `Drafts` / `Entwürfe` 的名称）。切勿选择 `INBOX` 或已发送文件夹。
3. 为原始邮件调用 `get_email`。
4. 撰写回复并使用选定的草稿文件夹调用 `create_draft`。

服务器会根据活动文件夹列表重新验证建议的文件夹，并使用候选列表拒绝非草稿文件夹。使用 `originalEmailId` 时，主题默认为 `Re: <original subject>`，且 `In-Reply-To` / `References` 指向原始邮件。在 IMAP 上，草稿会附加 draft 标志（使用 `MessageFlags.Draft` 的 `AppendAsync`），在 Microsoft Graph 上则通过 `IsDraft=true` 创建。草稿文件夹永远不会自动创建；如果不存在，调用将返回包含候选文件夹的错误。以此方式创建的草稿可能会在下次同步时被同步回存档中，除非该文件夹被排除。

**参数：**

| 名称 | 类型 | 必填 | 描述 |
| --- | --- | --- | --- |
| `accountId` | integer | 是 | 来自 `list_accounts` 的邮件账户 id。 |
| `draftFolder` | string | 是 | 由 `list_folders` 返回的草稿文件夹完整路径。 |
| `to` | string | 是 | 收件人地址，以逗号分隔。 |
| `cc` | string | 否 | 抄送 (CC) 收件人地址，以逗号分隔。 |
| `subject` | string | 否 | 当给定 `originalEmailId` 时，默认为 `Re: <original subject>`。 |
| `body` | string | 是 | 草稿正文，最多 `Mcp:MaxDraftBytes`。 |
| `bodyIsHtml` | boolean | 否 | 当 `body` 为 HTML 时为 `true`，默认为 `false`。 |
| `originalEmailId` | integer | 否 | 要回复的来自 `get_email` 的存档邮件 id。 |

**结果：** `{ success, provider, accountId, draftFolder, messageId, error, candidates }`。
当建议的文件夹被拒绝或未找到文件夹时，`candidates` 会列出检测到的草稿文件夹。成功操作会作为 `DraftCreated` 记录在 **Logs** 页面上。受 `Mcp:AllowDraftCreation`（默认为 `false`）限制；账户访问遵循与读取工具相同的每用户范围限制。不支持 IMPORT 账户和附件。

## 速率限制 {#rate-limiting}

MCP 服务器拥有其自身的固定窗口速率限制策略 (`"Mcp"`)，该策略按非机密 API-key 前缀（`ma_...` 令牌的前 11 个字符）进行划分；当不存在 Bearer 令牌时，则回退至客户端 IP。预算通过 `Mcp:RateLimitPerMinute` 进行配置（默认为每分钟 `120`）。一旦超过限制，端点将返回带有 `Retry-After` 标头的 `429 Too Many Requests`。这与 REST API 的速率限制策略是相互独立的。

## 访问日志 {#access-logging}

每一次工具调用都会通过与 REST API 相同的 `IAccessLogService` 进行记录，
并包含所属用户名和匹配的访问类型（`Search`、`Open`、
`Download`）。因此，MCP 活动会与 REST API 和 web-UI 活动一起显示在 **Logs** 页面上，
从而形成统一的审计追踪。

## 连接代理 {#connecting-an-agent}

MCP server 使用标准的 MCP Streamable HTTP 传输协议，因此任何支持 HTTP 的 MCP client 都可以进行连接。URL 是应用程序的基础 URL 加上 `/mcp`，例如 `http://localhost:5179/mcp`，API key 通过 `Authorization: Bearer ma_...` 请求头提供。

对于通过标准 MCP client JSON 配置的代理，条目如下所示：

```json
{
  "mcpServers": {
    "mail-archiver": {
      "url": "https://archive.example.com/mcp",
      "headers": {
        "Authorization": "Bearer ma_<your-api-key>"
      }
    }
  }
}
```

## 网络暴露的安全指南 {#security-guidance-for-internet-exposure}

MCP 服务器的设计确保了在应用默认设置和下述加固措施的情况下，只有持有显式颁发给账户的有效用户 API 密钥，存档邮件才能离开系统。**在将 `/mcp` 暴露给互联网之前，必须阅读以下内容**。

### 强制性要求（阻止漏洞利用 / 数据外泄） {#mandatory-block-exploitation-data-exfiltration}

1. **仅限 HTTPS。** 在边缘（反向代理）处终止 TLS。通过明文 HTTP 传输的 Bearer API 密钥可能会被窃听并重用。
2. **除非确实需要，否则请保持 `Mcp:Enabled=false` 处于关闭状态。** 当禁用时，`/mcp` 将返回 `404` 且没有任何代码路径可达；对于不需要 AI 代理访问的部署，这是安全的默认设置和安全状态。
3. **在端点上强制执行速率限制。** `"Mcp"` 策略（`Mcp:RateLimitPerMinute`，默认 `120`）应用于映射的 `/mcp` 端点。它根据非机密的 API 密钥前缀（`ma_...` 令牌的前 11 个字符）或在不存在 Bearer 令牌时的客户端 IP 进行分区。**针对互联网暴露调低 `RateLimitPerMinute`**（例如 `30`–`60`）—— MCP 工具调用比 REST 调用更重，当不受信任的客户端可以访问时，不应让端点保持高预算。
4. **必须谨慎信任反向代理 `X-Forwarded-For`。** 速率限制器会回退到 `RemoteIpAddress`，在代理环境下，除非 `UseForwardedHeaders` 接收到真实的客户端 IP，否则 `RemoteIpAddress` 为代理 IP。确保您的代理正确设置了 `X-Forwarded-For`，并且只有您的代理可以设置它；否则攻击者可以伪造速率限制分区。
5. **不要将 `/mcp` 放在 CDN 缓存之后。** MCP 响应是基于请求的 JSON-RPC，绝不能被缓存 —— 缓存既会破坏协议，也会导致一个用户的结果泄露给另一个用户。在边缘处将 `/mcp` 标记为不可缓存（`Cache-Control: no-store`）。

### API 密钥卫生（阻止未经授权的访问） {#api-key-hygiene-block-unauthorized-access}

6. **为 MCP 代理颁发专用的、短寿命的密钥。** 单个 `ma_...` 密钥对 `/api` 和 `/mcp` 同时有效；目前没有基于协议范围的区分。因此：
   - **为每个代理创建独立的密钥**（不要将用于报告脚本的密钥重用于外部 LLM 代理）。
   - 始终设置较短的 `ExpiresAt` 并进行轮换；在代理停用时立即撤销。
   - 优先使用由**受限（非管理员）用户**拥有的密钥，该用户仅被分配了代理所需的账户。管理员密钥可以查看*所有*邮件账户；受限密钥可以限制爆炸半径。
7. **像对待密码一样对待 API 密钥。** 它是一种 Bearer 凭据。切勿将其嵌入客户端代码，切勿记录日志，切勿将其提交到代码库。将其放入 MCP 客户端的安全存储中，并在怀疑遭到破坏时进行轮换。
8. **在日志页面进行审计。** 每次工具调用都会记录在所属用户的 `AccessLogs`（`Search`, `Open`, `Download`）中。定期检查 MCP 活动是否存在异常模式（容量激增、非工作时间读取、大规模下载）。

### 返回数据的信任模型（阻止下游危害） {#trust-model-for-returned-data-block-downstream-harm}

9. **邮件正文和附件属于不受信任的内容**，正如它们进入邮箱时的状态一样。它们可能包含恶意软件、钓鱼链接或活跃的 HTML/JavaScript。
   - `get_email` 返回的是**原始且未经处理的** `htmlBody`。在没有进行清理（使用 DOMPurify / `HtmlSanitizer` / 沙箱）的情况下，**不要**将其渲染给人类。渲染原始存档 HTML 是一个存储型 XSS 向量。
   - `get_attachment` 返回带有原始 `contentType` 的原始字节。**不要**自动打开或自动执行附件；将 `contentType` 字段视为不受信任的元数据，而不是安全的指令。
   - `get_email_eml` 和 `get_email_raw` 返回包含每个附件的完整消息。相同的规则适用于其每个部分。
10. **不要让代理在未经确认的情况下根据邮件内容执行写操作。** 恶意邮件可能包含针对消费 LLM 的提示注入（prompt-injection）文本。在代理自身的逻辑中强制执行权限和确认 —— 系统提示词（system prompt）并不是安全边界。

### 深度防御建议 {#defense-in-depth-recommendations}

11. **在网络层限制 `/mcp`**（例如，在反向代理处仅允许代理主机的 IP / VPN 范围），作为 API 密钥认证之外的补充。这是针对互联网暴露最有效的控制措施。
12. **如果您的代理不需要附件字节，请将 `Mcp:AllowAttachmentDownloads` 降低至 `false`** —— 附件外泄是数据量最大的路径。元数据（文件名、内容类型、大小）仍通过 `get_email` 返回。
13. **降低 `Mcp:MaxAttachmentBytes`** 至代理实际需要的最小值（默认 `10000000` ≈ 10 MB）。这限制了 API 密钥每次请求可以拉取的最大单次响应。对于 `Mcp:MaxMessageBytes` 也是如此，或者当代理不需要完整消息时，将 `Mcp:AllowMessageDownloads` 设置为 `false`。
14. **降低 `Mcp:MaxResults` 和 `Mcp:DefaultPageSize`** 以限制 API 密钥每次请求可以拉取的最大搜索结果（默认 `100` / `20`）。
15. **在运营层面监控 `AccessLogs` 和速率限制拒绝（`429`）**。来自单个密钥前缀的突然激增是撤销该密钥的信号。
