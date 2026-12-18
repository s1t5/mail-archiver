# 📋 Access Log {#access-log}

[← Back to Documentation Index](index.md)

## 📋 Overview {#overview}

本指南介绍了 Mail Archiver 应用程序中的访问日志（access log）功能，该功能支持对系统内的用户活动进行记录和查看。此功能对于监控、安全和调试目的至关重要。

## 📊 What is Logged {#what-is-logged}

应用程序记录各种类型的用户活动，包括：

1. **Login and Logout** - 记录登录和登出操作
2. **Search Operations** - 记录系统内的电子邮件搜索请求
3. **Email Opening** - 记录用户打开电子邮件内容的行为
4. **Email Downloading** - 记录用户下载电子邮件的行为
5. **Email Restoration** - 记录用户恢复存档电子邮件的行为
6. **Account Management** - 记录与账户相关的操作
7. **Deletion Operations** - 记录删除操作
8. **Audit Data Export** - 记录审计数据导出运行情况（开始和结果，参见 [Audit Data Export](AuditExport.md)）

## 📝 Action Types and Descriptions {#action-types-and-descriptions}

记录的操作分为以下类型：

### Login {#login}
- **Description**: 记录用户登录系统时
- **Details**: Username, timestamp

### Logout {#logout}
- **Description**: 记录用户登出系统时
- **Details**: Username, timestamp

### Search {#search}
- **Description**: 记录电子邮件系统内的搜索请求
- **Details**: Username, timestamp, search parameters

### Open {#open}
- **Description**: 记录用户打开电子邮件时
- **Details**: Username, timestamp, email ID, sender, subject

### Download {#download}
- **Description**: 记录用户下载电子邮件时
- **Details**: Username, timestamp, email ID, sender, subject

### Restore {#restore}
- **Description**: 记录用户恢复存档电子邮件时
- **Details**: Username, timestamp, email ID, sender, subject

### Account {#account}
- **Description**: 记录与账户相关的操作（创建、修改等）
- **Details**: Username, timestamp, account ID

### Deletion {#deletion}
- **Description**: 记录对电子邮件或其他资源的删除操作
- **Details**: Username, timestamp, affected resource
- **Deletion reason**: 在 `DeletionPolicy:RequireReason=true` 中，每次手动删除都需要提供原因，该原因会显示在条目下方并存储在访问日志中
- **Compliance Note**: 删除操作会被记录，以用于合规性审计

## 🔍 Filter Options {#filter-options}

日志页面提供以下筛选选项：

1. **Date** - 按日期范围筛选 (From-To)
2. **Username** - 按特定用户筛选 (仅限 Admin)
3. **Action Type** - 按特定操作类型筛选

## 🖥️ Log Display {#log-display}

日志以表格形式显示，包含以下列：

- **Timestamp**: 操作的日期和时间
- **Username**: 相关用户的名称
- **Type**: 带有颜色编码的操作类型
- **Information**: 关于操作的附加详细信息

对于移动设备，日志以卡片格式显示。

## 🔐 Access Permissions {#access-permissions}

- **Non-admin users**: 只能查看自己的日志
- **Admin users**: 可以查看所有用户的日志并按用户进行筛选

## 🔌 REST API {#rest-api}

管理员可以通过使用 admin API key 的 REST API 读取相同的条目：

```
GET /api/v1/logs
```

该端点支持与页面相同的筛选器 (`from`, `to`, `username`, `type`) 以及分页功能，并以 `deletionReason` 的形式返回删除原因。详情请参阅 [REST API](API.md#access-logs) 文档。

## 📤 Audit Data Export {#audit-data-export}

管理员可以直接从日志页面打开专门的 [Audit Data Export](AuditExport.md) 页面。它会从存档中创建表格形式的大量数据包 (INDEX.XML + CSV)，供外部审计工具使用。每次导出运行都会写入两条类型为 **Audit Data Export** 的访问日志条目（开始和结果），这些条目与所有其他条目一样，可以在日志页面上进行列出和筛选。

详情请参阅 [Audit Data Export guide](AuditExport.md)。
