namespace MailArchiver.Models
{
    /// <summary>
    /// Configuration of the optional SMTP listener that accepts mail pushed by an upstream
    /// MTA (Postfix, Mailcow, ...). Disabled by default; no outbound mail is ever sent.
    /// </summary>
    public class SmtpIngestOptions
    {
        public const string SectionName = "SmtpIngest";

        public bool Enabled { get; set; }

        public List<SmtpEndpointOptions> Endpoints { get; set; } = new();

        public int MaxMessageSizeMb { get; set; } = 100;

        public string DefaultFolder { get; set; } = "INBOX";

        /// <summary>
        /// Accept recipients without a mapping and drop the message after DATA with a 250
        /// response. A rejection after RCPT would make the upstream MTA bounce the BCC copy
        /// to the original sender, which the feature must not do.
        /// </summary>
        public bool AcceptUnknownRecipients { get; set; } = true;

        public bool RequireAuthentication { get; set; }
        public string? Username { get; set; }
        public string? Password { get; set; }

        public int DeliveryLogRetentionDays { get; set; } = 30;
    }

    /// <summary>One listening socket of the SMTP ingest listener.</summary>
    public class SmtpEndpointOptions
    {
        public string Address { get; set; } = "127.0.0.1";
        public int Port { get; set; } = 2525;

        /// <summary>True for implicit TLS (SMTPS). False with a certificate offers STARTTLS.</summary>
        public bool ImplicitTls { get; set; }

        /// <summary>Path to a PFX/PKCS#12 certificate. Without a certificate the port is plain text.</summary>
        public string? CertificatePath { get; set; }
        public string? CertificatePassword { get; set; }
    }
}
