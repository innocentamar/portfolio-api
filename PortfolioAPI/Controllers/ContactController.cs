using Microsoft.AspNetCore.Mvc;
using PortfolioAPI.Data;
using PortfolioAPI.Models;
using PortfolioAPI.Services;
using Microsoft.AspNetCore.RateLimiting;

namespace PortfolioAPI.Controllers
{
    [ApiController]
    [Route("api/contact")]
    [EnableRateLimiting("contactPolicy")]
    public class ContactController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly EmailService _emailService;

        // Single constructor with dependency injection
        public ContactController(AppDbContext context, EmailService emailService)
        {
            _context = context;
            _emailService = emailService;
        }

        [HttpPost]
        public async Task<IActionResult> SendMessage(ContactMessageDto dto)
        {
            var message = new ContactMessage
            {
                Name = dto.Name,
                Email = dto.Email,
                Message = dto.Message,
                CreatedAt = DateTime.UtcNow
            };
            // Save message to database
            _context.ContactMessages.Add(message);
            await _context.SaveChangesAsync();

            // Send email notification
            await _emailService.SendEmail(dto.Name, dto.Email, dto.Message);

            return Ok(new { message = "Message received successfully" });
        }


        
       
        
    }
}