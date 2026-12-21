# 📬 SMTP Ingest {#smtp-ingest}

[← Back to Documentation Index](index.md)

## 📋 Overview {#overview}

SMTP ingestを使用すると、Mail ArchiverがIMAP経由でメールボックスをポーリングする代わりに、アップストリームのメールサーバー（Postfix、Mailcow、Exchangeなど）がSMTP経由でMail Archiverにメールを**プッシュ**できるようになります。これは、メッセージを受け取り、エンベロープの受信者をアーカイブアカウントにマッピングし、IMAPやMicrosoft Graphの同期と同じパスを通じてメッセージをアーカイブする、組み込みのSMTPリスナーです。

このリスナーは**メールを送信しません**。アウトバウンドキューやリレーは持ちません。一致するアカウントがないメッセージや解析できないメッセージは`250`で受け入れられた後に破棄されるため、BCCのコピーが元の送信者にバウンスバックしたり、メールループが発生したりすることはありません。一時的なデータベースの失敗の場合のみ`451`が返され、これによりアップストリームサーバーは後で再試行を行います。

SMTP ingestは**デフォルトで無効**になっています。

## ⚙️ Configuration {#configuration}

このセクションを `appsettings.json` に追加するか、compose ファイルで環境変数を設定してください。エンドポイントはリスト形式です。複数のリスニングソケットを作成する場合は、`Endpoints__N__...` キーを繰り返してください。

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

