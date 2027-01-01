# 📧 Mail-Archiver - Email Archiving System

**A comprehensive solution for archiving, searching, and exporting emails**

🌐 **Website:** [mail-archiver.org](https://mail-archiver.org)

<div style="display: flex; flex-wrap: wrap; gap: 10px; margin-bottom: 20px;">
  <a href="https://mail-archiver.org" target="_blank"><img src="https://img.shields.io/badge/Website-mail--archiver.org-4A90D9?style=for-the-badge&logo=globe&logoColor=white" alt="Website"></a>
  <a href="#"><img src="https://img.shields.io/badge/Docker-2CA5E0?style=for-the-badge&logo=docker&logoColor=white" alt="Docker"></a>
  <a href="#"><img src="https://img.shields.io/badge/.NET-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" alt=".NET"></a>
  <a href="#"><img src="https://img.shields.io/badge/PostgreSQL-316192?style=for-the-badge&logo=postgresql&logoColor=white" alt="PostgreSQL"></a>
  <a href="#"><img src="https://img.shields.io/badge/Bootstrap-563D7C?style=for-the-badge&logo=bootstrap&logoColor=white" alt="Bootstrap"></a>
  <a href="https://www.buymeacoffee.com/s1t5" target="_blank"><img src="https://img.shields.io/badge/Buy%20Me%20a%20Coffee-s1t5-FFDD00?style=for-the-badge&logo=buy-me-a-coffee&logoColor=black" alt="Buy Me a Coffee"></a>
  <a href="https://ko-fi.com/s1t5dev" target="_blank"><img src="https://img.shields.io/badge/Ko--Fi-s1t5dev-FF5E5B?style=for-the-badge&logo=ko-fi&logoColor=white" alt="Ko-fi"></a>
</div>

![Mail-Archiver Dashboard](https://github.com/s1t5/mail-archiver/blob/main/Screenshots/dashboard.jpg?raw=true)

## ✨ Key Features

### 📌 Core Features
- Automated archiving from multiple accounts with scheduled sync
- Multilingual responsive UI with dark mode — 14 languages: English, English (GB), 简体中文, Deutsch, Español, Français, Italiano, 日本語, Magyar, Nederlands, Polski, Português (Brasil), Русский, Slovenščina ([Localization](https://s1t5.github.io/mail-archiver/Localization/))
- OpenID Connect (OIDC) authentication ([OIDC Guide](https://s1t5.github.io/mail-archiver/OIDC_Implementation/))

### 🔍 Search & Access
- Advanced search with filters
- Email preview with attachments
- Export accounts or selected emails as mbox / zipped EML
- Optional storage of the original message (complete .eml as received) for spam analysis, DKIM checks and forensics ([Setup Guide](https://s1t5.github.io/mail-archiver/Setup/))

### 🧾 XRechnung Invoice Preview
- XRechnung e-invoices (UBL and CII, invoices and credit notes) that arrive as XML attachments are detected automatically and rendered as a readable PDF
- Header data, line items, tax breakdown and payment terms are laid out as a proper invoice document; the XML stays the authoritative original
- The PDF is generated on demand and rendering happens locally, nothing leaves the archive ([XRechnung Guide](https://s1t5.github.io/mail-archiver/EInvoicing/))

### 🔌 Programmatic & AI Agent Access
- **Read-only REST API (v1)** for programmatic access to the archive via scoped per-user API keys — lets scripts read archived mail without ever exposing mailbox credentials ([REST API Guide](https://s1t5.github.io/mail-archiver/API/))
- **MCP Server (Model Context Protocol)** — optional Streamable HTTP endpoint at `/mcp` that exposes the archive to AI agents as discoverable tools (`search_emails`, `get_email`, `list_accounts`, `list_folders`, `get_attachment`, `get_email_eml`, `get_email_raw`, `create_draft`). The read tools mirror the archive; the optional write tool `create_draft` (gated by `Mcp:AllowDraftCreation`, off by default) stores a fresh reply as a draft in the drafts folder of the live mailbox, never sending anything ([MCP Guide](https://s1t5.github.io/mail-archiver/MCP/))

### 👥 User Management
- Multi-user support with account-specific permissions
- Dashboard with statistics and storage monitoring
- Detailed access logging ([Access Logging Guide](https://s1t5.github.io/mail-archiver/Logs/))

### 🧩 Email Provider Support
- **IMAP**: Traditional IMAP accounts with full synchronization capabilities
- **M365**: Microsoft 365 mail accounts via Microsoft Graph API ([Setup Guide](https://s1t5.github.io/mail-archiver/AZURE_APP_REGISTRATION_M365/))
- **Microsoft Personal**: Personal Microsoft accounts (Outlook.com, Hotmail, live.com, M365 Family) via OAuth2 Device Code Flow — ships with a pre-registered shared Client ID so no Azure App Registration is required ([Setup Guide](https://s1t5.github.io/mail-archiver/MSA_Outlook_Setup/))
- **IMPORT**: Import-only accounts for migrating existing email archives

### 📬 SMTP Ingest & Mailcow Journaling
- **Built-in SMTP listener**: an upstream MTA (Postfix, Mailcow, ...) pushes mail into the archive instead of the archive polling over IMAP; disabled by default and never sends mail ([SMTP Ingest Guide](https://s1t5.github.io/mail-archiver/SmtpIngest/))
- **Recipient mapping rules**: exact address, `@domain`, auto-provision account (one Import Only account per journal address) or header routing
- **Mailcow journaling**: BCC maps plus a transport map route every message to a journal address; each mailbox can get its own dedicated archive account ([Mailcow Journaling](https://s1t5.github.io/mail-archiver/SmtpIngest/#mailcow-journaling))

### 🏢 M365 Tenant Import

- Bulk-import all Microsoft 365 mailboxes of a tenant from one form
- Import all mailboxes or select specific ones; skips existing and disabled accounts
- See the [M365 Tenant Import Guide](https://s1t5.github.io/mail-archiver/M365TenantImport/) for details

### 📥 Import & Restore Functions
- MBox and EML (ZIP) import with folder structure support
- Restore emails or entire mailboxes
- **📤 Mailbox Migrations**: Copy emails between mailboxes while preserving folder structure ([Migration Guide](https://s1t5.github.io/mail-archiver/MailboxMigration/))

### 🗑️ Retention Policies
- Automatic deletion from mailserver after a configurable period ([Retention Policies](https://s1t5.github.io/mail-archiver/RetentionPolicies/))
- Per-account retention (e.g., 30, 90, or 365 days)
- Separate retention for the local archive

### 🔒 Deletion Lock (Compliance)
- Disable manual deletion of archived emails via `DeletionPolicy__DeletionAllowed=false`
- Local retention deletion remains exempt and still runs
- See [Setup Guide](https://s1t5.github.io/mail-archiver/Setup/#deletion-policy-settings) for details

### 📋 Access Log
- The application logs various types of user activities such as Login, Opening, Searches, Exports and many more. ([Logging](https://s1t5.github.io/mail-archiver/Logs/))

For detailed documentation on installation, configuration, and usage, please refer to the [Documentation Index](https://s1t5.github.io/mail-archiver/). Please note that the documentation is still fresh and is continuously being expanded.

## 🚀 Quick Start

### Prerequisites
- [Docker](https://www.docker.com/products/docker-desktop)
- [Docker Compose](https://docs.docker.com/compose/install/)

### 🛠️ Installation

1. Install the prerequisites on your system

2. Create a `docker-compose.yml` file 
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

      # TimeZone Settings
      - TimeZone__DisplayTimeZoneId=Etc/UCT
    ports:
      - "5000:5000"
    networks:
      - postgres
    volumes:
      - ./data-protection-keys:/app/DataProtection-Keys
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

3. Edit the database configuration in the `docker-compose.yml` and set a secure password in the `POSTGRES_PASSWORD` variable and the `ConnectionString`.

4. Definie a `Authentication__Username` and `Authentication__Password` which is used for the admin user.

5. Adjust the `TimeZone__DisplayTimeZoneId` environment variable to match your preferred timezone (default is "Etc/UCT"). You can use any IANA timezone identifier (e.g., "Europe/Berlin", "Asia/Tokyo").

6. Configure a reverse proxy of your choice with https to secure access to the application. 

> ⚠️ **Attention**
> The application itself does not provide encrypted access via https! It must be set up via a reverse proxy!

7. Initial start of the containers:
```bash
docker compose up -d
```

8. Restart containers:
```bash
docker compose restart
```

9. Access the application in your prefered browser.

10. Login with your defined credentials and add your first email account:
- Navigate to "Email Accounts" section
- Click "New Account"
- Enter your server details and credentials
- Save and start archiving!
- If you want, create other users and assign accounts.

## 🔐 Security Notes
- Use strong passwords and change default credentials
- Set up HTTPS via a reverse proxy in production (the app itself does not provide HTTPS)
- Regular backups of the PostgreSQL database recommended (see [Backup & Restore Guide](https://s1t5.github.io/mail-archiver/BackupRestore/))

For all configuration options, see the [Setup Guide](https://s1t5.github.io/mail-archiver/Setup/).

## 🤝 Contributing

We welcome contributions from the community! Please read our [Contributing Guide](CONTRIBUTING.md) for detailed information about how to contribute to Mail Archiver.

For code changes by third parties, please coordinate with us via email at mail@s1t5.dev before making any changes.

You can also:
- Open an Issue for bug reports or feature requests
- Submit a Pull Request for improvements
- Help improve documentation

## 💖 Support the Project
If you find this project useful and would like to support its continued development, you can buy me a coffee! Your support helps me dedicate more time and resources to improving the application and adding new features. While financial support is not required, it is greatly appreciated and helps ensure the project's ongoing maintenance and enhancement.

<a href="https://www.buymeacoffee.com/s1t5" target="_blank"><img src="https://img.shields.io/badge/Buy%20Me%20a%20Coffee-s1t5-FFDD00?style=for-the-badge&logo=buy-me-a-coffee&logoColor=black" alt="Buy Me a Coffee"></a>
<a href="https://ko-fi.com/s1t5dev" target="_blank"><img src="https://img.shields.io/badge/Ko--Fi-s1t5dev-FF5E5B?style=for-the-badge&logo=ko-fi&logoColor=white" alt="Ko-fi"></a>
<a href="https://github.com/sponsors/s1t5" target="_blank"><img src="https://img.shields.io/badge/GitHub%20Sponsors-s1t5-FF9A00?style=for-the-badge&logo=github-sponsors&logoColor=white" alt="GitHub Sponsors"></a>

## 🌟 Project Sponsors

With the generous support of our sponsors, Mail Archiver continues to evolve. Thank you for making it possible!

*Disclaimer: The services listed above are third-party offerings and are neither affiliated with, endorsed by, nor tested by the Mail Archiver project.*

<table>
<tbody>
<tr>
<td align="center">
<a href="https://www.admin-intelligence.de/" target="_blank">
<img width="210" src="https://github.com/user-attachments/assets/f0a8f1fc-e5a5-4900-95c5-809a18b5b719" alt="Admin Intelligence">
</a>
</td>
</tr>
</tbody>
</table>


### 💝 Individual Sponsors

A special thanks to all individual sponsors who support this project through [GitHub Sponsors](https://github.com/sponsors/s1t5), [Ko-fi](https://ko-fi.com/s1t5dev), and [Buy Me a Coffee](https://www.buymeacoffee.com/s1t5). Your contributions make a real difference!

---

📄 *License: GNU GENERAL PUBLIC LICENSE Version 3 (see LICENSE file)*
