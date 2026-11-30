# 📤 Date-Windowed Offload {#date-windowed-offload}

[← Back to Documentation Index](index.md)

## 📋 Overview {#overview}

Offload（卸载）应用会将晚于截止日期的存档邮件追加到另一个邮箱中，并保留存档中所有较旧的邮件。它适用于迁移场景：即新邮箱仅需持有近期邮件，而完整的历史记录仍可通过 Mail Archiver 进行访问。

它与 [Copy All Emails to Another Mailbox](MailboxMigration.md) 在五个方面有所不同：

| | Copy All Emails | Offload |
|---|---|---|
| 日期过滤器 | 无，全部或全无 | 截止日期，带有可选的上界 |
| 可重复执行 | 否，会再次追加所有内容 | 是，会跳过目标邮箱已有的内容 |
| 文件夹排除 | 否 | 是，可配置 |
| 文件夹重命名 | 否 | 是，可配置 |
| 预览 | 否 | 运行 dry run（试运行）并报告每个文件夹的情况，而不进行写入 |

Offload 仅会对目标进行追加操作。它绝不会从存档中删除内容，也绝不会触碰源邮箱。

## 🔁 Repeating a run is safe {#repeating-a-run-is-safe}

在第一次追加之前，整个目标邮箱会被建立索引，并且每条消息都会针对该索引进行检查。因此，重复运行不会追加已经到达的消息，而是将其报告为“已存在”。这带来了三个实际的后果：

- 中断的运行可以通过简单地再次运行来恢复。
- 完成的运行可以作为验证步骤重复执行。正确的结果是：没有追加任何内容，且所有内容都已存在。
- 在目标邮箱上删除的消息会在下次运行时重新出现，因为它们已不再存在于索引中。

两个标准决定了消息是否已存在，遵循以下顺序：

1. **Message-ID**（经过规范化），连同主题（subject）和发送日期（send date）。日期必须在一天之内一致；如果任何一方没有可用的日期，则仅比较主题。这完成了绝大部分工作。与同步（sync）过程一样，如果发送者在一天内多次对未更改的主题重用 `MessageId`，仍可能被视为已存在，在这种情况下，邮件不会被追加到目标邮箱。
2. **指纹（Fingerprint）**，基于发送者、收件人、主题以及两秒钟内的发送时间。这涵盖了那些存储的 Message-ID 缺失或格式错误的邮件。此类邮件根本无法通过原始 Message-ID 进行恢复，因此如果没有第二个标准，它们在每次运行中都会产生重复。

任务会单独报告有多少匹配项来自指纹，因为它是可能发生静默失败的标准。

## ⚙️ Configuration {#configuration}

一个新的 `Offload` 部分，其默认值可还原之前的行为：

```json
"Offload": {
  "MaxConcurrentJobs": 1,
  "PrefetchMaxMessages": 500000,
  "ExcludedSourceFolders": [],
  "FolderRenameMap": {},
  "MarkAsSeen": true
}
```

| Key | Default | Purpose |
|---|---|---|
| `MaxConcurrentJobs` | `1` | 同时运行的恢复或 offload 任务数量。设置为 1 可保持任务队列始终具备的严格串行行为。无论此值如何，每个目标邮箱最多只能运行一个任务。 |
| `PrefetchMaxMessages` | `500000` | 从目标邮箱建立索引的消息数量上限。超过此值后，重复检查将缩小到单个文件夹并记录该行为。 |
| `ExcludedSourceFolders` | empty | 永不进行 offload 的源文件夹。在重命名之前进行匹配，并涵盖子文件夹。 |
| `FolderRenameMap` | empty | 重写源文件夹路径的前导段。 |
| `MarkAsSeen` | `true` | 追加的邮件是否标记为已读。 |

两个文件夹设置故意保持为空。在未被要求的情况下重写或丢弃文件夹会令任何正在使用恢复路径的用户感到意外，因此在没有任何配置的情况下运行会迁移所有内容（包括垃圾邮件文件夹），并在目标邮箱自带的特殊文件夹旁边创建第二套特殊文件夹。

### Folder exclusions and renaming {#folder-exclusions-and-renaming}

对于从 Exchange 到 Dovecot 的迁移，这两个设置通常如下所示：

