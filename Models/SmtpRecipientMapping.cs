namespace MailArchiver.Models
{
    /// <summary>
    /// One recipient rule of the SMTP ingest listener. <see cref="Pattern"/> is stored in
    /// lowercase: an exact address such as <c>alice@example.org</c> or a domain rule such as
    /// <c>@example.org</c>.
    /// </summary>
    public class SmtpRecipientMapping
    {
        public int Id { get; set; }

        public string Pattern { get; set; } = string.Empty;

        public SmtpMappingKind Kind { get; set; } = SmtpMappingKind.Account;

        /// <summary>Target account for <see cref="SmtpMappingKind.Account"/>; optional fallback for HeaderRouting.</summary>
        public int? MailAccountId { get; set; }
        public MailAccount? MailAccount { get; set; }

        /// <summary>Optional user that receives access to an auto-provisioned account.</summary>
        public int? OwnerUserId { get; set; }
        public User? OwnerUser { get; set; }

        public bool IsEnabled { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    public enum SmtpMappingKind
    {
        /// <summary>Deliver the message to the configured account.</summary>
        Account,

        /// <summary>Find the account for the recipient address or create an Import Only account.</summary>
        AutoProvision,

        /// <summary>The recipient is a catch-all address; targets are read from the message headers.</summary>
        HeaderRouting
    }
}
