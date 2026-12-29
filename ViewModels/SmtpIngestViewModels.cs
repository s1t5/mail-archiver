using MailArchiver.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MailArchiver.ViewModels
{
    public class SmtpIngestIndexViewModel
    {
        public bool Enabled { get; set; }
        public List<SmtpEndpointOptions> Endpoints { get; set; } = new();
        public SmtpIngestStatusSnapshot Status { get; set; } = new();
        public List<SmtpRecipientMapping> Mappings { get; set; } = new();
        public List<SmtpDelivery> Deliveries { get; set; } = new();
        public Dictionary<int, string> AccountNames { get; set; } = new();
        public Dictionary<int, string> OwnerNames { get; set; } = new();
    }

    public class SmtpIngestStatusSnapshot
    {
        public bool IsRunning { get; set; }
        public List<string> Endpoints { get; set; } = new();
        public long Accepted { get; set; }
        public long Stored { get; set; }
        public long Duplicate { get; set; }
        public long Unmapped { get; set; }
        public long Failed { get; set; }
        public DateTime? LastReceivedAt { get; set; }
        public string? LastError { get; set; }
        public DateTime? LastErrorAt { get; set; }
    }

    public class SmtpMappingEditViewModel
    {
        public int Id { get; set; }
        public string Pattern { get; set; } = string.Empty;
        public SmtpMappingKind Kind { get; set; } = SmtpMappingKind.Account;
        public int? MailAccountId { get; set; }
        public int? OwnerUserId { get; set; }
        public bool IsEnabled { get; set; } = true;
        public List<SelectListItem> Accounts { get; set; } = new();
        public List<SelectListItem> Users { get; set; } = new();
    }
}
