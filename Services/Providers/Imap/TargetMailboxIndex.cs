// Services/Providers/Imap/TargetMailboxIndex.cs
using MailArchiver.Models;
using MailArchiver.Services.Shared;
using MailArchiver.Utilities;
using MailKit;
using MailKit.Net.Imap;

namespace MailArchiver.Services.Providers.Imap
{
    /// <summary>How a message was recognised as already present in the target mailbox.</summary>
    public enum OffloadMatchKind
    {
        None = 0,
        MessageId = 1,
        Fingerprint = 2,
    }

    /// <summary>
    /// An in-memory index of what a target mailbox already holds, so that an offload can be
    /// repeated without duplicating mail.
    /// <para>
    /// The scope is the whole target account rather than one resolved folder. That way the index
    /// still holds if users reorganise their mail between two runs, and it holds if a run is
    /// repeated with a different folder rename map.
    /// </para>
    /// <para>
    /// Only 64 bit hashes are stored, never the strings they came from. Two string sets at the
    /// configured maximum of 500,000 entries would cost a few hundred megabytes; the hashes cost
    /// single digit megabytes. A hash collision would cause one message to be skipped as already
    /// present, which is an acceptable trade at this probability.
    /// </para>
    /// </summary>
    public class TargetMailboxIndex
    {
        // Subject and date per Message-ID, because some senders reuse IDs (#622). The first
        // entry is stored directly; a list is only created for IDs that occur more than once.
        private readonly Dictionary<long, MessageIdEntry> _messageIds = new();
        private readonly Dictionary<long, List<MessageIdEntry>> _reusedMessageIds = new();

        private readonly record struct MessageIdEntry(long SubjectKey, DateTime SentDate);

        // The second criterion needs a range comparison on the send time, so its timestamps
        // cannot be folded into the key. Quantising into two second buckets is not equivalent:
        // two copies of the same message one second apart can land in different buckets, and
        // then the match silently never fires. The fallback flag records whether that message
        // had no real Message-ID, so the fingerprint cannot pair two different real IDs (#637).
        private readonly Dictionary<long, List<FingerprintEntry>> _fingerprints = new();

        private readonly record struct FingerprintEntry(DateTime Timestamp, bool IsFallbackMessageId);

        private readonly DateTimeHelper _dateTimeHelper;

        internal TargetMailboxIndex(DateTimeHelper dateTimeHelper)
        {
            _dateTimeHelper = dateTimeHelper;
        }

        /// <summary>Messages read into the index.</summary>
        public int IndexedMessages { get; private set; }

        /// <summary>Folders read into the index.</summary>
        public int IndexedFolders { get; private set; }

        /// <summary>Messages with a Message-ID in the index, including the extra entries of reused IDs.</summary>
        private int MessageIdEntryCount =>
            _messageIds.Count + _reusedMessageIds.Values.Sum(entries => entries.Count);

        /// <summary>
        /// True when the message cap was reached and the index therefore covers less than the
        /// whole mailbox. Duplicate detection is correspondingly narrower, and this is logged
        /// rather than passed over in silence.
        /// </summary>
        public bool ScopeReduced { get; private set; }

        /// <summary>
        /// Reads every folder of the target account and indexes it. ENVELOPE alone feeds both
        /// criteria, so one bulk fetch per folder is enough.
        /// </summary>
        /// <param name="folderEnumerator">
        /// Produces the folders to index. In production the offload passes
        /// <c>IImapFolderService.GetAllFoldersAsync</c>, whose union discovery (recursive LIST
        /// plus per-level enumeration plus LSUB) is the same one the sync uses, because a plain
        /// recursive LIST can silently miss folders on some servers (e.g. Outlook.com) — and a
        /// folder missing from the duplicate index means mail gets appended twice on a repeated
        /// offload (H1). When null, the transition path below enumerates on its own.
        /// </param>
        /// <param name="restrictToFolder">
        /// When given, only this folder is indexed instead of the whole mailbox. Used as the
        /// fallback once the message cap has been hit.
        /// </param>
        public static async Task<TargetMailboxIndex> BuildAsync(
            ImapClient client,
            DateTimeHelper dateTimeHelper,
            ILogger logger,
            int prefetchMaxMessages,
            Func<ImapClient, Task<List<IMailFolder>>>? folderEnumerator = null,
            IMailFolder? restrictToFolder = null,
            CancellationToken cancellationToken = default)
        {
            var index = new TargetMailboxIndex(dateTimeHelper);

            var folders = new List<IMailFolder>();
            if (restrictToFolder != null)
            {
                folders.Add(restrictToFolder);
                index.ScopeReduced = true;
            }
            else
            {
                var enumerated = folderEnumerator != null
                    ? await folderEnumerator(client)
                    : await EnumerateFoldersAsync(client, logger, cancellationToken);
                folders.AddRange(enumerated);
            }

            foreach (var folder in folders)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (index.IndexedMessages >= prefetchMaxMessages)
                {
                    index.ScopeReduced = true;
                    logger.LogWarning(
                        "Target mailbox index reached the configured limit of {Limit} messages after {Folders} folders. " +
                        "Duplicate detection no longer covers the whole mailbox, so a repeated offload may append mail " +
                        "that is already present in folders which were not indexed. Raise Offload:PrefetchMaxMessages to avoid this.",
                        prefetchMaxMessages, index.IndexedFolders);
                    break;
                }

                try
                {
                    await index.IndexFolderAsync(folder, logger, prefetchMaxMessages, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // A folder that cannot be opened must not abort the whole job, but it does
                    // narrow the scope, so say so.
                    index.ScopeReduced = true;
                    logger.LogWarning(ex,
                        "Could not index target folder '{Folder}'. Mail already present there will not be recognised, " +
                        "so a repeated offload may duplicate it.", folder.FullName);
                }
            }

            logger.LogInformation(
                "Target mailbox index built: {Messages} messages across {Folders} folders, " +
                "{MessageIdEntries} Message-ID entries, {Fingerprints} fingerprints, scope reduced: {Reduced}",
                index.IndexedMessages, index.IndexedFolders, index.MessageIdEntryCount,
                index._fingerprints.Count, index.ScopeReduced);

            return index;
        }

