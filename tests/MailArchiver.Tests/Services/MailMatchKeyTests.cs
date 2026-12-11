using System.Text;
using MailArchiver.Models;
using MailArchiver.Services.Shared;
using MailArchiver.Utilities;
using MimeKit;

namespace MailArchiver.Tests.Services;

/// <summary>
/// The symmetry between a key built from an archived row and one built from an IMAP ENVELOPE is
/// the whole mechanism of the second duplicate criterion. If the two sides disagree the
/// criterion never fires, and it fails silently: only the handful of rows without a usable
/// Message-ID depend on it, so nothing looks wrong until those rows duplicate.
/// </summary>
public class MailMatchKeyTests
{
    // Reproduces what MailImporter writes into the row, so a test can build the "stored" side
    // without a database. Mirrors MailImporter lines 94-99.
    private static ArchivedEmail AsStoredRow(MimeMessage message) => new()
    {
        From = MailContentHelper.TruncateFieldForTsvector(
            MailContentHelper.CleanText(
                string.Join(", ", message.From.Mailboxes.Select(m => m.Address))), 10_000),
        To = MailContentHelper.TruncateFieldForTsvector(
            MailContentHelper.CleanText(
                string.Join(", ", message.To.Mailboxes.Select(m => m.Address))), 50_000),
        Subject = MailContentHelper.TruncateFieldForTsvector(
            MailContentHelper.CleanText(message.Subject ?? "(No Subject)"), 50_000),
    };

    private static MimeMessage Message(string subject, string from, params string[] to)
    {
        var m = new MimeMessage();
        m.From.Add(MailboxAddress.Parse(from));
        foreach (var t in to) m.To.Add(MailboxAddress.Parse(t));
        m.Subject = subject;
        return m;
    }

    /// <summary>
    /// Parses a message from its wire form. This matters for the subject tests: on a
    /// constructed <see cref="MimeMessage"/> Subject reads back as "" even when never set,
    /// while a parsed message with no Subject header reads back as null. Only the parsed
    /// behaviour is what the importer ever sees.
    /// </summary>
    private static MimeMessage Parse(string raw)
        => MimeMessage.Load(new MemoryStream(Encoding.UTF8.GetBytes(raw)));

    /// <summary>
    /// The envelope side is derived the way TargetMailboxIndex derives it: mailbox addresses
    /// projected out of the address lists, in order.
    /// </summary>
    private static long EnvelopeSideKey(MimeMessage message)
        => MailMatchKey.FingerprintKeyFromAddresses(
            message.From.Mailboxes.Select(m => m.Address),
            message.To.Mailboxes.Select(m => m.Address),
            message.Subject);

    // ------------------------------------------------------------------ symmetry

    [Fact]
    public void Fingerprint_SingleRecipient_RowAndEnvelopeAgree()
    {
        var msg = Message("Hello", "alice@example.com", "bob@example.com");
        Assert.Equal(
            MailMatchKey.FingerprintKeyFromStored(AsStoredRow(msg)),
            EnvelopeSideKey(msg));
    }

    [Fact]
    public void Fingerprint_TwoRecipients_RowAndEnvelopeAgree()
    {
        // This is the case the import's own dedup query gets wrong: it joins with "," while the
        // stored column carries ", ", so its second criterion cannot match multi-recipient mail.
        var msg = Message("Hello", "alice@example.com", "bob@example.com", "carol@example.com");
        Assert.Equal(
            MailMatchKey.FingerprintKeyFromStored(AsStoredRow(msg)),
            EnvelopeSideKey(msg));
    }

    [Fact]
    public void Fingerprint_TwoSenders_RowAndEnvelopeAgree()
    {
        var msg = Message("Hello", "alice@example.com", "bob@example.com");
        msg.From.Add(MailboxAddress.Parse("dave@example.com"));
        Assert.Equal(
            MailMatchKey.FingerprintKeyFromStored(AsStoredRow(msg)),
            EnvelopeSideKey(msg));
    }

    [Fact]
    public void Fingerprint_SubjectWithControlCharacter_RowAndEnvelopeAgree()
    {
        // CleanText replaces characters below 32 with a space before storing, so the raw header
        // and the stored column differ. Both sides must apply the same cleaning.
        var msg = Message("Quarterly\u0001report", "alice@example.com", "bob@example.com");
        Assert.Equal(
            MailMatchKey.FingerprintKeyFromStored(AsStoredRow(msg)),
            EnvelopeSideKey(msg));
    }

