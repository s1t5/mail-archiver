using MailArchiver.Models;

namespace MailArchiver.Models.Api;

public class AccessLogDto
{
    public int Id { get; set; }
    public DateTime Timestamp { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public int? EmailId { get; set; }
    public string? EmailSubject { get; set; }
    public string? EmailFrom { get; set; }
    public string? SearchParameters { get; set; }
    public int? MailAccountId { get; set; }
    public string? MailAccountName { get; set; }
    public string? DeletionReason { get; set; }

    public static AccessLogDto FromEntity(AccessLog log, string? mailAccountName)
    {
        return new AccessLogDto
        {
            Id = log.Id,
            Timestamp = log.Timestamp,
            Username = log.Username,
            Type = log.Type.ToString(),
            EmailId = log.EmailId,
            EmailSubject = log.EmailSubject,
            EmailFrom = log.EmailFrom,
            SearchParameters = log.SearchParameters,
            MailAccountId = log.MailAccountId,
            MailAccountName = mailAccountName,
            DeletionReason = log.DeletionReason
        };
    }
}