```json
"ExcludedSourceFolders": ["Junk E-Mail", "Deleted Items"],
"FolderRenameMap": {
  "Sent Items": "Sent",
  "Deleted Items": "Trash",
  "Junk E-Mail": "Junk"
}
```

如果没有重命名映射（rename map），每个迁移后的邮箱都会同时拥有 `Sent` 和 `Sent Items`，因为 Dovecot 会预先创建它自己的 special-use 文件夹。

关于这些设置如何应用，有四点值得注意，因为每一项都可能带来意外：

1. **排除规则首先进行匹配**，针对的是源名称。如果先进行重命名，那么针对 `Deleted Items` 的排除规则在它变成 `Trash` 后将永远不会触发。
2. **重命名会重写最长的匹配路径前缀**，且基于段边界。将 `Sent Items` 变为 `Sent` 也会将 `Sent Items/2019` 变为 `Sent/2019`，并保持 `Sent Items Archive` 不变。
3. **匹配不区分大小写**，且 `/` 和 `\` 都被视为分隔符。
4. **两个源文件夹可能会合并为一个目标。** 将 `Sent Items` 和 `Sent` 都变为 `Sent` 是允许的，且不会打开两次目标文件夹。

在两次运行之间更改重命名映射不会导致任何重复，因为重复检查覆盖的是整个目标邮箱，而不是单个解析后的文件夹。

## 🖥️ Running it from the interface {#running-it-from-the-interface}

在账户详情页面，**Offload to Another Mailbox** 会打开一个表单，包含目标邮箱、目标根文件夹、是否保留文件夹结构、日期窗口、dry run 开关，以及是否将追加的邮件标记为已读。配置好的排除规则和重命名映射将以只读方式显示，因此运行过程绝不会令人意外。

任务会被加入队列，其进度和按文件夹生成的报告会显示在任务状态页面以及 **Jobs** 下。按文件夹生成的报告会列出源文件夹名称，因此它仅向启动任务的用户和管理员显示。

目标邮箱可以是一个禁用的 IMAP 账户，例如在正式上线前配置迁移目标；如果目标不可达，运行会在连接时报错。Microsoft 365 账户不能作为 offload 目标；Graph 恢复路径保持不变。

### Who may run it {#who-may-run-it}

管理员可以在任何两个账户之间进行 offload。自我管理人员（self-manager）**只能在分配给他们的账户之间**进行 offload，包括两端：源端，因为账户页面已经进行了范围限制；以及目标端，因为目标列表被缩小到相同的集合，并且在任务启动时会再次针对该集合进行请求检查。因此，仅分配了一个账户的自我管理人员将没有符合条件的 target，并会收到提示。

范围限制（Scoping）源自 `IAccountAccessResolver`，即 REST API 和 MCP 服务器使用的同一个解析器，因此对于“谁可以使用哪个邮箱”只有一个定义。决策本身存在于 `OffloadTargetEligibility` 中，目标列表和请求检查都会调用它，因此表单提供的选项与服务器接受的内容不会出现偏差。

## ⌨️ Running it from the command line {#running-it-from-the-command-line}

```bash
docker compose exec mailarchive-app dotnet MailArchiver.dll \
  --offload --source-account-id 3 --target-account-id 7 \
  --since 2025-08-01 \
  [--until 2026-08-01] [--target-folder INBOX] \
  [--preserve-folders] [--dry-run] [--no-mark-seen]