        private static async Task<List<IMailFolder>> EnumerateFoldersAsync(
            ImapClient client, ILogger logger, CancellationToken cancellationToken)
        {
            // Transition path only: production passes IImapFolderService.GetAllFoldersAsync as
            // the folder enumerator, because its union discovery finds folders a plain
            // recursive LIST can hide.
            var result = new List<IMailFolder>();

            if (client.PersonalNamespaces == null || client.PersonalNamespaces.Count == 0)
            {
                logger.LogWarning("No personal namespaces reported by the target server; indexing INBOX only");
                result.Add(client.Inbox);
                return result;
            }

            // The same recursive enumeration ImapFolderService uses.
            var folders = await client.GetFoldersAsync(
                client.PersonalNamespaces[0], StatusItems.None, subscribedOnly: false, cancellationToken);

            result.AddRange(folders.Where(f => !f.Attributes.HasFlag(FolderAttributes.NonExistent)
                                            && !f.Attributes.HasFlag(FolderAttributes.NoSelect)));

            if (!result.Any(f => f.FullName.Equals(client.Inbox.FullName, StringComparison.OrdinalIgnoreCase)))
            {
                result.Add(client.Inbox);
            }

            return result;
        }

        private async Task IndexFolderAsync(
            IMailFolder folder, ILogger logger, int prefetchMaxMessages, CancellationToken cancellationToken)
        {
            if (!folder.IsOpen)
            {
                await folder.OpenAsync(FolderAccess.ReadOnly, cancellationToken);
            }

            IndexedFolders++;

            if (folder.Count == 0) return;

            // One bulk fetch per folder; ENVELOPE feeds both criteria, INTERNALDATE is the
            // delivery-time fallback for messages whose ENVELOPE carries no Date (H2).
            var summaries = await folder.FetchAsync(
                0, -1,
                MessageSummaryItems.Envelope | MessageSummaryItems.UniqueId | MessageSummaryItems.InternalDate,
                cancellationToken);

            foreach (var summary in summaries)
            {
                if (IndexedMessages >= prefetchMaxMessages) return;

                var envelope = summary.Envelope;
                if (envelope == null) continue;

                IndexedMessages++;

                var messageIdKey = MailMatchKey.MessageIdKey(envelope.MessageId);
                if (messageIdKey.HasValue)
                {
                    // Only the Date header, not INTERNALDATE. Without it the date is unknown.
                    AddMessageId(
                        messageIdKey.Value,
                        MailMatchKey.SubjectKeyFromStored(MailMatchKey.NormalizeSubject(envelope.Subject)),
                        ToStoredTimestamp(envelope.Date));
                }

                AddFingerprint(
                    MailMatchKey.FingerprintKeyFromAddresses(
                        envelope.From?.Mailboxes.Select(m => m.Address),
                        envelope.To?.Mailboxes.Select(m => m.Address),
                        envelope.Subject),
                    TimestampForEnvelope(envelope.Date, summary.InternalDate),
                    MailMatchKey.IsFallbackMessageId(envelope.MessageId));
            }
        }

        /// <summary>
        /// Converts an envelope date into the form <c>ArchivedEmail.SentDate</c> is stored in.
        /// <para>
        /// This conversion is not optional. <c>SentDate</c> is display-local and naive, while an
        /// envelope date arrives from the wire as an absolute <see cref="DateTimeOffset"/>.
        /// Comparing the two directly makes the plus/minus two second window miss by the full
        /// timezone offset, so under any non-UTC display timezone the fingerprint criterion would
        /// never fire at all.
        /// </para>
        /// </summary>
        private DateTime ToStoredTimestamp(DateTimeOffset? envelopeDate)
            => envelopeDate.HasValue
                ? _dateTimeHelper.ConvertToDisplayTimeZone(envelopeDate.Value)
                : DateTime.MinValue;

