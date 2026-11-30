## ⚙️ Improvements
- **Faster archive list on large archives** - The list no longer sorts the whole archive before showing a page when no search term is set, reads only the columns the list renders, and runs the result count in parallel with the page query. A new index speeds up the folder tree and folder dropdown per account.

## 🐛 Bug Fixes
- **Reused Message-IDs** - Mails that reuse the Message-ID of an archived mail (e.g. Outlook reminders) are now archived instead of skipped, and no longer deleted from the server unarchived.
