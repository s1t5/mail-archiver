## ✨ New Features
- **Global sync window** - Scheduled mail fetching can be restricted to a configurable daily time window (`MailSync__SyncWindowStart` / `MailSync__SyncWindowEnd`, `HH:mm`, wrap-around midnight supported, evaluated in the display timezone). Manual syncs are not affected.
- **Sync window on the dashboard** - The dashboard header shows the configured sync window as a 24-hour timeline with the active segment, a "now" marker, and whether the window is currently active.

## ⚙️ Improvements
- **Faster archive list on large archives** - The list no longer sorts the whole archive before showing a page when no search term is set, reads only the columns the list renders, and runs the result count in parallel with the page query. A new index speeds up the folder tree and folder dropdown per account.

## 🐛 Bug Fixes
- **Stored XSS in the attachment preview** - The file name of an image attachment is escaped in the preview. A crafted name could run script in the user's session as soon as the attachment was opened.
- **Archive failures no longer count as duplicates** - A mail that could not be saved now fails the sync visibly and is read again on the next run. It used to be treated as already archived and was skipped without a trace, and its failed insert was retried by every later save of the same batch.
- **Forced password change cannot be skipped** - The requirement to change the bootstrap password now belongs to the login instead of the session. It is no longer skipped when the session is cleared, after a restart, with the username typed in another case, or when signing in with two-factor authentication.
- **Reused Message-IDs** - Mails that reuse the Message-ID of an archived mail (e.g. Outlook reminders) are now archived instead of skipped, and no longer deleted from the server unarchived.
- **Different mails with different Message-IDs** - Mails that share sender, recipients, subject and send time but carry different real Message-IDs are now archived separately. The fingerprint fallback only applies when one side has no real Message-ID; archive-generated IDs count as fallback, including the legacy `{From}-{To}-{Subject}-{ticks}` key. Deleting from the server still requires a confirmed Message-ID.
