using System.ComponentModel.DataAnnotations;

namespace PortfolioAPI.Models
{
    public class ContactMessageDto
    {
        [Required(ErrorMessage = "Please enter your name.")]
        [StringLength(100, ErrorMessage = "Name cannot exceed 100 characters.")]
        public string Name { get; set; }

        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        public string Email { get; set; }

        [Required(ErrorMessage = "Please write a message before sending.")]
        [StringLength(1000, MinimumLength = 10,
        ErrorMessage = "Short messages are not allowed. Please write at least 10 characters.")]
        public string Message { get; set; }
    }
}
