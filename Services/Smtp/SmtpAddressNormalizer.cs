using MimeKit;

namespace MailArchiver.Services.Smtp
{
    /// <summary>Normalizes SMTP addresses and mapping patterns to lowercase.</summary>
    public static class SmtpAddressNormalizer
    {
        /// <summary>
        /// Parses and lowercases an address. Accepts a bare address or a full mailbox form
        /// such as <c>Name &lt;user@example.org&gt;</c>. Returns null for empty input.
        /// </summary>
        public static string? Normalize(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }

            var value = raw.Trim();
            if (MailboxAddress.TryParse(value, out var mailbox) && !string.IsNullOrWhiteSpace(mailbox.Address))
            {
                value = mailbox.Address;
            }

            value = value.Trim().Trim('<', '>').Trim().ToLowerInvariant();
            return value.Length == 0 ? null : value;
        }

        /// <summary>
        /// Normalizes a mapping pattern: an exact address or a domain rule starting with
        /// <c>@</c>. Returns null when the pattern is not usable.
        /// </summary>
        public static string? NormalizePattern(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }

            var value = raw.Trim();
            if (value.StartsWith('@'))
            {
                var domain = value[1..].Trim().ToLowerInvariant();
                return domain.Length == 0 || domain.Contains('@') ? null : "@" + domain;
            }

            var address = Normalize(value);
            if (address == null || !address.Contains('@') || address.StartsWith('@') || address.EndsWith('@'))
            {
                return null;
            }

            return address;
        }
    }
}
