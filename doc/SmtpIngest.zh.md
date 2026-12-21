# 📬 SMTP Ingest {#smtp-ingest}

[← Back to Documentation Index](index.md)

## 📋 Overview {#overview}

SMTP ingest 让上游邮件服务器（Postfix, Mailcow, Exchange, ...）通过 SMTP 将邮件 **推送到 (push)** Mail Archiver，而不是由 Mail Archiver 通过 IMAP 轮询邮箱。它是一个内置的 SMTP 监听器，负责接收消息、将信封收件人 (envelope recipients) 映射到存档账户，并通过与 IMAP 和 Microsoft Graph 同一条路径进行消息存档。

该监听器 **绝不会发送邮件**。它没有出站队列，也没有中继功能。没有匹配账户的消息以及无法解析的消息将以 `250` 被接收并丢弃，因此 BCC 副本永远不会退回给原始发送者或导致邮件循环。只有在发生临时数据库故障时才会返回 `451`，从而使上游服务器稍后重试。

SMTP ingest **默认是禁用的**。

## ⚙️ Configuration {#configuration}

将该部分添加到 `appsettings.json` 或在您的 compose 文件中设置环境变量。Endpoints 是一个列表；若要设置多个监听套接字，请重复 `Endpoints__N__...` 键。

```yaml
services:
  mailarchiver:
    environment:
      SmtpIngest__Enabled: "true"
      SmtpIngest__Endpoints__0__Address: "0.0.0.0"
      SmtpIngest__Endpoints__0__Port: "2525"
    ports:
      - "2525:2525"
```