| 設定 | デフォルト | 意味 |
|---------|---------|---------|
| `SmtpIngest__Enabled` | `false` | リスナーを有効にします。 |
| `SmtpIngest__Endpoints__N__Address` | `127.0.0.1` | バインドするインターフェース。MTA が別のコンテナで実行されている場合は `0.0.0.0` を使用してください。 |
| `SmtpIngest__Endpoints__N__Port` | `2525` | リスニングポート。 |
| `SmtpIngest__Endpoints__N__ImplicitTls` | `false` | 証明書を伴う `false` は **STARTTLS** を提供します。`true` は最初のバイトから TLS を期待します (SMTPS)。 |
| `SmtpIngest__Endpoints__N__CertificatePath` | empty | PFX/PKCS#12 証明書へのパス。これがない場合、ポートはプレーンテキストになります。 |
| `SmtpIngest__Endpoints__N__CertificatePassword` | empty | PFX ファイルのパスワード。 |
| `SmtpIngest__MaxMessageSizeMb` | `100` | 受理可能な最大メッセージサイズ。これより大きいメッセージは SMTP トランザクション中に拒否されます。 |
| `SmtpIngest__DefaultFolder` | `INBOX` | アーカイブされたメールが保存されるフォルダ名。 |
| `SmtpIngest__AcceptUnknownRecipients` | `true` | `true`: マッピングされていない受信者を `250` で受け入れ、破棄します。`false`: RCPT で `550` を使用して拒否します。 |
| `SmtpIngest__RequireAuthentication` | `false` | 以下の資格情報による AUTH を要求します。**すべてのエンドポイントに証明書が必要です**。[Authentication needs TLS](#authentication-needs-tls) を参照してください。 |
| `SmtpIngest__Username` / `SmtpIngest__Password` | empty | 認証が必要な場合に受け入れられる単一の資格情報。 |
| `SmtpIngest__DeliveryLogRetentionDays` | `30` | 日次のデータベースメンテナンスによって配信ログの行が削除される経過日数。`0` は永久に保持します。 |

TLS の場合は、証明書をコンテナにマウントし、`CertificatePath` をそのパス（例：`SmtpIngest__Endpoints__0__CertificatePath: /app/certs/smtp.pfx`）に指定してください。
証明書はリスナーの開始時に一度だけ読み込まれます。

## 🧭 管理ページ {#admin-page}

管理者は、アカウントページ (`/SmtpIngest`) の **SMTP Ingest** ボタンからこのページにアクセスします。
このページには以下が表示されます：

- **Status**: リスナーが実行中であるか、設定されたエンドポイント、および受理、保存、重複、未マッピング、失敗した配信のカウンター、さらに最終受信時刻と最終的なリスナーエラー。
- **Recipient mappings**: 以下で説明するルール。ここでルールの追加、編集、無効化、または削除が可能です。
- **Recent deliveries**: エンベロープ送信者、受信者、結果、ターゲットアカウント、およびエラー詳細を含む直近100件のトランザクション。

このページはリスナー自体に関しては読み取り専用です。リスナーの有効化または無効化には、設定の変更と再起動が必要です。

## 🗺️ Recipient Mappings {#recipient-mappings}

マッピングルールは、エンベロープの受信者（envelope recipient）を1つ以上のアーカイブアカウントにマッピングします。
パターンはケースインセンシティブ（大文字小文字を区別しない）であり、正規化された小文字として保存されます。

| Kind | Pattern | What it does |
|------|---------|--------------|
| **Deliver to account** | exact address (`alice@example.org`) or `@domain` | 選択された既存のアカウントにアーカイブします。`@domain`ルールを使用すると、そのドメインのすべてのメールアドレスを同じアカウントに送信します。 |
| **Auto-provision account** | `@domain` only | 各受信者アドレスに対して、そのメールアドレスを持つアカウントを再利用するか、新しいアカウントを作成し（`Provider = IMPORT`）、オプションでユーザーにそのアクセス権を付与します。エンベロープの受信者のみが作成をトリガーします。ヘッダーの候補については、解決ステップ5を参照してください。 |
| **Route by headers** | exact address | メッセージヘッダー（`To`, `Cc`, `Bcc`, `Delivered-To`, `X-Original-To`, `X-Envelope-To`, `Envelope-To`, `X-Rcpt-To`）を候補として使用し、各候補を再度解決して、結果として得られたアカウントごとに1つのコピーをアーカイブします。候補が解決されない場合は、オプションのフォールバックアカウントがメッセージを受信します。 |

受信者ごとの解決順序：

1. 完全一致のアドレスルールは、`@domain`ルールよりも優先されます。
2. 無効化されたルールは無視されます。
3. 自動プロビジョニング（Auto-provisioning）は、まずすべてのプロバイダーにわたって`lower("EmailAddress")`を確認します。既存のアカウント（例えば、同じアドレスのIMAPアカウントなど）は再利用され、二重に作成されることはありません。検索と挿入はPostgreSQLのadvisory lockによってシリアル化されているため、新しいアドレスへの2つの同時配信によってアカウントが作成されることは1回のみです。
4. 同じアカウントに解決される複数のエンベロープ受信者は、重複が排除されます。メッセージはそのアカウントに1回だけアーカイブされます。
5. 自動プロビジョニングは、エンベロープの受信者に対してのみアカウントを作成します。**Route by headers**ルールによってメッセージヘッダーから取得された候補は送信者によって提供されるものであるため、**Auto-provision account**ルールは、一致するアカウントが既に存在する場合はそのアカウントに配信し、ヘッダーのアドレスに対してアカウントを新規作成することはありません。


自動プロビジョニングされたアカウントにはIMAPの認証情報がなく、**Import Only**としてマークされ、スケジューラや手動の同期アクションからはスキップされます。それらの`LastSync`はUnixエポックのままとなります。ルールに**Owner**が設定されている場合、そのユーザーは`UserMailAccount`を介してアカウントにリンクされます。オーナーがいない場合、ユーザー管理で割り当てられるまで、管理者のみが新しいアカウントを確認できます。

## 📬 Mailcow Journaling {#mailcow-journaling}

Mailcowには組み込みのアーカイブプッシュ機能がないため、ジャーナリングは2つの独自機能から構築されます。**BCC map**がすべてのメッセージを専用のジャーナルアドレスにコピーし、**transport map**がそのアドレスをリスナーにルーティングします。ジャーナルドメインにメールボックスは必要ありません。転送先として機能するだけです。以下の手順は、検証済みのテストセットアップに基づいています：DNSなし、TLSなしのベアIP上のmailcow、ジャーナルドメインは`archive.mailcow.local`。

### Target scenario {#target-scenario}

mailcowインスタンスのすべてのメッセージ（受信および送信）は、欠落することなくMail Archiver内の専用アーカイブアカウントに格納されます：

- ジャーナリング対象ドメインの各メールボックスには、個別のBCCルール（受信用1つ、送信用1つ）が設定され、`localpart@archive.mailcow.local`へ送られます。
- ジャーナルドメインのAuto-provisionルールにより、個別のジャーナルアドレスがそれぞれ独自のアーカイブアカウント（`Provider = IMPORT`）としてプロビジョニングされるため、アーカイブはメールボックスリストと1対1でミラーリングされます。
- コピーはブラインド（不可視）であり、リスナーがメールを送信することはないため、コピーのバウンスやメールループは発生しません。アーカイバに到達できない場合は、消失ではなくキューの再試行となります。
- 複数のアカウントに届くメッセージは、アカウントごとに1回ずつ保存され、同一アカウント内の重複はMessage-IDによって認識されます。

### Prerequisites {#prerequisites}

- Mailcowが実行されていること。
  DNSレコードが存在しない場合でも、`MAILCOW_HOSTNAME`は数値ではないFQDNである必要があります。postfixは数値の`myhostname`を拒否し、起動しません。
- `SmtpIngest__Enabled: "true"`を備えたMail Archiver、`0.0.0.0`にバインドされたリスナー、および公開されたポート（例：`2525:2525`）。次のホップはpostfixコンテナから到達可能である必要があります：コンテナ内の`127.0.0.1`はコンテナ自身を指すため、ホストのIPを使用してください。

### 1. Route the journal domain to the listener {#1-route-the-journal-domain-to-the-listener}

Admin UI: System > Configuration > Routing > Transport Maps、mailcowのインストールごとに1つのエントリを作成します：

- Destination: `archive.mailcow.local`（任意のダミードメイン。どのメールボックスでも使用されていないもの）
- Next Hop: `[mail-archiver-host]:2525`（リスナーのホストとポート、ホストは角括弧で囲む）

### 2. Copy mail to the journal address {#2-copy-mail-to-the-journal-address}

Admin UI: Email > Configuration > Address Rewriting > BCC Maps。ジャーナリングしたいドメインごとに、最大1つの受信ルールと1つの送信ルールを設定します：

- Local Destination: mailcow内のドメイン、例：`your-domain.com`
- BCC Type: Recipient-dependent (incoming mail)
- BCC Destination: `journal@archive.mailcow.local`
- Active: enabled
- 送信メール用に、BCC TypeをSender-dependentに設定した2つ目のルールを作成

ドメインごとに存在するルールは受信用1つと送信用1つのみです。2つ目を追加するのではなく、既存のルールを調整してください。コピーはブラインドであるため、元の受信者がそれを見ることはありません。

### 3. One archive account per mailbox (optional) {#3-one-archive-account-per-mailbox-optional}

単一のジャーナルアドレスを使用すると、すべてのジャーナルメールが1つのアカウントに集約されます。すべてのメールボックスを個々のアカウントにジャーナリングするには、各メールボックスに独自のBCCルールを設定し、Local Destinationをメールボックスのアドレスに、BCC Destinationを`localpart@archive.mailcow.local`に設定します。Local Destinationに特定のドレスを指定するルールは、そのアドレスがmailcow内でメールボックスまたはエイリアスとして存在する場合のみ受け入れられます。ステップ4のドメインルールはそのまま維持されます。

### 4. Map the journal domain in the archiver {#4-map-the-journal-domain-in-the-archiver}

SMTP Ingestページ（アカウントページからリンクされています）で、`@archive.mailcow.local`に対してkindを**Auto-provision account**としてルールを作成します。これにより、個別のジャーナルアドレスがそれぞれ独自のアカウント（`Provider = IMPORT`）をプロビジョニングします。

### 5. Verify {#5-verify}

ドメインのアドレスにメールを送信し、そのドメインからメールを送信した後、SMTP Ingestページの配信ログと、自動プロビジョニングされたアカウントのアカウントページを確認してください。mailcowスタック内から：

```bash
printf 'From: test1@mailcow.test\nTo: test2@mailcow.test\nSubject: test\n\n' \
  | docker exec -i mailcowdockerized-postfix-mailcow-1 sendmail -t
```

SMTP Ingestページのカウンターはインメモリであり、再起動時にリセットされます。配信ログ自体はデータベースに保存されるため、再起動後も保持されます。

### Notes {#notes}

- アーカイバに到達できない場合、PostfixはBCCコピーをキューに保持して再試行します。通常の配信はブロックされません。
- リスナーは、マッピングされていない、または解析不能なコピーに対して`250`を返すため、ジャーナルコピーが元の送信者にバウンスすることはありません。
- 暗号化を使用する場合は、証明書を備えたSTARTTLSエンドポイントを使用し、次のホップに`smtp_tls_security_level = encrypt`を設定するか、ポートをファイアウォールの背後に保持してください。暗黙のTLSエンドポイントにはwrapper modeが必要であり、通常のtransportエントリではカバーされません。

## 📦 保存される内容 {#what-gets-stored}

- 各ターゲットアカウントには、同じ Message-ID、設定されたデフォルトフォルダ、および通常の重複処理を備えた独自の `ArchivedEmail` 行が割り当てられます。2つのアカウントに到達したメッセージは、アカウントごとに1回ずつ、計2回保存されます。
- 重複検知はアカウントごとに行われます。アカウントが IMAP を介して同期されている場合、アーカイブコピーが既に存在すれば、次回の IMAP 同期時に Message-ID が認識され、そのメッセージはスキップされます。
- **Original Message Storage** が有効な場合、正確な SMTP `DATA` バイトがソース `smtp` と共に保存されるため、`X-Raw-Message-Source: smtp` がそれらを識別できます。添付ファイルは、通常の添付ファイルの重複排除の対象となります。
- デリバリログには、ターゲットアカウントごとに1行、およびマッピングされなかったメッセージや失敗したメッセージの行が記録されます。元のメッセージを書き込めなかった保存済みメールは、詳細テキストとともに **Stored** としてログに記録されます。`DeliveryLogRetentionDays` より古い行は、データベースのメンテナンスによって削除されます。

## 🔒 Security Notes {#security-notes}

- リスナーを `127.0.0.1` または内部インターフェースにバインドしてください。リスナーは
  リモートの IP allowlist を公開しないため、周囲のネットワークがアクセス制御となります。
- 第2のレイヤーとしてアプリケーションの前面にファイアウォールを追加してください。
  ホストファイアウォール、コンテナネットワークポリシー、または経路上のファイアウォールルールを使用して、
  リスニングポートを MTA のアドレスまたはネットワークに制限し、他のホストが到達できないようにします。
- MTA が信頼できないネットワーク経由で接続する場合は、証明書（STARTTLS または implicit TLS）を使用し、
  `RequireAuthentication` を有効にしてください。
  認証は TLS 上でのみ機能します。詳細は [Authentication needs TLS](#authentication-needs-tls) を参照してください。
- リスナーはメールを受信するのみです。アウトバウンド接続を開いたり、通知、バウンス、
  または配信ステータスレポートを送信したりすることはありません。

### Authentication needs TLS {#authentication-needs-tls}

`RequireAuthentication` は、証明書（`CertificatePath`）を持つエンドポイントでのみ機能します。
SMTP ライブラリは、TLS セッションに対してのみ `AUTH` を提供し、プレーンテキストの接続では
決して提供しません。証明書なしで `RequireAuthentication` を設定すると、クライアントは認証できませんが、
すべての `MAIL FROM` は依然として `530 authentication required` で拒否されます。
`530` は永続的なエラーであるため、アップストリームの MTA はジャーナルのコピーを送信者にバウンスします。
アプリケーションは、起動時にこの組み合わせに関する警告を表示しません。

認証を使用するには：

- **すべての** エンドポイントに対して `SmtpIngest__Endpoints__N__CertificatePath`（および `CertificatePassword`）を設定してください。
  `RequireAuthentication` は、証明書のないエンドポイントを含むすべてのエンドポイントに適用されます。
- implicit TLS の場合は `SmtpIngest__ImplicitTls` を `true` に設定するか、MTA がエンドポイントで STARTTLS を
  使用するようにしてください。
- このネクストホップに対して STARTTLS または implicit TLS を使用するように MTA を設定してください。
  プレーンテキストのままの接続は認証できず、拒否されます。

## 🛠️ Troubleshooting {#troubleshooting}

- ステータスカードに **Not listening** と最後に発生したエラーが表示されている場合、ポートが既に使用されているか、証明書をロードできない状態です。リスナーは30秒ごとにリトライします。設定を修正して再起動するか、次の試行を待ってください。
- 結果が **Unmapped** であるメッセージがリスナーに到達しましたが、一致するルールがありませんでした。マッピングを追加するか、`AcceptUnknownRecipients` を無効にして RCPT 時に不明な受信者を拒否するようにしてください。
- 認証情報が正しいにもかかわらず、MTA がすべてのメッセージに対して `530 authentication required` を報告する場合、エンドポイントに証明書がないため、`AUTH` が提供されていません。[Authentication needs TLS](#authentication-needs-tls) を参照してください。
- 詳細に *Archived, but the original message could not be stored* と表示されている **Stored** 行は、ディスクがいっぱいであるなどの理由で、元のメッセージを書き込めなかった新しいメールです。メール自体はアーカイブされています。
- **Failed** 行の detail 列には例外メッセージが含まれています。一時的なデータベースの失敗が発生すると、MTA に `451` が返され、MTA はメッセージをキューに保持してリトライします。
