## ✨ New Features
- **Deletion reason** - With `DeletionPolicy:RequireReason=true` every manual email deletion asks for a reason of up to 500 characters and stores it on the access log entry. The reason is shown on the Logs page and returned by the admin API. The setting defaults to `false`, so the existing deletion flow is unchanged. See [Logs](https://s1t5.github.io/mail-archiver/Logs/).
- **Access log API** - `GET /api/v1/logs` returns the entries of the Logs page to admin API keys, with the same filters (`from`, `to`, `username`, `type`), pagination, resolved mailbox names and the deletion reason. See [REST API](https://s1t5.github.io/mail-archiver/API/#access-logs).

## 🐛 Bug Fixes
- **MBOX import target folder** - The target folder on the MBOX import is now a free-text field with autocomplete for every account type, not only IMPORT accounts. A folder that does not exist yet can be typed directly and is created during the import. Previously IMAP and M365 accounts only got a dropdown, so an account without folders could neither pick nor create a target folder.
- **Dependency security** - Pinned `Microsoft.Bcl.Cryptography` to 10.0.16. The transitive 10.0.2 pulled in by `Microsoft.IdentityModel.Tokens` carried a high-severity denial-of-service advisory (GHSA-jhxf-6qff-p2jg, CVE-2026-128145); 10.0.16 is the first patched version in the .NET 10 band.
