# MCP サーバー (Model Context Protocol) {#mcp-server-model-context-protocol}

Mail Archiver は、アーカイブされたメールを Streamable HTTP トランスポートを介して AI エージェントに公開する、オプションの **MCP (Model Context Protocol) サーバー**を提供しています。これは、[REST API](API.md) をミラーリングしています。つまり、データ、ユーザーごとの権限モデル、アクセスログが同一であり、REST エンドポイントの代わりに MCP ツールとしてパッケージ化されているため、LLM エージェントがそれらを直接発見して呼び出すことができます。

目的は、**メールボックスの認証情報を公開したり、メールプロバイダーと通信したりすることなく**、AI エージェントにアーカイブされたメールを操作させることです。スコープ設定されたユーザーごとの API キーは、「アーカイブを使用する」ための機能であり、「メールボックスそのものになる」ための認証情報ではありません。これは所有者のメールボックス権限のみを継承し、基盤となるメールアカウントに触れることなく即座に無効化でき、すべての呼び出しがアクセスログに記録されます。

> ⚠️ **MCP サーバーはデフォルトで無効になっています。** 設定で明示的に有効にする必要があります（[MCP サーバーの有効化](#enabling-the-mcp-server)を参照）。無効な場合、`/mcp` エンドポイントは `404 Not Found` を返します。

MCP サーバーは、アーカイブに対して**設計上読み取り専用**です。アカウントの一覧表示、フォルダの一覧表示、メッセージの検索、メッセージの読み取り、および添付ファイルのダウンロードを行うためのツールを公開します。アーカイブされたデータを生成、変更、または削除することはありません。唯一の例外は、`Mcp:AllowDraftCreation` によって制御される（デフォルトはオフ）オプションの書き込みツール `create_draft` で、これはライブメールボックスの drafts フォルダに新しい下書きを保存するもので、メッセージを送信することはありません。

## AIエージェントがMail Archiver MCPでできること {#what-an-ai-agent-can-do-with-the-mail-archiver-mcp}

1つのスコープ付きAPIキーがあれば、エージェントはメールボックスのパスワードやIMAP、Graphへのアクセス、カスタム統合コードを必要とせず、発見可能なツールセットとしてアーカイブ全体を取得できます。典型的なジョブのエンドツーエンドの例は以下の通りです：

| ジョブ | エージェントのワークフロー |
| --- | --- |
| あらゆる検索 | `list_accounts`を実行した後、全文、日付範囲、アカウント、フォルダ、または方向によって`search_emails`を行い、次に全文取得のために`get_email`を実行します。 |
| メールの内容に関する質問への回答 | 検索、ヒットした内容の読み取り、およびアーカイブされたテキストとHTMLボディからの要約を行い、送信者、受信者、日付を付加します。 |
| 請求書とリマインダーの追跡 | 請求書、リマインダー、支払い通知をスキャンし、支払期日と金額を抽出し、カレンダーやタスクシステムに渡します。 |
| アポイントメントの追跡 | アポイントメントの確認メールをスキャンし、日付と時刻を抽出し、リマインダー付きのカレンダーエントリを作成します。 |
| 添付ファイルの操作 | `get_email`で添付ファイルのメタデータをリスト化し、`get_attachment`でバイト列をbase64として返し、例えばPDFの請求書やカレンダーの招待状を読み取ります。 |
| フォレンジックと信頼性チェック | `get_email_eml`でアーカイブされたフィールドからメッセージを再構築し、`get_email_raw`で受信時と全く同じ元のデータを返し、DKIM、SPF、ARCチェックが実際に検証できるようにします。 |
| 返信の下書き作成 | `list_folders`で下書きフォルダを特定し、`get_email`で原文を取得した後、`create_draft`でスレッド形式の返信下書きをライブメールボックスに保存し、人間が確認して送信できるようにします。自動的に送信されることはありません。 |
| エージェントの操作を監査 | すべての呼び出しは所有ユーザー名とともにアクセスログに記録され、RESTおよびWeb-UIのアクティビティの隣にあるLogsページに表示されます。 |

要約すると、アーカイブは唯一の真実のソース（Single Source of Truth）として維持され、エージェントはメールボックスを開く代わりにツールを通じてアーカイブを読み取り、エージェントが書き込める唯一のものは、人間が送信する必要がある下書きのみです。

## 目次 {#table-of-contents}

- [Mail Archiver MCP で AI エージェントができること](#what-an-ai-agent-can-do-with-the-mail-archiver-mcp)
- [MCP サーバーの有効化](#enabling-the-mcp-server)
- [認証](#authentication)
- [トランスポートとエンドポイント](#transport-and-endpoint)
- [ツール](#tools)
  - [list_accounts](#list_accounts)
  - [list_folders](#list_folders)
  - [search_emails](#search_emails)
  - [get_email](#get_email)
  - [get_attachment](#get_attachment)
  - [get_email_eml](#get_email_eml)
  - [get_email_raw](#get_email_raw)
  - [create_draft](#create_draft)
- [レート制限](#rate-limiting)
- [アクセスログ](#access-logging)
- [エージェントの接続](#connecting-an-agent)
- [インターネット公開時のセキュリティガイダンス](#security-guidance-for-internet-exposure)

## MCP サーバーを有効にする {#enabling-the-mcp-server}

MCP サーバーは、`appsettings.json` の `Mcp` セクション（または `Mcp__Enabled=true` などの同等の環境変数）で設定されます。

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

| 設定 | デフォルト | 説明 |
| --- | --- | --- |
| `Enabled` | `false` | マスタースイッチ。`false` のとき、`/mcp` エンドポイントは `404` を返します。 |
| `AllowAttachmentDownloads` | `true` | `false` のとき、`get_attachment` は添付ファイルのバイトの代わりにエラーを返します。添付ファイルに関するメタデータは引き続き `get_email` によって返されます。 |
| `DefaultPageSize` | `20` | 呼び出し側が `pageSize` を省略した場合に `search_emails` が使用するページサイズ。 |
| `MaxResults` | `100` | `search_emails` ページサイズの最大値。これより大きな値は制限されます。 |
| `MaxAttachmentBytes` | `10000000` | `get_attachment` が base64 としてインラインで返す添付ファイルの最大サイズ（バイト単位）。これより大きな添付ファイルは拒否されます。 |
| `AllowMessageDownloads` | `true` | `false` のとき、`get_email_eml` と `get_email_raw` はメッセージの代わりにエラーを返します。完全なメッセージには添付ファイルが含まれるため、このスイッチと `AllowAttachmentDownloads` の**両方**が `true` である必要があります。どちらか一方をオフにすると、両方のツールが無効になります。 |
| `MaxMessageBytes` | `10000000` | `get_email_eml` と `get_email_raw` がインラインで返すメッセージの最大サイズ（バイト単位）。これより大きなメッセージは拒否されます。 |
| `AllowDraftCreation` | `false` | 書き込みツール `create_draft` のマスタースイッチ。デフォルトはオフ：下書きはアーカイブではなく、ライブメールボックスに保存されます。 |
| `MaxDraftBytes` | `10000000` | `create_draft` が受け付ける本文の最大値。これより大きな本文は拒否されます。 |
| `RateLimitPerMinute` | `120` | API キーごとの 1 分間あたりの固定ウィンドウのリクエスト予算（[Rate limiting](#rate-limiting) を参照）。 |

## 認証 {#authentication}

MCP サーバーは、**REST API と同じユーザーごとの API キー**を使用して認証を行い、ベアラートークンとして送信されます。

```
Authorization: Bearer ma_<43 url-safe base64 characters>
```


API キーは、Web UI の **API Keys** で作成および管理されます。キーは、その所有者であるユーザーの権限を正確に継承します（管理者はすべてのカウントを表示でき、制限されたユーザーは割り当てられたアカウントのみを表示できます）。キーは、基礎となるメールアカウントとは独立して失効または期限切れにすることができます。キーのライフサイクルと権限モデルの詳細については、[REST API authentication section](API.md#authentication) を参照してください。MCP キーは、別の資格情報ストアではありません。

MCP サーバーが無効である場合、または無効なベアラートークンが提示された場合、エンドポイントはそれぞれ `404` または `401` を返します（ログインページにリダイレクトされることはありません）。

## 転送とエンドポイント {#transport-and-endpoint}

MCP serverは **Streamable HTTP** 転送を使用し、以下にマウントされます：

```
POST /mcp
```

これは **stateless** モード（1つのHTTPリクエストにつき1つのJSON-RPCリクエスト）で動作します。これは、samplingやelicitationのようなサーバーからクライアントへのリクエストを必要としないサーバーに推奨されるモードです。ツールは標準的なMCP `tools/list` リクエストを介して検出され、`tools/call` を介して呼び出されます。

## ツール {#tools}

### list_accounts {#list_accounts}

現在のAPIキーがアクセスを許可されているメールアカウントを一覧表示します。`id`、`name`、`emailAddress`、`provider`、`isEnabled`、および `lastSync` を返します。

**Parameters:** なし。

**Result:** アカウントオブジェクトの配列。返された `id` を `list_folders` および `search_emails` と併用してください。

### list_folders {#list_folders}

単一のメールアカウントのフォルダツリーを、フォルダごとのメール件数とともにリスト表示します。

**パラメータ:**

| Name | Type | Required | Description |
| --- | --- | --- | --- |
| `accountId` | integer | yes | メールアカウントの ID (`list_accounts` より取得)。 |

**結果:** フォルダオブジェクトの配列。各オブジェクトは `name`、`fullPath`、`totalCount`、`level`、および再帰的な `children` を持ちます。アカウントが存在しない場合、またはそのキーに権限がない場合は、空のリストを返します。

### search_emails {#search_emails}

全文検索クエリ、日付範囲、アカウント、フォルダ、および方向によってアーカイブされたメールを検索します。

**パラメータ:**

| 名前 | 型 | 必須 | 説明 |
| --- | --- | --- | --- |
| `q` | string | no | 全文検索クエリ (subject, body, from/to)。 |
| `from` | string (ISO-8601) | no | 送信日時が指定したUTC日時以降であることのフィルタ。 |
| `to` | string (ISO-8601) | no | 送信日時が指定したUTC日時以前であることのフィルタ。 |
| `accountId` | integer | no | 単一のメールアカウント id に制限します。 |
| `folder` | string | no | 単一のフォルダのフルパス (例: `INBOX`) に制限します。 |
| `direction` | string | no | `incoming` または `outgoing`。 |
| `page` | integer | no | 1から始まるページ番号 (デフォルト `1`)。 |
| `pageSize` | integer | no | ページサイズ; `[1, MaxResults]` に制限されます。`0` は `DefaultPageSize` を使用します。 |
| `sortBy` | string | no | `sentdate` (デフォルト), `receiveddate`, `subject`, `from`, `to`。 |
| `sortOrder` | string | no | `asc` または `desc` (デフォルト `desc`)。 |

**結果:** `items` (メールサマリーの配列), `page`, `pageSize`, `totalItems`, `totalPages` を含むページネーションされたオブジェクト。各サマリーには `id`, `accountId`, `subject`, `from`, `to`, `sentDate`, `isOutgoing`, `hasAttachments` および `folderName` が含まれます。本文の全文と添付ファイルリストを取得するには、返された `id` を `get_email` に渡してください。

### get_email {#get_email}

アーカイブされた単一のメールの全コンテンツを取得します。

**パラメータ:**

| Name | Type | Required | Description |
| --- | --- | --- | --- |
| `id` | integer | yes | アーカイブされたメールの ID (`search_emails` から取得)。 |

**結果:** すべてのサマリーフィールドに加えて、`cc`、`bcc`、`receivedDate`、`messageId`、`textBody`、`htmlBody`、`attachments` (`{ id, fileName, contentType, size }` の配列)、および `hasRawMessage` (`get_email_raw` がオリジナルを返せるかどうか) を含む単一のメールオブジェクト。メールが存在しない場合、またはキーがそのアカウントに対して許可されていない場合は `null` を返します。

### get_attachment {#get_attachment}

単一のメール添付ファイルをbase64 blobとしてダウンロードします。

**パラメーター:**

| 名前 | 型 | 必須 | 説明 |
| --- | --- | --- | --- |
| `id` | integer | yes | 添付ファイルが属するアーカイブ済みメールのID。 |
| `attachmentId` | integer | yes | 添付ファイルのID (`get_email`の`attachments`から取得)。 |

**結果:** `id`、`emailId`、`fileName`、`contentType`、`size`、および `base64Data` (base64エンコードされた生の添付ファイルバイト) を含むオブジェクト。このツールは、`Mcp:AllowAttachmentDownloads=false`の場合、添付ファイルが `Mcp:MaxAttachmentBytes` を超える場合、またはキーがメールアカウントに対して権限がない場合にエラーを返します。

### get_email_eml {#get_email_eml}

アーカイブされたフィールド（保存されたヘッダー（`Received`, `Authentication-Results`, `X-Spam-*`, …）、本文、および添付ファイル）から再構築された、完全な RFC 5322 メッセージ（`.eml`）としてメールを返します。すべてのアーカイブされたメールに対して機能しますが、結果は受信時とバイト単位で同一ではないため、DKIM 署名の検証には使用できません。その場合は [`get_email_raw`](#get_email_raw) を使用してください。`GET /api/v1/emails/{id}/eml` をミラーリングします。

**パラメータ:**

| 名前 | 型 | 必須 | 説明 |
| --- | --- | --- | --- |
| `id` | integer | yes | アーカイブされたメール ID（`search_emails` から取得）。 |

**結果:** `emailId`, `kind` (`eml`), `source` (`null`), `sha256`, `size`, `encoding`, および `content` を持つオブジェクト。`encoding` が `utf-8` の場合、`content` はメッセージのテキストであり、`encoding` が `base64` の場合はメッセージは base64 エンコードされます（有効な UTF-8 ではないメッセージの場合、バイトは変更されません）。メッセージが `Mcp:MaxMessageBytes` を超える場合、またはキーがメールのアカウントに対して承認されていない場合、このツールは `Mcp:AllowMessageDownloads=false` のエラーを返します。

### get_email_raw {#get_email_raw}

スパム分析、DKIM/SPF/ARCチェック、またはフォレンジックのために、受信した通りのオリジナルのメッセージを返します。アーカイブ時にオリジナルが保存されている場合にのみ利用可能です（`RawMessages:Enabled`、[Original Message Storage Settings](Setup.md#-original-message-storage-settings)を参照）。`get_email`はこれを`hasRawMessage`として報告します。`GET /api/v1/emails/{id}/raw`をミラーリングします。

**Parameters:**

| Name | Type | Required | Description |
| --- | --- | --- | --- |
| `id` | integer | yes | アーカイブされたメールID（`search_emails`から取得）。 |

**Result:** `kind` `raw` を伴う `get_email_eml` と同じオブジェクトで、`source` はオリジナルがキャプチャされた方法（`imap`、`graph`、`eml-file` — 完全なコピー — または、パーサーによって行末がCRLFに正規化されて書き換えられた `serialized`）に設定され、`sha256` はアーカイブ時に記録されたチェックサムです。`get_email_eml` と同じエラーを返し、メールのオリジナルが保存されていない場合はエラーを返します。

バイトは、アーカイブ時の `RawMessages:Storage` に応じて、データベースまたはファイルのうち保存されている場所から読み取られます（[Storage backend](RawMessages.md#storage-backend)を参照）。`RawMessages:FileSystem:VerifyChecksumOnRead`（デフォルトは `true`）では、ファイルは返される前に再ハッシュ化されます。コンテンツが記録されたチェックサムと一致しなくなったメッセージは、返されるのではなくエラーとして拒否されます。

### create_draft {#create_draft}

ライブメールボックスの drafts フォルダに下書きメッセージを作成します。これは唯一の書き込みツールです。メールを送信することはありません。下書きは、人間が確認、編集、送信するためにメールボックス内で待機します。

アーカイブされたメールに返信するエージェントのワークフロー：

1. `list_accounts` を呼び出してアカウントを特定します。
2. そのアカウントに対して `list_folders` を呼び出し、drafts とマークされたフォルダを選択します（既知の drafts フォルダ、IMAP special-use `\Drafts`、または `Drafts` / `Entwürfe` のような名前のフォルダ）。`INBOX` や送信済みフォルダは決して選択しないでください。
3. 元のメールに対して `get_email` を呼び出します。
4. 返信内容を作成し、選択した drafts フォルダを指定して `create_draft` を呼び出します。

サーバーは、提案されたフォルダをライブのフォルダリストと照合して再検証し、下書きではないフォルダの場合は候補リストとともに拒否します。`originalEmailId` を使用すると、件名はデフォルトで `Re: <original subject>` となり、`In-Reply-To` / `References` は元のメールを指します。下書きには IMAP 上で draft フラグ（`MessageFlags.Draft` を伴う `AppendAsync`）が付与され、Microsoft Graph では `IsDraft=true` で作成されます。drafts フォルダは自動的には作成されません。存在しない場合は、候補リストとともにエラーが返されます。このように作成された下書きは、フォルダが除外されていない限り、次回の同期時にアーカイブに同期される可能性があります。

**Parameters:**

| Name | Type | Required | Description |
| --- | --- | --- | --- |
| `accountId` | integer | yes | `list_accounts` から取得したメールアカウント ID。 |
| `draftFolder` | string | yes | `list_folders` によって返される drafts フォルダのフルパス。 |
| `to` | string | yes | 受信者アドレス（カンマ区切り）。 |
| `cc` | string | no | CC 受信者アドレス（カンマ区切り）。 |
| `subject` | string | no | `originalEmailId` が指定された場合、デフォルトは `Re: <original subject>`。 |
| `body` | string | yes | 下書き本文、最大 `Mcp:MaxDraftBytes` まで。 |
| `bodyIsHtml` | boolean | no | `body` が HTML の場合の `true`、デフォルトは `false`。 |
| `originalEmailId` | integer | no | 返信対象となる `get_email` からのアーカイブ済みメール ID。 |

**Result:** `{ success, provider, accountId, draftFolder, messageId, error, candidates }`。
提案されたフォルダが拒否された場合、または見つからなかった場合、`candidates` に検出された drafts フォルダがリストされます。成功した場合は、**Logs** ページに `DraftCreated` としてログが記録されます。`Mcp:AllowDraftCreation`（デフォルト `false`）によって制限されています。アカウントアクセスは、読み取りツールと同様のユーザーごとのスコープリングに従います。IMPORT アカウントおよび添付ファイルはサポートされていません。

## Rate limiting {#rate-limiting}

MCP server は、独自の固定ウィンドウ方式のレート制限ポリシー (`"Mcp"`) を備えています。これは、非機密の API-key プレフィックス（`ma_...` トークンの最初の 11 文字）によってパーティション化されており、ベアラートークンが存在しない場合はクライアント IP にフォールバックします。バジェットは `Mcp:RateLimitPerMinute` を介して設定されます（デフォルトは 1 分あたり `120`）。制限を超えると、エンドポイントは `Retry-After` ヘッダーとともに `429 Too Many Requests` を返します。これは REST API のレート制限ポリシーとは独立しています。

## アクセスログ {#access-logging}

すべてのツール呼び出しは、REST APIと同じ`IAccessLogService`を通じてログに記録されます。これには、所有者のユーザー名と一致するアクセスタイプ（`Search`、`Open`、`Download`）が含まれます。したがって、MCPのアクティビティは**Logs**ページ上でREST APIやWeb-UIのアクティビティと並んで表示され、単一の監査証跡として確認できます。

## エージェントへの接続 {#connecting-an-agent}

MCP サーバーは標準の MCP Streamable HTTP トランスポートを使用しているため、HTTP をサポートするあらゆる MCP クライアントが接続可能です。URL はアプリケーションのベース URL に `/mcp` を加えたもの（例：`http://localhost:5179/mcp`）であり、API キーは `Authorization: Bearer ma_...` ヘッダーを介して提供されます。

標準的な MCP クライアント JSON を介して設定されたエージェントの場合、エントリは以下のようになります：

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

## インターネット公開に関するセキュリティガイダンス {#security-guidance-for-internet-exposure}

MCPサーバーは、デフォルト設定および以下の要件に従ったハードニング（堅牢化）を行うことで、アカウントに対して明示的に発行された有効なユーザーごとのAPIキーがない限り、アーカイブされたメールがシステム外に流出しないように設計されています。以下の項目は、**`/mcp`をインターネットに公開する前に必ず読んでください**。

### 必須事項（悪用・データ漏洩の防止） {#mandatory-block-exploitation-data-exfiltration}

1. **HTTPSのみを使用すること。** TLSはエッジ（リバースプロキシ）で終端させてください。プレーンなHTTP経上でベアラAPIキーを使用すると、スニッフィングによる盗聴や再利用の対象となります。
2. **実際に使用しない限り `Mcp:Enabled=false` を無効にすること。** 無効化されている場合、`/mcp` は `404` を返し、どのコードパスも到達不能になります。これは、AIエージェントへのアクセスを必要としないデプロイメントにおける安全なデフォルト状態です。
3. **エンドポイントにはレート制限が適用されます。** `"Mcp"` ポリシー（`Mcp:RateLimitPerMinute`、デフォルトは `120`）は、マッピングされた `/mcp` エンドポイントに適用されます。これは、非公開のAPIキーのプレフィックス（`ma_...` トークンの最初の11文字）または、ベアラートークンが存在しない場合はクライアントIPによってパーティション化されます。インターネットに公開する場合は、**`RateLimitPerMinute` を下げてください**（例：`30`–`60`）。MCPツール呼び出しはREST呼び出しよりも負荷が高いため、信頼できないクライアントがアクセスできる場合に高い予算（バジェット）のままにしておくべきではありません。
4. **リバースプロキシの `X-Forwarded-For` は慎重に信頼する必要があります。** レートリミッターは `RemoteIpAddress` にフォールバックしますが、プロキシ経由の場合、`UseForwardedHeaders` に実際のクライアントIPが渡されていない限り、プロキシのIPになります。プロキシが `X-Forwarded-For` を正しく設定していること、およびあなたのプロキシのみがそれを設定できることを確認してください。そうしないと、攻撃者がレート制限のパーティションを偽装できてしまいます。
5. **CDNキャッシュの背後に `/mcp` を配置しないでください。** MCPレスポンスはリクエストごとのJSON-RPCであり、決してキャッシュしてはいけません。キャッシュすると、プロトコルが壊れるだけでなく、あるユーザーの結果が別のユーザーに漏洩する原因となります。エッジ（`Cache-Control: no-store`）で `/mcp` をキャッシュ不可としてマークしてください。

### APIキーの衛生管理（不正アクセスの防止） {#api-key-hygiene-block-unauthorized-access}

6. **MCPエージェント用に専用の短寿命キーを発行すること。** 単一の `ma_...` キーは `/api` と `/mcp` の両方に有効ですが、現時点ではプロトコルごとのスコープはありません。したがって、以下に従ってください：
   - **エージェントごとに個別のキーを作成してください**（レポート用スクリプトのキーを外部LLMエージェントに再利用しないでください）。
   - 常に短い `ExpiresAt` を設定し、ローテーションしてください。エージェントが廃止された場合は、直ちに失効させてください。
   - **制限付き（非管理者）ユーザー**が所有するキーを優先してください。そのユーザーに割り当てられたアカウントは、エージェントが必要なものだけに限定してください。管理者キーは*すべての*メールアカウントへの可視性を付与しますが、制限付きキーは影響範囲（ブラスト半径）を限定します。
7. **APIキーをパスワードと同様に扱ってください。** これはベアラ資格情報です。クライアント側のコードに埋め込んだり、ログに記録したり、リポジトリにコミットしたりしないでください。MCPクライアントのシークレットストアに保存し、漏洩の疑いがある場合はローテーションしてください。
8. **ログページでの監査。** すべてのツール呼び出しは、所有ユーザーの下で `AccessLogs`（`Search`、`Open`、`Download`）に記録されます。予期しないパターン（ボリュームの急増、オフタイムの読み取り、大量ダウンロード）がないか、定期的にMCPアクティビティを確認してください。

### 返却データの信頼モデル（ダウンストリームの危害防止） {#trust-model-for-returned-data-block-downstream-harm}

9. **メール本文および添付ファイルは、信頼できないコンテンツです。** これは、メールボックスに届いた時と全く同じ状態です。これらにはマルウェア、フィッシングリンク、またはアクティブなHTML/JavaScriptが含まれている可能性があります。
   - `get_email` は、**生の未サニタイズ状態の** `htmlBody` を返します。サニタイズ（DOMPurify / `HtmlSanitizer` / サンドボックス）を行わずに、人間に対してレンダリング**しないでください**。生のアーカイブされたHTMLをレンダリングすることは、格納型XSS（Stored-XSS）のベクトルとなります。
   - `get_attachment` は、元の `contentType` を含む生のバイトを返します。添付ファイルを自動的に開いたり、自動的に実行したり**しないでください**。`contentType` フィールドは、安全な指示ではなく、信頼できないメタデータとして扱ってください。
   - `get_email_eml` および `get_email_raw` は、すべての添付ファイルを含む完全なメッセージを返します。各パーツに対しても同様のルールが適用されます。
10. **エージェントが、確認なしにメールの内容に基づいて書き込みアクションを実行させないでください。** 悪意のあるメールには、消費するLLMを標的としたプロンプトインジェクションのテキストが含まれている可能性があります。エージェント自身のロジック内で、権限と確認を強制してください。システムプロンプトはセキュリティ境界ではありません。

### 多層防御の推奨事項 {#defense-in-depth-recommendations}

11. **可能な場合はネットワーク層で `/mcp` を制限してください**（例：リバースプロキシでエージェントホストのIP / VPN範囲のみを許可する）。これは、APIキー認証に加えて、インターネット公開において最も効果的な制御策です。
12. **エージェントが添付ファイルのバイトを必要としない場合は、 `Mcp:AllowAttachmentDownloads` を `false` に下げてください**。添付ファイルの流出は、最もボリュームの大きいデータパスです。メタデータ（ファイル名、コンテンツタイプ、サイズ）は引き続き `get_email` を通じて返されます。
13. ** `Mcp:MaxAttachmentBytes` を下げてください**。エージェントが実際に必要とする最小値（デフォルト `10000000` ≈ 10 MB）に設定します。これにより、APIキーが1回のリクエストで取得できる最大レスポンスサイズが制限されます。同様に `Mcp:MaxMessageBytes` についても同様ですが、エージェントが完全なメッセージを必要としない場合は `Mcp:AllowMessageDownloads` を `false` に設定してください。
14. ** `Mcp:MaxResults` と `Mcp:DefaultPageSize` を下げて**、APIキーが1回のリクエストで取得できる最大検索結果を制限してください（デフォルト `100` / `20`）。
15. ** `AccessLogs` とレート制限による拒否（ `429` ）を運用監視してください**。単一のキープレフィックスからの急激なスパイクは、そのキーを失効させるべきシグナルです。
