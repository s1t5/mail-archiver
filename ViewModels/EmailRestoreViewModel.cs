// Models/ViewModels/EmailRestoreViewModel.cs
using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace MailArchiver.Models.ViewModels
{
    public class EmailRestoreViewModel
    {
        public int EmailId { get; set; }
        
        [Required(ErrorMessage = "Please select a target account")]
        [Display(Name = "Target Account")]
        public int TargetAccountId { get; set; }
        
        [Required(ErrorMessage = "Please enter a target folder")]
        [Display(Name = "Target Folder")]
        public string TargetFolder { get; set; } = "INBOX";
        
        [Display(Name = "Preserve Folder Structure")]
        public bool PreserveFolderStructure { get; set; } = false;
        
        // For dropdown selection
        public List<SelectListItem> AvailableAccounts { get; set; } = new List<SelectListItem>();
        
        // For folder dropdown
        public List<SelectListItem> AvailableFolders { get; set; } = new List<SelectListItem>();
        
        // Return URL of the list view the user came from (preserves search/filter state)
        public string ReturnUrl { get; set; } = string.Empty;

        public string EmailSubject { get; set; } = string.Empty;
        public DateTime EmailDate { get; set; }
        public string EmailSender { get; set; } = string.Empty;
    }
}