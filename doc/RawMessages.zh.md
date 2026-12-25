# 📧 Original Message Storage {#original-message-storage}

[← Back to Documentation Index](index.md)

## 📋 Overview {#overview}

默认情况下，归档保留电子邮件的**解析部分**：标头、文本和 HTML 正文、附件。导出的 `.eml` 是从这些字段重建的。

这足以阅读电子邮件，但它并不是**接收到的**原始消息。传输编码、MIME 边界和标头折叠（header folding）与原始消息不同，因此重建的消息不再能通过其 DKIM 签名验证，且垃圾邮件扫描器的评分也会有所不同。

启用原始消息存储后，归档会在保留解析字段的同时，保留消息到达时的完整内容。存储的原始消息是归档可以证明已送达的内容。

| | 仅解析字段 | 包含存储的原始消息 |
| --- | --- | --- |
| 标头、正文、附件 | ✅ | ✅ |
| 字节级精确的消息 | ❌ | ✅ |
| DKIM 签名验证 | ❌ | ✅ |
| 取证用途（法庭、审计） | 有限 | ✅ |

## 🎯 原始消息存储的提供位置 {#where-the-original-is-served}

一旦存储，只要需要完整消息的地方都会返回原始消息：

| 位置 | 发生的情况 |
| --- | --- |
| 邮件详情页上的 **Export EML** 按钮 | 如果存在存储的原始消息，则提供该原始消息；对于未存储原始消息的归档邮件，则回退到重构版本。 |
| **Restore to a mailbox** | 如果存在存储的原始消息，则追加存储的原始消息；对于未存储原始消息的归档邮件，则回退到重构版本。 |
| `GET /api/v1/emails/{id}/raw` | REST API 下载，请参阅 [REST API guide](API.md#download-original-message)。 |
| `get_email_raw` | MCP 工具，请参阅 [MCP guide](MCP.md#get_email_raw)。 |

响应会告知您获取的是哪种形式，因此调用者无需检查字节即可区分真实的原始消息与重构消息：

| 信号 | 含义 |
| --- | --- |
| `X-Raw-Message-Source: imap` | 来自 IMAP 服务器的精确副本 (`BODY[]` 交付状态)。 |
| `X-Raw-Message-Source: graph` | 精确副本，MIME 内容交换返回。 |
| `X-Raw-Message-Source: eml-file` | 精确副本，导入的 `.eml` 文件内容。 |
| `X-Raw-Message-Source: smtp` | [SMTP ingest](SmtpIngest.md) 监听器接收到的 SMTP `DATA` 字节的精确副本。 |
| `X-Raw-Message-Source: serialized` | 解析后重新写入的消息。除了换行符为 CRLF 外，其余部分完全相同 (MBox 导入，IMAP 恢复获取)。 |
| `X-Raw-Message-Sha256` | 存储的原始消息的 SHA-256。 |
| `X-Raw-Message-Reconstructed: true` | 未存储原始消息；消息已重构。无校验和头部。 |
| `X-Raw-Message-Storage` | 读取原始消息的后端 (`postgres` 或 `filesystem`)。 |

文件名也会说明这一点：存储的原始消息为 `email-{id}-original-...eml`，重构消息为 `email-{id}-...eml`。

当存储的原始消息**校验和失败**时，导出和还原操作将被拒绝并返回错误消息。如果返回重构版本，将会掩盖归档副本已被篡改的事实，而这正是归档系统绝对不能做的事情。

还原操作会读取存储的原始消息，并通过提供者的客户端进行追加，因此邮箱会接收到原始的头部和 MIME 结构。在 IMAP 上，客户端会再次序列化消息，因此无法保证在传输线路上是完全一致的字节流。在 Microsoft 365 上，归档字节会原封不动地传输，因为 Graph 接受 MIME 形式的消息。归档副本本身永远不会被修改。

## ⚙️ Settings {#settings}

所有设置都位于 `RawMessages` 部分，或者作为带有 `RawMessages__` 前缀的环境变量。

| Setting | Default | Description |
| --- | --- | --- |
| `RawMessages:Enabled` | `false` | 存储每封新归档电子邮件的原始邮件。在启用此设置之前归档的电子邮件没有原始邮件。 |
| `RawMessages:MaxMessageSizeMb` | `50` | 大于此大小的消息将在不带原始邮件的情况下进行归档。`0` = 无限制。 |
| `RawMessages:IncludeGraph` | `true` | 同时也为 Microsoft 365 (Graph) 账户存储原始邮件。每条消息会额外消耗一个 Graph 请求，这会占用节流预算。 |
| `RawMessages:Storage` | `postgres` | 消息字节的保存位置：`postgres`（在数据库中）或 `filesystem`（归档旁边的 gzip 文件）。参见 [Storage backend](#storage-backend)。 |
| `RawMessages:FileSystem:BasePath` | `RawMessages` | 消息文件写入的目录，相对于应用程序的内容根目录。在 Docker 中请将其指向一个挂载卷。 |
| `RawMessages:FileSystem:ShardDepth` | `2` | 电子邮件 ID 分散的两个字符目录层级数量。`2` 会产生 10,000 个目录，`0` 是扁平的。这可以在大型归档中保持较低的单目录文件计数。 |
| `RawMessages:FileSystem:VerifyChecksumOnRead` | `true` | 在每次下载时重新计算文件的 SHA-256，并将其与归档时记录的校验和进行比较。如果不匹配，下载将以 HTTP 500 失败，而不是提供被篡改的字节。 |

### Sizing {#sizing}

存储容量的增长量大约等于每封邮件的大小（包括其附件），并经过 gzip 压缩。附件在存储的原始邮件中**不会**进行去重，因此带有大型附件的电子邮件会产生两次该附件的成本：一次在去重的附件存储中，一次在原始邮件中。请按不含原始邮件的归档数据库大小的约 **两倍** 进行规划。

启用该设置不会回填现有邮件。只有新归档的电子邮件才会获得原始邮件。

## 💾 存储后端 {#storage-backend}

`Storage` 设置决定了字节存储的位置。无论配置哪种后端，**元数据行始终保留在
数据库中**，并持有 SHA-256、大小、捕获源以及（对于文件）相对路径。该行数据让归档能够证明存储的消息应包含的内容。

### postgres (默认) {#postgres-default}

压缩后的消息存储在 `mail_archiver."RawMessages"` 的 `Content` 列中。
这是归档一直以来的行为，且不需要额外的卷。

当数据库已经是您的备份单元，且您希望只需备份和恢复一个对象时，请选择此项。

### filesystem {#filesystem}

消息被写入 `{BasePath}/{xx}/{yy}/{id}.eml.gz`，其中 `xx`/`yy` 是从电子邮件 ID 推导而来的。数据库行仅保留元数据。

当归档规模大到原始文件会占据数据库主要体积时，或者当您希望将消息文件放在更便宜或独立的存储上时，请选择此项。

!!! danger "在 Docker 中挂载卷"
    默认的 `BasePath` (`RawMessages`) 解析为**容器内部**的 `/app/RawMessages`。
    如果没有绑定挂载（bind mount），该目录将属于容器的可写层，因此每次重新创建容器——包括执行 `docker compose down && docker compose up -d`、镜像更新或带有临时层的宿主机重启——都会带走所有存储的原始文件，而数据库行则会保留。

    使用 filesystem 后端时，请务必将目录挂载到宿主机：

    ```yaml
    services:
      mailarchive-app:
        volumes:
          - ./raw-messages:/app/RawMessages
    ```

    宿主机路径（此处为 `./raw-messages`）是您需要备份的内容。容器路径必须与 `RawMessages:FileSystem:BasePath` 匹配，或者将 `RawMessages:FileSystem:BasePath` 设置为
    您选择的挂载点。如果您移动了挂载点，请保持 `BasePath` 指向它：存储的 `StoragePath` 值是相对的，因此它们可以持续解析。

### 切换后端 {#switching-backends}

读取操作遵循每行记录的存储方式，而非配置的设置。在您更改 `Storage` 后，早期归档的消息仍可以从其所在位置进行下载。
该设置仅影响**新归档**的邮件。

要移动已存储的内容，请运行存储迁移。请参阅 [CLI commands](CLI.md#moving-stored-original-messages) 获取完整参考：

```bash
# database -> filesystem
docker compose exec mailarchiver dotnet MailArchiver.dll \
  --migrate-raw-storage --from postgres --to filesystem

# filesystem -> database
docker compose exec mailarchiver dotnet MailArchiver.dll \
  --migrate-raw-storage --from filesystem --to postgres
```

迁移保证的内容：

- 在复制之前，每条消息都会根据其记录的校验和进行验证。失败的消息将留在原处并报告：损坏的原始文件绝不会被传播，且其唯一的副本绝不会被删除。
- 只有在移动文件的数据库事务提交后，文件才会被删除，因此中断的运行不会导致唯一副本丢失。
- 运行过程是可恢复的。通过 `StorageType` 列选择工作内容，因此重新启动命令将继续处理尚未完成的部分。
- 如果有任何消息失败，退出码为 `1`，否则为 `0`。

归档运行并不强制要求进行迁移。迁移仅用于将现有的字节移动到另一个后端。

## 🛟 备份与恢复 {#backup-and-restore}

=== "postgres backend"
    无需额外操作。原始数据是数据库的一部分，包含在常规的
    dump 中，参见 [Backup and Restore](BackupRestore.md)。

=== "filesystem backend"
    请将 `BasePath` 目录**连同**数据库 dump 一起进行备份。

    如果不备份文件而仅进行数据库恢复，会导致存档中的某些行无法提供其内容。
    在这种情况下，下载请求会返回 HTTP 404 错误，而不是返回错误的数据，
    且电子邮件本身仍可通过其解析字段进行读取。

## 🗑️ 删除电子邮件 {#deleting-an-email}

删除电子邮件会将其原始文件一并移除：保留规则、手动单条或批量删除，以及整个邮件账户的删除，都是在同一操作中移除该文件的。由于使用了 `postgres` 后端，因此无需额外操作，因为字节是在级联删除操作已经移除的行内传输的。

文件是在电子邮件行**提交后**被删除，而不是之前。这两个步骤不能合并为一个事务，因为文件不属于数据库事务的一部分，所以其中一个必须在第二个。这种顺序是安全的：例如，如果删除操作在锁定记录上失败或回滚，则原始文件保持不变；如果在两个步骤之间发生崩溃，则会留下一个没有行的文件，随后由下文提到的清理程序回收。另一种顺序则会破坏仍然存在的电子邮件的原始文件。

**孤儿文件会被收集。** 任何遗漏的文件，包括在本次清理机制存在之前由删除操作留下的文件，都会通过 `BasePath` 的定期扫描进行移除，该扫描会将每个文件与行进行比对，并删除没有任何电子邮件引用的文件：

| 设置 | 默认值 | 含义 |
| --- | --- | --- |
| `RawMessages__FileSystem__OrphanCleanupEnabled` | `true` | 开启或关闭扫描 |
| `RawMessages__FileSystem__OrphanCleanupIntervalHours` | `24` | 运行频率 |
| `RawMessages__FileSystem__OrphanCleanupGraceHours` | `24` | 早于此时间的文件的永远不会被触碰 |
| `RawMessages__FileSystem__OrphanCleanupStartupDelaySeconds` | `300` | 首次运行前的延迟，以便先完成挂起的存储迁移 |

宽限期是确保扫描安全的关键：导入操作在提交指向该文件的行之前会先写入文件，因此刚刚写入的文件不应被误认为是孤儿文件。由于写入中断而导致的半写入 `.tmp` 文件也会根据同一规则进行收集。使用 `postgres` 后端时，扫描不会执行任何操作，甚至不会遍历目录。

## 🔍 验证归档 {#verifying-an-archive}

归档时记录的校验和是实现验证的基础。

- **下载时**（`VerifyChecksumOnRead=true`，默认值）会对文件进行哈希计算并进行比对。如果校验不匹配，将以 HTTP 500 错误拒绝下载。
- **在存储迁移期间**，每个消息在双向复制前都会进行验证。
- **按计划执行**（`RawMessages:IntegrityCheck:Enabled`，默认关闭）通过后台扫描遍历整个归档：在两个后端上，对每个存储的原始文件进行哈希计算，并与归档时记录的校验和进行比对。该扫描过程采用分批处理且具备重启安全性：针对消息 ID 的游标和正在进行的扫描计数器存储在单个状态行中，因此应用程序重启后会从上次停止的地方精确继续，而完成一次扫描后会在 `IntegrityCheck:IntervalHours` 之后重新开始。每一个不匹配、每一个缺失的文件以及每一个无法读取或解压的原始文件都会以 error 级别记录日志，并包含电子邮件 ID 和原因。

| Setting | Default | Meaning |
| --- | --- | --- |
| `RawMessages__IntegrityCheck__Enabled` | `false` | 开启或关闭计划扫描 |
| `RawMessages__IntegrityCheck__IntervalHours` | `168` | 全量扫描运行的频率 |
| `RawMessages__IntegrityCheck__BatchSize` | `200` | 每批次验证的行数；检查点按批次推进 |
| `RawMessages__IntegrityCheck__StartupDelaySeconds` | `300` | 第一次扫描前的延迟，以便先完成启动过程 |

由于元数据行位于数据库中，而字节可能位于磁盘上，因此校验和比对是发现文件在应用程序之外被篡改的唯一方法。

## ⚠️ Things to know {#things-to-know}

- **启用不会进行回填。** 只有在切换后归档的邮件才会获得原始邮件。
- **缺失的原始邮件会被记录为错误。** 当捕获被拒绝（如上述 `MaxMessageSizeMb`，无可用捕获）或写入配置的后端失败时，日志会携带包含邮件 ID 和原因的错误。邮件会保留在归档中但没有其原始邮件；没有自动回填，也没有重试机制。
- **详情页面会标记缺失的原始邮件。** 在启用 `RawMessages:Enabled` 的情况下，详情页面会在标题上方显示一条通知。它会查询存储后端，因此消失的文件系统文件也会被标记。邮件列表不会在每行显示徽章；否则在状态列中会占用过多空间。
- **重建的内容并非原始邮件。** 对于没有存储原始邮件的电子邮件，每个下载路径都会返回一个重建的消息，并通过 `X-Raw-Message-Reconstructed: true` 进行说明。
- **文件系统意味着两个备份单元。** 数据库和消息目录必须一起恢复，否则行数据虽然存在，但会丢失其内容。
- **`VerifyChecksumOnRead` 会消耗 CPU。** 每次下载大型消息时都会进行解压缩和哈希计算。除非你已经测量到了问题，否则请保持开启状态；这是防止磁盘上发生静默篡改的唯一保护措施。
- **存储的原始邮件不会进行去重。** 出现在许多电子邮件中的附件会在附件存储中存储一次，但在每封邮件的原始邮件内部会各存储一次。
- **删除操作也会移除原始邮件。** 通过保留策略或手动删除的电子邮件会连同其存储的原始邮件（文件和行）一并删除。归档不再列出的内容不会被保留。

## 🔗 相关链接 {#see-also}

- [CLI Commands](CLI.md#moving-stored-original-messages) - 完整的存储迁移过程
- [Setup and Parameters](Setup.md) - 所有配置参数
- [REST API](API.md#download-original-message) - `/raw` 端点
- [MCP Server](MCP.md#get_email_raw) - `get_email_raw` 工具
- [Backup and Restore](BackupRestore.md) - 备份内容说明
- [Attachment Deduplication](AttachmentDeduplication.md) - 附件存储方式说明