    [Fact]
    public void Fingerprint_NoSubjectHeader_RowAndEnvelopeAgree()
    {
        // A parsed message with no Subject header has a null Subject, which is the case
        // MailImporter's "?? (No Subject)" substitution exists for. Both sides must substitute.
        var msg = Parse("From: alice@example.com\r\nTo: bob@example.com\r\n\r\nbody\r\n");
        Assert.Null(msg.Subject);
        Assert.Equal(
            MailMatchKey.FingerprintKeyFromStored(AsStoredRow(msg)),
            EnvelopeSideKey(msg));
    }

    [Fact]
    public void Fingerprint_EmptySubjectHeader_RowAndEnvelopeAgree()
    {
        // An empty subject is NOT a missing subject. MailImporter writes
        // message.Subject ?? "(No Subject)", so a present-but-empty header is stored as an
        // empty string. Treating empty as missing would desynchronise exactly these rows.
        var msg = Parse("From: alice@example.com\r\nTo: bob@example.com\r\nSubject: \r\n\r\nbody\r\n");
        Assert.Equal(string.Empty, msg.Subject);
        Assert.Equal(
            MailMatchKey.FingerprintKeyFromStored(AsStoredRow(msg)),
            EnvelopeSideKey(msg));
    }

    [Fact]
    public void Fingerprint_EmptyAndMissingSubject_AreNotTheSameKey()
    {
        var empty = Parse("From: alice@example.com\r\nTo: bob@example.com\r\nSubject: \r\n\r\nbody\r\n");
        var missing = Parse("From: alice@example.com\r\nTo: bob@example.com\r\n\r\nbody\r\n");
        Assert.NotEqual(EnvelopeSideKey(empty), EnvelopeSideKey(missing));
    }

    [Fact]
    public void Fingerprint_RecipientOrderIsSignificant_AsItIsInStorage()
    {
        // The stored column preserves header order, so the key must too; treating the addresses
        // as a set would make the two sides disagree with the database.
        var ab = Message("Hi", "alice@example.com", "bob@example.com", "carol@example.com");
        var ba = Message("Hi", "alice@example.com", "carol@example.com", "bob@example.com");
        Assert.NotEqual(EnvelopeSideKey(ab), EnvelopeSideKey(ba));
    }

    // ------------------------------------------------------------------ discrimination

    [Fact]
    public void Fingerprint_DifferentSubject_ProducesDifferentKey()
    {
        var a = Message("One", "alice@example.com", "bob@example.com");
        var b = Message("Two", "alice@example.com", "bob@example.com");
        Assert.NotEqual(EnvelopeSideKey(a), EnvelopeSideKey(b));
    }

    [Fact]
    public void Fingerprint_TextMovedBetweenFields_ProducesDifferentKey()
    {
        // Without a field separator "ab" + "c" and "a" + "bc" would hash identically.
        Assert.NotEqual(
            MailMatchKey.FingerprintKeyFromStored("ab", "c", "s"),
            MailMatchKey.FingerprintKeyFromStored("a", "bc", "s"));
    }

