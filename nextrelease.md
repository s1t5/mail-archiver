## ⚙️ Improvements
- **Faster archive list on large archives** - The list no longer sorts the whole archive before showing a page when no search term is set, reads only the columns the list renders, and runs the result count in parallel with the page query. A new index speeds up the folder tree and folder dropdown per account.

## 🐛 Bug Fixes
- **Reused Message-IDs** - Mails that reuse the Message-ID of an archived mail (e.g. Outlook reminders) are now archived instead of skipped, and no longer deleted from the server unarchived.
- **Different mails with different Message-IDs** - Mails that share sender, recipients, subject and send time but carry different real Message-IDs are now archived separately. The fingerprint fallback only applies when one side has no real Message-ID; archive-generated IDs count as fallback, including the legacy `{From}-{To}-{Subject}-{ticks}` key. Deleting from the server still requires a confirmed Message-ID.
