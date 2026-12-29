namespace MailArchiver.Models
{
    /// <summary>
    /// Audit row for one SMTP transaction target. Written for stored, duplicate, unmapped and
    /// failed deliveries; pruned by the database maintenance service.
    /// </summary>
    public class SmtpDelivery
    {
        public long Id { get; set; }

        public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;

        public string? EnvelopeFrom { get; set; }

        public string EnvelopeTo { get; set; } = string.Empty;

        public string? MessageId { get; set; }

        public long Size { get; set; }

        public int? MailAccountId { get; set; }

        public SmtpDeliveryResult Result { get; set; }

        public string? Detail { get; set; }
    }

    public enum SmtpDeliveryResult
    {
        Stored,
        Duplicate,
        Unmapped,
        Failed
    }
}