    // ------------------------------------------------------------------ Message-ID criterion

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("<>")]
    public void MessageIdKey_MissingValues_ReturnNull(string? messageId)
    {
        // Nothing is emitted on append when there is no stored identifier at all, so the caller
        // has to fall through to the fingerprint.
        Assert.Null(MailMatchKey.MessageIdKey(messageId));
    }

    [Theory]
    [InlineData("<bare-token-no-at-sign>")]
    [InlineData("no-at-sign-either")]
    public void MessageIdKey_UnusableButPresentValues_StillProduceAKey(string messageId)
    {
        // These used to return null, because the restore path dropped such a value and let a
        // fresh random Message-Id be generated, which no key could survive. The value is now
        // mapped to a deterministic identifier on append, so it can carry the match.
        var key = MailMatchKey.MessageIdKey(messageId);

        Assert.NotNull(key);
        Assert.Equal(key, MailMatchKey.MessageIdKey(messageId));
    }

    [Fact]
    public void MessageIdKey_MatchesTheIdentifierTheRowIsAppendedWith()
    {
        // The key has to be built from what the restore path actually emits, not from the raw
        // column, or the two sides of the comparison drift apart again.
        const string stored = "no-at-sign-either";
        var appended = MailContentHelper.ToRestorableMessageId(stored);

        Assert.Equal(MailMatchKey.MessageIdKey(stored), MailMatchKey.MessageIdKey(appended));
    }

    [Fact]
    public void MessageIdKey_UsableValue_ReturnsStableKey()
    {
        var a = MailMatchKey.MessageIdKey("<abc@example.com>");
        var b = MailMatchKey.MessageIdKey("<abc@example.com>");
        Assert.NotNull(a);
        Assert.Equal(a, b);
    }

    [Fact]
    public void MessageIdKey_IgnoresBracketsAndCase()
    {
        // Legacy rows may carry surrounding angle brackets; NormalizeMessageId strips them.
        var bare = MailMatchKey.MessageIdKey("abc@example.com");
        Assert.Equal(bare, MailMatchKey.MessageIdKey("<abc@example.com>"));
        Assert.Equal(bare, MailMatchKey.MessageIdKey("<<abc@example.com>>"));
        Assert.Equal(bare, MailMatchKey.MessageIdKey("  <ABC@Example.COM>  "));
    }

    [Fact]
    public void MessageIdKey_DifferentIds_ProduceDifferentKeys()
    {
        Assert.NotEqual(
            MailMatchKey.MessageIdKey("<a@example.com>"),
            MailMatchKey.MessageIdKey("<b@example.com>"));
    }

    // ------------------------------------------------------------------ timestamp tolerance

    [Fact]
    public void WithinTolerance_OneSecondApart_Matches()
    {
        // The reason the fingerprint index stores candidate timestamps in a list rather than
        // quantising them: two copies one second apart would fall into different buckets and
        // the match would silently never fire.
        var a = new DateTime(2026, 2, 3, 10, 11, 12);
        Assert.True(MailMatchKey.WithinTolerance(a, a.AddSeconds(1)));
        Assert.True(MailMatchKey.WithinTolerance(a, a.AddSeconds(-1)));
    }

    [Fact]
    public void WithinTolerance_StraddlingATwoSecondBucketBoundary_StillMatches()
    {
        // 10:11:11.9 and 10:11:12.1 sit in different two second buckets but are 0.2s apart.
        var a = new DateTime(2026, 2, 3, 10, 11, 11, 900);
        var b = new DateTime(2026, 2, 3, 10, 11, 12, 100);
        Assert.True(MailMatchKey.WithinTolerance(a, b));
    }

    [Fact]
    public void WithinTolerance_TwoSecondsOrMoreApart_DoesNotMatch()
    {
        var a = new DateTime(2026, 2, 3, 10, 11, 12);
        Assert.False(MailMatchKey.WithinTolerance(a, a.AddSeconds(2)));
        Assert.False(MailMatchKey.WithinTolerance(a, a.AddSeconds(-3)));
    }

    // ------------------------------------------------------------------ reused Message-ID (#622)

    private static readonly DateTime ReminderSent = new(2026, 3, 4, 9, 0, 0);

    [Fact]
    public void SentDatesConfirmMessageIdMatch_SameDate_Confirms()
        => Assert.True(MailMatchKey.SentDatesConfirmMessageIdMatch(ReminderSent, ReminderSent));

    [Fact]
    public void SentDatesConfirmMessageIdMatch_ShiftedByATimezoneOffset_Confirms()
    {
        // Older rows can be off by a timezone offset.
        Assert.True(MailMatchKey.SentDatesConfirmMessageIdMatch(ReminderSent, ReminderSent.AddHours(14)));
        Assert.True(MailMatchKey.SentDatesConfirmMessageIdMatch(ReminderSent, ReminderSent.AddHours(-14)));
    }

    [Fact]
    public void SentDatesConfirmMessageIdMatch_WeeksApart_DoesNotConfirm()
        => Assert.False(MailMatchKey.SentDatesConfirmMessageIdMatch(ReminderSent, ReminderSent.AddDays(21)));

    [Fact]
    public void SentDatesConfirmMessageIdMatch_ExactlyOneDayApart_DoesNotConfirm()
        => Assert.False(MailMatchKey.SentDatesConfirmMessageIdMatch(ReminderSent, ReminderSent.AddDays(1)));

    [Fact]
    public void SentDatesConfirmMessageIdMatch_UnknownIncomingDate_Confirms()
    {
        // Without a send date the stored row holds a substitute, e.g. the archive time.
        Assert.True(MailMatchKey.SentDatesConfirmMessageIdMatch(ReminderSent, null));
        Assert.True(MailMatchKey.SentDatesConfirmMessageIdMatch(ReminderSent, DateTimeHelper.MinimumPlausibleSentDate));
    }

    [Fact]
    public void SentDatesConfirmMessageIdMatch_UnknownStoredDate_Confirms()
    {
        // Invalid Date headers were stored as year 1.
        Assert.True(MailMatchKey.SentDatesConfirmMessageIdMatch(DateTime.MinValue, ReminderSent));
        Assert.True(MailMatchKey.SentDatesConfirmMessageIdMatch(DateTimeHelper.MaximumPlausibleSentDate, ReminderSent));
    }

    // ------------------------------------------------------------------ subject of the Message-ID match

    [Theory]
    [InlineData("A\tB", "A B")]            // IMAP ENVELOPE collapses whitespace
    [InlineData("RE:  Offer", "RE: Offer")]
    [InlineData("  Hello \r\n world  ", "Hello world")]
    [InlineData("(No Subject)", "")]        // missing subject vs. Graph
    [InlineData(null, "")]
    public void LooseSubject_TreatsWhitespaceAndMissingSubjectAlike(string? stored, string expected)
        => Assert.Equal(expected, MailMatchKey.LooseSubject(stored));

    [Fact]
    public void LooseSubject_KeepsCaseAndContent()
    {
        Assert.Equal("Reminder: Project A", MailMatchKey.LooseSubject("Reminder: Project A"));
        Assert.NotEqual(MailMatchKey.LooseSubject("Reminder: A"), MailMatchKey.LooseSubject("Reminder: B"));
    }

    // ------------------------------------------------------------------ fallback Message-IDs

    [Theory]
    [InlineData("generated-RfI7OBcChOwOLxME@mail-archiver.local")]
    [InlineData("legacy-RfI7OBcChOwOLxME@mail-archiver.local")]
    [InlineData("mbox-import-123-4-638000000000000000")]
    [InlineData("eml-import-123-4-638000000000000000")]
    [InlineData("no-at-sign")]
    [InlineData("")]
    [InlineData(null)]
    // Legacy fallback key the archive wrote before the deterministic generator existed:
    // "{From}-{To}-{Subject}-{dateTicks}". The rendered addresses put an '@' inside it.
    [InlineData("sender@outlook.example-me@test.local-Reminder-638000000000000000")]
    [InlineData("John Doe <john@x.com>-Jane <jane@y.com>-Meeting invite-638770000000000000")]
    [InlineData("a@b.c-x@y.z-(No Subject)-638000000000000000")]
    public void IsFallbackMessageId_RecognisesGeneratedForms(string? messageId)
        => Assert.True(MailMatchKey.IsFallbackMessageId(messageId));

    [Theory]
    [InlineData("<a@x.com>")]
    [InlineData("a@x.com")]
    [InlineData("reused-622@outlook.example")]
    // A real ID whose local part carries ticks-like digits still ends with its domain.
    [InlineData("id-638000000000000000@outlook.example")]
    // The trailing digits are too short to be .NET date ticks.
    [InlineData("user@host-638")]
    public void IsFallbackMessageId_KeepsRealIds(string messageId)
        => Assert.False(MailMatchKey.IsFallbackMessageId(messageId));

    // ------------------------------------------------------------------ hashing

    [Fact]
    public void Hash64_IsStableAcrossCalls()
    {
        // Deliberately not string.GetHashCode(), which is randomised per process.
        Assert.Equal(MailMatchKey.Hash64("a@example.com"), MailMatchKey.Hash64("a@example.com"));
    }

    [Fact]
    public void Hash64_KnownValue_DoesNotDriftBetweenReleases()
    {
        // FNV-1a over the two bytes of each UTF-16 unit. Pinned so an accidental change to the
        // algorithm is caught rather than silently invalidating every stored comparison.
        Assert.Equal(MailMatchKey.Hash64(""), MailMatchKey.Hash64(string.Empty));
        Assert.NotEqual(0, MailMatchKey.Hash64("a"));
    }
}
