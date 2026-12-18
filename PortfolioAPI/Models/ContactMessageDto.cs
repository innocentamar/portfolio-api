using System.ComponentModel.DataAnnotations;

namespace PortfolioAPI.Models
{
    public class ContactMessageDto
    {
        [Required(ErrorMessage = "Please enter your name.")]
        [StringLength(100, MinimumLength = 2,
            ErrorMessage = "Name must be between 2 and 100 characters.")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        [StringLength(150, ErrorMessage = "Email cannot exceed 150 characters.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please write a message before sending.")]
        [StringLength(1000, MinimumLength = 10,
            ErrorMessage = "Short messages are not allowed. Please write at least 10 characters.")]
        public string Message { get; set; } = string.Empty;
    }
}
