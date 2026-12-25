using Microsoft.AspNetCore.Mvc;
using PortfolioAPI.Models;

namespace PortfolioAPI.Models
{
    /// <summary>
    /// Shared trim and length validation for contact submissions and playground dry-runs.
    /// </summary>
    public static class ContactValidationHelper
    {
        public static (bool IsValid, string Name, string Email, string Message, IActionResult? ErrorResult) ValidateAndTrim(ContactMessageDto dto)
        {
            var trimmedName = dto.Name?.Trim() ?? string.Empty;
            var trimmedEmail = dto.Email?.Trim() ?? string.Empty;
            var trimmedMessage = dto.Message?.Trim() ?? string.Empty;

            if (trimmedName.Length < 2)
            {
                return (false, trimmedName, trimmedEmail, trimmedMessage, new BadRequestObjectResult(new
                {
                    errors = new { Name = new[] { "Name must be at least 2 characters." } }
                }));
            }

            if (trimmedMessage.Length < 10)
            {
                return (false, trimmedName, trimmedEmail, trimmedMessage, new BadRequestObjectResult(new
                {
                    errors = new { Message = new[] { "Short messages are not allowed. Please write at least 10 characters." } }
                }));
            }

            return (true, trimmedName, trimmedEmail, trimmedMessage, null);
        }
    }
}
