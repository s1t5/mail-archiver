# 📬 SMTP Ingest

[← Back to Documentation Index](index.md)

## 📋 Overview

SMTP ingest lets an upstream mail server (Postfix, Mailcow, Exchange, ...) **push**
mail into Mail Archiver over SMTP instead of Mail Archiver polling mailboxes over
IMAP. It is a built-in SMTP listener that accepts messages, maps the envelope
recipients to archive accounts and archives the message through the same path the
IMAP and Microsoft Graph sync use.

The listener **never sends mail**. It has no outbound queue and no relay. Messages
without a matching account and messages that cannot be parsed are accepted with
`250` and dropped, so a BCC copy can never bounce back to the original sender or
start a mail loop. Only a temporary database failure is answered with `451`, which
makes the upstream server retry later.

SMTP ingest is **disabled by default**.

## ⚙️ Configuration

Add the section to `appsettings.json` or set the environment variables in your
compose file. Endpoints are a list; repeat the `Endpoints__N__...` keys for more
than one listening socket.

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
| `SmtpIngest__Enabled` | `false` | Turns the listener on. |
| `SmtpIngest__Endpoints__N__Address` | `127.0.0.1` | Interface to bind. Use `0.0.0.0` when the MTA runs in another container. |
| `SmtpIngest__Endpoints__N__Port` | `2525` | Listening port. |
| `SmtpIngest__Endpoints__N__ImplicitTls` | `false` | `false` with a certificate offers **STARTTLS**; `true` expects TLS from the first byte (SMTPS). |
| `SmtpIngest__Endpoints__N__CertificatePath` | empty | Path to a PFX/PKCS#12 certificate. Without it the port is plain text. |
| `SmtpIngest__Endpoints__N__CertificatePassword` | empty | Password of the PFX file. |
| `SmtpIngest__MaxMessageSizeMb` | `100` | Largest accepted message. Larger messages are rejected during the SMTP transaction. |
| `SmtpIngest__DefaultFolder` | `INBOX` | Folder name stored on the archived email. |
| `SmtpIngest__AcceptUnknownRecipients` | `true` | `true`: accept and drop an unmapped recipient with `250`. `false`: reject it at RCPT with `550`. |
| `SmtpIngest__RequireAuthentication` | `false` | Requires AUTH with the credentials below. **Needs a certificate on every endpoint**, see [Authentication needs TLS](#authentication-needs-tls). |
| `SmtpIngest__Username` / `SmtpIngest__Password` | empty | Single credential accepted when authentication is required. |
| `SmtpIngest__DeliveryLogRetentionDays` | `30` | Age at which rows in the delivery log are removed by the daily database maintenance. `0` keeps them forever. |

For TLS, mount the certificate into the container and point `CertificatePath` at
it, for example `SmtpIngest__Endpoints__0__CertificatePath: /app/certs/smtp.pfx`.
The certificate is loaded once when the listener starts.

## 🧭 Admin Page

Admins reach the page through the **SMTP Ingest** button on the accounts page
(`/SmtpIngest`). It
shows:

- **Status**: whether the listener is running, the configured endpoints and
  counters for accepted, stored, duplicate, unmapped and failed deliveries, plus
  the last received time and the last listener error.
- **Recipient mappings**: the rules described below. Add, edit, disable or delete
  them here.
- **Recent deliveries**: the last 100 transactions with envelope sender,
  recipients, result, target account and error detail.

The page is read-only with respect to the listener itself; enabling or disabling
it requires a configuration change and a restart.

## 🗺️ Recipient Mappings

A mapping rule maps an envelope recipient to one or more archive accounts.
Patterns are case-insensitive and stored normalized to lower case.

| Kind | Pattern | What it does |
|------|---------|--------------|
| **Deliver to account** | exact address (`alice@example.org`) or `@domain` | Archives into the selected existing account. A `@domain` rule sends every address of that domain to the same account. |
| **Auto-provision account** | `@domain` only | For each recipient address, reuses the account with that email address or creates one (`Provider = IMPORT`) and optionally grants a user access to it. Only the envelope recipient triggers the creation; see resolution step 5 for header candidates. |
| **Route by headers** | exact address | Uses the message headers (`To`, `Cc`, `Bcc`, `Delivered-To`, `X-Original-To`, `X-Envelope-To`, `Envelope-To`, `X-Rcpt-To`) as candidates, resolves each candidate again and archives one copy per resulting account. An optional fallback account receives the message when no candidate resolves. |

Resolution order per recipient:

1. An exact address rule wins over a `@domain` rule.
2. Disabled rules are ignored.
3. Auto-provisioning checks `lower("EmailAddress")` across all providers first. An
   existing account (for example an IMAP account of the same address) is reused,
   never duplicated. The lookup and the insert are serialized with a PostgreSQL
   advisory lock, so two simultaneous deliveries to a new address create one
   account.
4. Multiple envelope recipients that resolve to the same account are deduplicated;
   the message is archived once in that account.
5. Auto-provisioning only creates accounts for envelope recipients. A candidate taken
   from the message headers by a **Route by headers** rule is supplied by the sender, so an
   **Auto-provision account** rule delivers to the matching account when it exists already
   and never creates one for a header address.

Auto-provisioned accounts have no IMAP credentials, are marked **Import Only** and
are skipped by the scheduler and manual sync actions. Their `LastSync` stays at
the Unix epoch. If a rule has an **Owner**, the user is linked to the account via
`UserMailAccount`; without an owner only admins can see the new account until it
is assigned in user management.

## 📬 Mailcow Journaling

Mailcow has no built-in archive push, so journaling is built from two of its
own features: a **BCC map** copies every message to a dedicated journal
address, and a **transport map** routes that address to the listener. The
journal domain does not need a mailbox; it only serves as a forwarding target.
The walkthrough below matches a verified test setup: mailcow on a bare IP
without DNS and without TLS, journal domain `archive.mailcow.local`.

### Target scenario

Every message of the mailcow instance, incoming and outgoing, ends up in its
own dedicated archive account in Mail Archiver, without gaps:

- Each mailbox of a journaled domain gets its own BCC rules (one incoming, one
  outgoing) to `localpart@archive.mailcow.local`.
- The Auto-provision rule on the journal domain turns each distinct journal
  address into its own archive account (`Provider = IMPORT`), so the archive
  mirrors the mailbox list one-to-one.
- The copies are blind and the listener never sends mail, so no copy bounces
  and no mail loop starts; an unreachable archiver means a queue retry, not a
  loss.
- A message that reaches several accounts is stored once per account, and
  duplicates per account are recognized by Message-ID.

### Prerequisites

- Mailcow running.
  `MAILCOW_HOSTNAME` must be a non-numeric FQDN even when no DNS record
  exists: postfix rejects a numeric `myhostname` and does not start.
- Mail Archiver with `SmtpIngest__Enabled: "true"`, listener bound to
  `0.0.0.0` and the port published (for example `2525:2525`). The next hop
  must be reachable from the postfix container: `127.0.0.1` inside the
  container is the container itself, so use the host's IP.

### 1. Route the journal domain to the listener

Admin UI: System > Configuration > Routing > Transport Maps, one entry per
mailcow installation:

- Destination: `archive.mailcow.local` (a dummy domain of your choice, not used by any mailbox)
- Next Hop: `[mail-archiver-host]:2525` (host and port of the listener, host in square brackets)

### 2. Copy mail to the journal address

Admin UI: Email > Configuration > Address Rewriting > BCC Maps. Per domain you
want to journal, at most one incoming and one outgoing rule:

- Local Destination: the domain in mailcow, e.g. `your-domain.com`
- BCC Type: Recipient-dependent (incoming mail)
- BCC Destination: `journal@archive.mailcow.local`
- Active: enabled
- Second rule with BCC Type Sender-dependent for outgoing mail

Only one incoming and one outgoing rule exist per domain; adjust existing
rules instead of adding a second one. The copies are blind, the original
recipients do not see them.

### 3. One archive account per mailbox (optional)

A single journal address puts all journal mail into one account. To journal
every mailbox into its own account, give each mailbox its own BCC rule with
Local Destination set to the mailbox address and BCC Destination set to
`localpart@archive.mailcow.local`. A rule with a specific address as Local
Destination is only accepted when that address exists as a mailbox or alias in
mailcow. The domain rule from step 4 stays in place.

### 4. Map the journal domain in the archiver

On the SMTP Ingest page (linked from the accounts page) create a rule for
`@archive.mailcow.local` with kind **Auto-provision account**. Each distinct
journal address then provisions its own account (`Provider = IMPORT`).

### 5. Verify

Send a mail to an address of the domain and one from it, then check the
delivery log on the SMTP Ingest page and the accounts page for the
auto-provisioned accounts. From inside the mailcow stack:

```bash
printf 'From: test1@mailcow.test\nTo: test2@mailcow.test\nSubject: test\n\n' \
  | docker exec -i mailcowdockerized-postfix-mailcow-1 sendmail -t
```

The counters on the SMTP Ingest page are in-memory and reset with a restart;
the delivery log itself is stored in the database and survives it.

### Notes

- If the archiver is unreachable, Postfix keeps the BCC copy in the queue and
  retries; normal delivery is not blocked.
- The listener answers `250` for unmapped or unparseable copies, so a journal
  copy cannot bounce back to the original sender.
- For encryption use a STARTTLS endpoint with a certificate and set
  `smtp_tls_security_level = encrypt` for the next hop, or keep the port
  behind a firewall. An implicit TLS endpoint needs wrapper mode and is not
  covered by a plain transport entry.

## 📦 What Gets Stored

- Each target account receives its own `ArchivedEmail` row with the same
  Message-ID, the configured default folder and the normal duplicate handling.
  A message that reaches two accounts is stored twice, once per account.
- Duplicate detection is per account. If an account is also synced over IMAP and
  the archive copy already exists, the next IMAP sync recognizes the Message-ID
  and skips the message.
- When **Original Message Storage** is enabled, the exact SMTP `DATA` bytes are
  stored with source `smtp`, so `X-Raw-Message-Source: smtp` identifies them.
  Attachments participate in the normal attachment deduplication.
- The delivery log records one row per target account, plus rows for unmapped
  and failed messages. A stored email whose original could not be written is logged
  as **Stored** with a detail text. Rows older than `DeliveryLogRetentionDays` are removed by
  database maintenance.

## 🔒 Security Notes

- Bind the listener to `127.0.0.1` or an internal interface. The listener does not
  expose a remote IP allowlist, so the network around it is the access control.
- Add a firewall in front of the application as a second layer: restrict the
  listening port to the MTA's address or network with a host firewall, a container
  network policy or a firewall rule on the path, so no other host can reach it.
- Use a certificate (STARTTLS or implicit TLS) and enable
  `RequireAuthentication` when the MTA connects over an untrusted network.
  Authentication only works over TLS, see [Authentication needs TLS](#authentication-needs-tls).
- The listener only accepts mail. It never opens outbound connections and never
  sends notifications, bounces or delivery status reports.

### Authentication needs TLS

`RequireAuthentication` only works on an endpoint with a certificate
(`CertificatePath`). The SMTP library offers `AUTH` on TLS sessions only, never on a
plain-text connection. Set `RequireAuthentication` without a certificate and no client can
authenticate, yet every `MAIL FROM` is still rejected with `530 authentication required`.
A `530` is a permanent error, so the upstream MTA bounces the journal copy to its sender.
The application does not warn about this combination at startup.

To use authentication:

- Set `SmtpIngest__Endpoints__N__CertificatePath` (and `CertificatePassword`) for **every**
  endpoint. `RequireAuthentication` applies to all endpoints, including those without
  a certificate.
- Set `SmtpIngest__ImplicitTls` to `true` for implicit TLS, or let the MTA use STARTTLS
  on the endpoint.
- Configure the MTA to use STARTTLS or implicit TLS for this next hop. A connection that
  stays plain text cannot authenticate and is rejected.

## 🛠️ Troubleshooting

- The status card shows **Not listening** and the last error when the port is
  already in use or the certificate cannot be loaded. The listener retries every
  30 seconds; fix the configuration and restart or wait for the next attempt.
- A message with result **Unmapped** reached the listener but no rule matched.
  Add a mapping or disable `AcceptUnknownRecipients` to reject unknown recipients
  at RCPT time.
- The MTA reports `530 authentication required` for every message although its
  credentials are correct: the endpoint has no certificate, so `AUTH` is never offered.
  See [Authentication needs TLS](#authentication-needs-tls).
- A **Stored** row with the detail *Archived, but the original message could not be
  stored* is a new email whose original could not be written, for example because the
  disk is full. The email itself is archived.
- A **Failed** row contains the exception message in the detail column. A
  temporary database failure returns `451` to the MTA, which keeps the message in
  its queue and retries.
