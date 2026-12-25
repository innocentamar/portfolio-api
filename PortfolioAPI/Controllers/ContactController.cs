using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PortfolioAPI.Data;
using PortfolioAPI.Models;
using PortfolioAPI.Services;

namespace PortfolioAPI.Controllers
{
    [ApiController]
    [Route("api/contact")]
    [EnableRateLimiting("contactPolicy")]
    public class ContactController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly EmailService _emailService;
        private readonly ILogger<ContactController> _logger;

        public ContactController(
            AppDbContext context,
            EmailService emailService,
            ILogger<ContactController> logger)
        {
            _context = context;
            _emailService = emailService;
            _logger = logger;
        }

        [HttpPost]
        public async Task<IActionResult> SendMessage([FromBody] ContactMessageDto dto)
        {
            var (isValid, trimmedName, trimmedEmail, trimmedMessage, errorResult) =
                ContactValidationHelper.ValidateAndTrim(dto);

            if (!isValid && errorResult != null)
            {
                return errorResult;
            }

            var message = new ContactMessage
            {
                Name = trimmedName,
                Email = trimmedEmail,
                Message = trimmedMessage,
                CreatedAt = DateTime.UtcNow
            };

            _context.ContactMessages.Add(message);
            await _context.SaveChangesAsync();

            try
            {
                await _emailService.SendContactEmailsAsync(trimmedName, trimmedEmail, trimmedMessage);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Contact message saved to DB (Id {Id}), but SMTP delivery failed.", message.Id);
                return Ok(new
                {
                    message = "Message saved successfully (email notification delayed)",
                    emailSent = false
                });
            }

            return Ok(new
            {
                message = "Message received successfully",
                emailSent = true
            });
        }
    }
}