```

| Argument | Meaning |
|---|---|
| `--source-account-id` | 从该账户读取存档邮件。必填。 |
| `--target-account-id` | 追加到的 IMAP 账户。必填，且必须与源账户不同。 |
| `--since` | 发送日期的包含性下界，`YYYY-MM-DD`。必填。 |
| `--until` | 可选的包含性上界。 |
| `--target-folder` | 目标邮箱中的根文件夹。默认为 `INBOX`。 |
| `--preserve-folders` | 在根文件夹下重新创建源文件夹结构。 |
| `--dry-run` | 报告将会发生的操作，不进行任何追加。 |
| `--no-mark-seen` | 追加时不带 Seen 标记。 |

退出码：

| Code | Meaning |
|---|---|
| `0` | 所有内容均已追加或已存在。 |
| `1` | 至少有一条消息失败，或运行本身失败。 |
| `2` | 调用错误：参数错误或缺失、未知账户、目标不是 IMAP、源等于目标。 |

单次调用处理一个邮箱，这使得通过包含源、目标和截止日期的 CSV 文件可以实现大规模邮箱群的处理自动化。

> **同时运行多个任务。** “每个目标一个任务”的规则仅存在于单个进程内部，因此针对*同一个*目标邮箱的两个并发命令行调用可能会在另一个开始写入之前各自获取重复检查索引，从而导致两者都追加了相同的邮件。请对工作进行分区，确保每个并发调用都有不同的目标，这在 CSV 的每一行都是不同邮箱的情况下是常态。

## 🗓️ How the cutoff is interpreted {#how-the-cutoff-is-interpreted}

- 过滤器是针对**发送日期（the send date）**，而不是邮件被存档的时间。存档时间戳是存档运行的时间，对于截止日期没有意义。
- 诸如“过去十二个月”之类的相对窗口在**任务创建时会被解析为固定日期**。任务可能会运行很长时间并在之后重复执行，它必须每次都选择相同的邮件；存储相对窗口会导致时间漂移。
- 截止日期按**配置的显示时区**进行解析，即搜索界面显示的相同时区，且下界从该日期的 00:00 开始包含。上界包含该整天。相对窗口（“过去 N 个月”）同样在显示时区中解析，这与 `SentDate` 的存储方式一致。

### Known limitation {#known-limitation}

- 当重复检查索引达到 `Offload:PrefetchMaxMessages` 时，范围会缩小并记录日志，而不是针对单个文件夹进行重试。索引构建器提供的 `restrictToFolder` 回退机制目前不被 offload 路径使用；提高限制是目前支持的补救措施。

## 📋 A migration, end to end {#a-migration-end-to-end}

1. 创建目标邮箱。如需批量创建，请参阅 [Account Import](Account-Import.md) 中的 CSV 批量导入。
2. 配置 `Offload:ExcludedSourceFolders` 和 `Offload:FolderRenameMap`。两者默认均为空，因此跳过此步骤会迁移垃圾邮件文件夹并创建重复的特殊文件夹。
3. 在进行 offload 之前，确认每个源邮箱已完全存档。
4. **对所有内容进行 dry run。** 在进行任何写入之前，检查计数和解析后的目标文件夹名称。
5. 正式运行。从 `MaxConcurrentJobs` 为 2 开始，仅在观察目标服务器的应对情况后才提高该值；Dovecot 会限制每个用户和每个 IP 的并发连接数。
6. 重复运行以进行验证。预期结果是：没有追加任何内容，且所有内容都已存在。
7. 禁用源账户。

吞吐量受 `BatchOperation:PauseBetweenEmailsMs` 限制，默认为 50 ms，因此在计算服务器延迟之前，每秒最多允许二十次追加。

## 🔍 What the counters mean {#what-the-counters-mean}

| Counter | Meaning |
|---|---|
| Appended | 已写入目标。在 dry run 中，表示将会被写入的内容。 |
| Already present | 目标已持有，通过任一标准判定。 |
| of those by fingerprint | 有多少是通过第二个标准（而非 Message-ID）识别出来的。 |
| Excluded folder | 因源文件夹被排除而跳过。 |
| Failed | 无法追加。 |

如果重复检查索引未覆盖整个目标邮箱，系统会报告警告，这发生在超过 `PrefetchMaxMessages` 或文件夹无法读取时。在这种状态下，重复运行可能会追加那些在未建立索引的部分中已经存在的邮件。

## ⚠️ Notes and limits {#notes-and-limits}

- 恢复的邮件现在将其**原始投递时间**作为 IMAP 内部日期，该日期取自消息的 `Received` 链，并回退到发送日期。此前它携带的是存档运行的时间，这破坏了服务器端的到达时间排序以及目标端任何基于年龄的规则。
- 由于重复运行会跳过已存在的内容，错误的内部日期无法通过重新运行来纠正：消息会被识别并跳过。请在正式运行前确保这一点正确，否则请删除目标端受影响的消息并重新运行。
- Microsoft 365 不支持作为 offload 目标。
- 重复检测只能识别它在目标邮箱中能看到的内容。通过其他途径到达目标邮箱的邮件，仅在两个标准恰好与其匹配时才能被捕获。