        /// <summary>
        /// Converts an envelope timestamp into the form <c>ArchivedEmail.SentDate</c> is stored in.
        /// A message without a Date header is archived via the Received-chain fallback, so the
        /// index must fall back to INTERNALDATE — the server's delivery time — instead of
        /// collapsing to DateTime.MinValue, which no stored SentDate can ever match (H2).
        /// </summary>
        internal DateTime TimestampForEnvelope(DateTimeOffset? envelopeDate, DateTimeOffset? internalDate)
            => ToStoredTimestamp(envelopeDate ?? internalDate);

        private void AddMessageId(long key, long subjectKey, DateTime sentDate)
        {
            var entry = new MessageIdEntry(subjectKey, sentDate);
            if (_messageIds.TryAdd(key, entry)) return;

            if (!_reusedMessageIds.TryGetValue(key, out var entries))
            {
                entries = new List<MessageIdEntry>();
                _reusedMessageIds[key] = entries;
            }
            entries.Add(entry);
        }

        private bool ContainsMessageId(long key, long subjectKey, DateTime sentDate)
        {
            if (!_messageIds.TryGetValue(key, out var first)) return false;
            if (Confirms(first)) return true;

            if (_reusedMessageIds.TryGetValue(key, out var entries))
            {
                foreach (var entry in entries)
                {
                    if (Confirms(entry)) return true;
                }
            }
            return false;

            bool Confirms(MessageIdEntry entry)
                => entry.SubjectKey == subjectKey
                   && MailMatchKey.SentDatesConfirmMessageIdMatch(entry.SentDate, sentDate);
        }

        private void AddFingerprint(long key, DateTime timestamp, bool isFallbackMessageId)
        {
            var entry = new FingerprintEntry(timestamp, isFallbackMessageId);
            if (_fingerprints.TryGetValue(key, out var entries))
            {
                entries.Add(entry);
            }
            else
            {
                _fingerprints[key] = new List<FingerprintEntry> { entry };
            }
        }

        /// <summary>
        /// Whether the target mailbox already holds this archived message, and by which
        /// criterion. The Message-ID is tried first because it is by far the more reliable of
        /// the two. The fingerprint exists for the rows whose stored Message-ID is unusable and
        /// is only allowed when at least one side is such a fallback; two different real
        /// Message-IDs are two different mails (#637).
        /// </summary>
        public OffloadMatchKind Match(ArchivedEmail email)
        {
            var messageIdKey = MailMatchKey.MessageIdKey(email.MessageId);
            if (messageIdKey.HasValue && ContainsMessageId(
                    messageIdKey.Value, MailMatchKey.SubjectKeyFromStored(email.Subject), email.SentDate))
            {
                return OffloadMatchKind.MessageId;
            }

            var archivedIsFallback = MailMatchKey.IsFallbackMessageId(email.MessageId);
            var fingerprint = MailMatchKey.FingerprintKeyFromStored(email);
            if (_fingerprints.TryGetValue(fingerprint, out var entries))
            {
                foreach (var entry in entries)
                {
                    if ((archivedIsFallback || entry.IsFallbackMessageId)
                        && MailMatchKey.WithinTolerance(entry.Timestamp, email.SentDate))
                    {
                        return OffloadMatchKind.Fingerprint;
                    }
                }
            }

            return OffloadMatchKind.None;
        }

        /// <summary>
        /// Records a message as present. Called after every successful append, so that
        /// duplicates within a single run are caught as well, not only duplicates against an
        /// earlier one.
        /// </summary>
        public void Add(ArchivedEmail email)
        {
            var messageIdKey = MailMatchKey.MessageIdKey(email.MessageId);
            if (messageIdKey.HasValue)
            {
                AddMessageId(messageIdKey.Value, MailMatchKey.SubjectKeyFromStored(email.Subject), email.SentDate);
            }

            AddFingerprint(MailMatchKey.FingerprintKeyFromStored(email), email.SentDate,
                MailMatchKey.IsFallbackMessageId(email.MessageId));
            IndexedMessages++;
        }

        /// <summary>
        /// Adds an entry from raw values, without needing an <see cref="ArchivedEmail"/>. Lets
        /// the match logic be exercised against a hand-built index, since the IMAP fetch that
        /// normally fills it cannot be unit tested. Internal, reached from the test project
        /// through the InternalsVisibleTo already declared in MailArchiver.csproj.
        /// </summary>
        internal void AddRaw(string? messageId, string? from, string? to, string? subject, DateTime sentDate)
        {
            var key = MailMatchKey.MessageIdKey(messageId);
            if (key.HasValue) AddMessageId(key.Value, MailMatchKey.SubjectKeyFromStored(subject), sentDate);
            AddFingerprint(MailMatchKey.FingerprintKeyFromStored(from, to, subject), sentDate,
                MailMatchKey.IsFallbackMessageId(messageId));
            IndexedMessages++;
        }
    }
}
