namespace MailArchiver.Models.Api;

public class DraftResultDto
{
    public bool Success { get; set; }
    public string? Provider { get; set; }
    public int AccountId { get; set; }
    public string? DraftFolder { get; set; }
    public string? MessageId { get; set; }
    public string? Error { get; set; }
    public List<string> Candidates { get; set; } = new();
}
