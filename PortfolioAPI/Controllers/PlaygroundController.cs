using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PortfolioAPI.Models;

namespace PortfolioAPI.Controllers
{
    /// <summary>
    /// Safe, non-destructive endpoints for recruiters and engineers to test rate limiting and validation live.
    /// </summary>
    [ApiController]
    [Route("api/playground")]
    [EnableRateLimiting("playgroundPolicy")]
    public class PlaygroundController : ControllerBase
    {
        [HttpGet("ping")]
        public IActionResult Ping()
        {
            var sw = Stopwatch.StartNew();
            var traceId = HttpContext.TraceIdentifier;
            sw.Stop();

            return Ok(new
            {
                ok = true,
                endpoint = "GET /api/playground/ping",
                traceId,
                handlerElapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 3),
                policy = "6 requests / 30s fixed window",
                timestampUtc = DateTime.UtcNow
            });
        }

        [HttpPost("validate")]
        public IActionResult DryRunValidate([FromBody] ContactMessageDto dto)
        {
            var (isValid, name, email, message, errorResult) = ContactValidationHelper.ValidateAndTrim(dto);
            if (!isValid && errorResult != null)
            {
                return errorResult;
            }

            return Ok(new
            {
                valid = true,
                mode = "dry-run (no database write, no email sent)",
                sanitizedPreview = new
                {
                    name = WebUtility.HtmlEncode(name),
                    email = WebUtility.HtmlEncode(email),
                    messageHtmlEncoded = WebUtility.HtmlEncode(message),
                    messageLength = message.Length
                },
                checksPassed = new[]
                {
                    "DataAnnotations Required & StringLength",
                    "EmailAddress format validation",
                    "Whitespace trimming & non-empty guards",
                    "HTML entity encoding preview (XSS safe)"
                },
                timestampUtc = DateTime.UtcNow
            });
        }
    }
}