| Setting | Default | Meaning |
|---------|---------|---------|
| `SmtpIngest__Enabled` | `false` | 启用监听器。 |
| `SmtpIngest__Endpoints__N__Address` | `127.0.0.1` | 绑定的接口。当 MTA 在另一个容器中运行时，请使用 `0.0.0.0`。 |
| `SmtpIngest__Endpoints__N__Port` | `2525` | 监听端口。 |
| `SmtpIngest__Endpoints__N__ImplicitTls` | `false` | 带有证书的 `false` 提供 **STARTTLS**；`true` 则期望从第一个字节开始就是 TLS (SMTPS)。 |
| `SmtpIngest__Endpoints__N__CertificatePath` | empty | PFX/PKCS#12 证书的路径。如果没有它，端口将使用明文传输。 |
| `SmtpIngest__Endpoints__N__CertificatePassword` | empty | PFX 文件的密码。 |
| `SmtpIngest__MaxMessageSizeMb` | `100` | 最大允许的消息大小。较大的消息将在 SMTP 事务期间被拒绝。 |
| `SmtpIngest__DefaultFolder` | `INBOX` | 归档邮件存储的文件夹名称。 |
| `SmtpIngest__AcceptUnknownRecipients` | `true` | `true`：使用 `250` 接受并丢弃未映射的收件人。`false`：在 RCPT 阶段使用 `550` 拒绝它。 |
| `SmtpIngest__RequireAuthentication` | `false` | 需要使用下方的凭据进行 AUTH。**每个 endpoint 都需要证书**，请参阅 [Authentication needs TLS](#authentication-needs-tls)。 |
| `SmtpIngest__Username` / `SmtpIngest__Password` | empty | 需要身份验证时接受的单个凭据。 |
| `SmtpIngest__DeliveryLogRetentionDays` | `30` | 每日数据库维护删除投递日志中行的时间。`0` 会永久保留它们。 |

对于 TLS，请将证书挂载到容器中并指向 `CertificatePath`，例如 `SmtpIngest__Endpoints__0__CertificatePath: /app/certs/smtp.pfx`。
证书在监听器启动时加载一次。

## 🧭 Admin Page {#admin-page}

管理员通过账户页面上的 **SMTP Ingest** 按钮 (`/SmtpIngest`) 进入此页面。
它显示：

- **Status**: 监听器是否正在运行、配置的端点，以及已接收、已存储、重复、未映射和失败投递的计数器，外加最后接收时间及最后一次监听器错误。
- **Recipient mappings**: 下文所述的规则。可以在此处添加、编辑、禁用或删除它们。
- **Recent deliveries**: 最近 100 笔交易，包含信封发送者 (envelope sender)、收件人、结果、目标账户和错误详情。

对于监听器本身，该页面是只读的；启用或禁用它需要更改配置并重启。

## 🗺️ 收件人映射 {#recipient-mappings}

映射规则将信封收件人映射到一个或多个存档账户。
模式不区分大小写，并以小写形式进行归一化存储。

| 类型 | 模式 | 功能 |
|------|---------|--------------|
| **Deliver to account** | 精确地址 (`alice@example.org`) 或 `@domain` | 归档到所选的现有账户。`@domain` 规则会将该域名的每个地址发送到同一个账户。 |
| **Auto-provision account** | 仅限 `@domain` | 为每个收件地址重用具有该电子邮件地址的账户，或创建一个账户 (`Provider = IMPORT`)，并可选择授予用户访问权限。只有信封收件人会触发创建；有关标头候选对象，请参见解析步骤 5。 |
| **Route by headers** | 精确地址 | 使用消息标头 (`To`, `Cc`, `Bcc`, `Delivered-To`, `X-Original-To`, `X-Envelope-To`, `Envelope-To`, `X-Rcpt-To`) 作为候选对象，再次解析每个候选对象，并为每个生成的账户归档一份副本。当没有候选对象解析时，可选的备用账户将接收该消息。 |

每个收件人的解析顺序：

1. 精确地址规则优先于 `@domain` 规则。
2. 已禁用的规则会被忽略。
3. 自动配置首先检查所有提供商中的 `lower("EmailAddress")`。重用现有的账户（例如相同地址的 IMAP 账户），绝不会创建重复项。查找和插入操作通过 PostgreSQL advisory lock 进行序列化，因此同时向新地址进行两次投递只会创建一个账户。
4. 解析到同一个账户的多个信封收件人会被去重；消息在该账户中仅归档一次。
5. 自动配置仅为信封收件人创建账户。通过 **Route by headers** 规则从消息标头中获取的候选对象是由发送者提供的，因此 **Auto-provision account** 规则在匹配账户已存在时进行投递，而不会为标头地址创建账户。

自动配置的账户没有 IMAP 凭据，被标记为 **Import Only**，并且会被调度器和手动同步操作跳过。其 `LastSync` 保持在 Unix epoch。如果规则具有 **Owner**，则用户通过 `UserMailAccount` 与账户关联；如果没有所有者，则只有管理员可以在用户管理中分配该账户之前看到新账户。

## 📬 Mailcow Journaling {#mailcow-journaling}

Mailcow 没有内置的归档推送功能，因此其归档功能是由两个自带功能组合而成的：一个 **BCC map** 将每条消息复制到专门的归档地址，以及一个 **transport map** 将该地址路由到监听器。归档域名不需要邮箱；它仅作为转发目标。下面的操作步骤匹配一个经过验证的测试设置：在没有 DNS 且没有 TLS 的裸 IP 上运行 mailcow，归档域名为 `archive.mailcow.local`。

### 目标场景 {#target-scenario}

mailcow 实例的每条消息（传入和传出）都会无缝地进入 Mail Archiver 中其各自专门的归档账户：

- 每个归档域名的邮箱都会获得自己的 BCC 规则（一个传入，一个传出）指向 `localpart@archive.mailcow.local`。
- 归档域名上的 Auto-provision 规则会将每个不同的归档地址转换为其自身的归档账户（`Provider = IMPORT`），因此归档内容与邮箱列表一一对应。
- 副本是盲目的，监听器永远不会发送邮件，因此不会产生退信，也不会启动邮件循环；归档器无法访问意味着队列重试，而不是丢失。
- 一条到达多个账户的消息会按每个账户存储一次，每个账户内的重复项将通过 Message-ID 进行识别。

### 前提条件 {#prerequisites}

- Mailcow 正在运行。
  即使在不存在 DNS 记录的情况下，`MAILCOW_HOSTNAME` 也必须是非数字的 FQDN：postfix 会拒绝数字 `myhostname` 且无法启动。
- Mail Archiver 带有 `SmtpIngest__Enabled: "true"`，监听器绑定到 `0.0.0.0` 并发布端口（例如 `2525:2525`）。下一个跳点（Next Hop）必须从 postfix 容器中可达：容器内的 `127.0.0.1` 是容器本身，因此请使用宿主机的 IP。

### 1. 将归档域名路由到监听器 {#1-route-the-journal-domain-to-the-listener}

Admin UI: System > Configuration > Routing > Transport Maps，每个 mailcow 安装对应一个条目：

- Destination: `archive.mailcow.local`（您选择的虚拟域名，不被任何邮箱使用）
- Next Hop: `[mail-archiver-host]:2525`（监听器的主机和端口，主机名需放在方括号内）

### 2. 将邮件复制到归档地址 {#2-copy-mail-to-the-journal-address}

Admin UI: Email > Configuration > Address Rewriting > BCC Maps。对于您想要归档的每个域名，最多设置一个传入规则和一个传出规则：

- Local Destination: mailcow 中的域名，例如 `your-domain.com`
- BCC Type: Recipient-dependent (incoming mail)
- BCC Destination: `journal@archive.mailcow.local`
- Active: enabled
- 第二个规则使用 BCC Type Sender-dependent 用于传出邮件

每个域名仅存在一个传入规则和一个传出规则；请修改现有规则而不是添加第二个。副本是盲目的，原始收件人看不到它们。

### 3. 每个邮箱一个归档账户（可选） {#3-one-archive-account-per-mailbox-optional}

单个归档地址会将所有归档邮件放入一个账户中。要将每个邮箱归档到其各自的账户，请为每个邮箱设置自己的 BCC 规则，将 Local Destination 设置为该邮箱地址，并将 BCC Destination 设置为 `localpart@archive.mailcow.local`。只有当该地址作为 mailcow 中的邮箱或别名存在时，以特定地址作为 Local Destination 的规则才会被接受。步骤 4 中的域名规则仍然有效。

### 4. 在归档器中映射归档域名 {#4-map-the-journal-domain-in-the-archiver}

在 SMTP Ingest 页面（从 accounts 页面链接）为 `@archive.mailcow.local` 创建一个 kind 为 **Auto-provision account** 的规则。每个不同的归档地址随后会为其配置自己的账户（`Provider = IMPORT`）。

### 5. 验证 {#5-verify}

向该域名的地址发送一封邮件，并从该地址发送一封邮件，然后检查 SMTP Ingest 页面上的投递日志以及自动配置账户的 accounts 页面。在 mailcow stack 内部：

```bash
printf 'From: test1@mailcow.test\nTo: test2@mailcow.test\nSubject: test\n\n' \
  | docker exec -i mailcowdockerized-postfix-mailcow-1 sendmail -t
```

SMTP Ingest 页面上的计数器是在内存中的，并在重启时重置；投递日志本身存储在数据库中，并在重启后保留。

### 注意事项 {#notes}

- 如果归档器无法访问，Postfix 会将 BCC 副本保留在队列中并进行重试；正常投递不会被阻塞。
- 监听器会对未映射或无法解析的副本回答 `250`，因此归档副本不会退回到原始发送者。
- 对于加密，请使用带有证书的 STARTTLS 端点，并为下一个跳点设置 `smtp_tls_security_level = encrypt`，或者将端口保留在防火墙之后。隐式 TLS 端点需要 wrapper 模式，且不被普通的 transport 条目所涵盖。

## 📦 存储内容 {#what-gets-stored}

- 每个目标账户都会收到其对应的 `ArchivedEmail` 行，具有相同的 Message-ID、配置的默认文件夹以及常规的重复处理机制。
  如果一条消息到达了两个账户，则会存储两次，每个账户一次。
- 重复检测是基于账户进行的。如果一个账户也通过 IMAP 进行同步，且存档副本已存在，则下一次 IMAP 同步会识别出 Message-ID 并跳过该消息。
- 当启用 **Original Message Storage** 时，精确的 SMTP `DATA` 字节将与 source `smtp` 一起存储，以便 `X-Raw-Message-Source: smtp` 识别它们。
  附件参与常规的附件去重。
- 投递日志为每个目标账户记录一行，此外还会记录未映射和失败的消息行。如果存储的电子邮件无法写入其原始数据，则会将其记录为 **Stored** 并附带详细文本。早于 `DeliveryLogRetentionDays` 的行将被数据库维护程序移除。

## 🔒 Security Notes {#security-notes}

- 将监听器绑定到 `127.0.0.1` 或内部接口。监听器不
  提供远程 IP 白名单，因此其周围的网络即是访问控制。
- 在应用程序前添加防火墙作为第二层防护：使用主机防火墙、容器
  网络策略或路径上的防火墙规则，将监听端口限制在 MTA 的地址或网络内，
  从而使其他主机无法访问。
- 当 MTA 通过不可信网络连接时，请使用证书（STARTTLS 或隐式 TLS）并启用
  `RequireAuthentication`。
  身份验证仅在 TLS 上有效，请参阅 [Authentication needs TLS](#authentication-needs-tls)。
- 监听器仅接收邮件。它从不建立出站连接，也从不
  发送通知、退信或投递状态报告。

### Authentication needs TLS {#authentication-needs-tls}

`RequireAuthentication` 仅在具有证书的端点上工作
(`CertificatePath`)。SMTP 库仅在 TLS 会话上提供 `AUTH`，绝不在
明文连接上提供。如果在没有证书的情况下设置 `RequireAuthentication`，则没有任何客户端可以进行身份验证，但每个 `MAIL FROM` 仍会因 `530 authentication required` 而被拒绝。
`530` 是永久性错误，因此上游 MTA 会将日志副本退回给其发送者。
应用程序在启动时不会针对这种组合发出警告。

要使用身份验证：

- 为**每个**端点设置 `SmtpIngest__Endpoints__N__CertificatePath`（以及 `CertificatePassword`）。`RequireAuthentication` 适用于所有端点，包括那些没有
  证书的端点。
- 将 `SmtpIngest__ImplicitTls` 设置为 `true` 以使用隐式 TLS，或者让 MTA 在端点上使用 STARTTLS。
- 配置 MTA 在此下一跳使用 STARTTLS 或隐式 TLS。保持为明文的连接无法进行身份验证并会被拒绝。

## 🛠️ 故障排除 {#troubleshooting}

- 当端口已被占用或无法加载证书时，状态卡会显示 **Not listening** 以及最后的错误信息。监听器每 30 秒重试一次；请修复配置并重启，或等待下一次尝试。
- 结果为 **Unmapped** 的消息已到达监听器，但没有匹配的规则。请添加映射，或禁用 `AcceptUnknownRecipients` 以在 RCPT 阶段拒绝未知收件人。
- 尽管凭据正确，但 MTA 对每条消息都报告 `530 authentication required`：这是因为端点没有证书，因此从未提供 `AUTH`。请参阅 [Authentication needs TLS](#authentication-needs-tls)。
- 详情为 *Archived, but the original message could not be stored* 的 **Stored** 行表示一封新邮件，其原始邮件无法写入（例如，因为磁盘已满）。邮件本身已被归档。
- **Failed** 行在详情列中包含异常消息。临时的数据库故障会向 MTA 返回 `451`，MTA 会将消息保留在队列中并进行重试。
