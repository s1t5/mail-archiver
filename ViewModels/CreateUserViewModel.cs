using System.ComponentModel.DataAnnotations;

namespace MailArchiver.Models.ViewModels
{
    public class CreateUserViewModel
    {
        [Required]
        [StringLength(50)]
        public string Username { get; set; } = string.Empty;
        
        [Required]
        [StringLength(100)]
        public string Email { get; set; } = string.Empty;
        
        [Required]
        public bool IsAdmin { get; set; } = false;
        
        public bool IsSelfManager { get; set; } = false;
        
        public bool IsActive { get; set; } = true;
    }
}
