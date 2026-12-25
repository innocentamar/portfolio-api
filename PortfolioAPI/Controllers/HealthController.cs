using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.AspNetCore.Mvc;
using PortfolioAPI.Data;

namespace PortfolioAPI.Controllers
{
    /// <summary>
    /// Exposes API health status along with live Neon PostgreSQL and runtime telemetry.
    /// </summary>
    [ApiController]
    [Route("api/health")]
    public class HealthController : ControllerBase
    {
        private static readonly DateTime ProcessStartedAtUtc = DateTime.UtcNow;

        private readonly AppDbContext _context;
        private readonly IHostEnvironment _environment;
        private readonly IConfiguration _configuration;

        public HealthController(
            AppDbContext context,
            IHostEnvironment environment,
            IConfiguration configuration)
        {
            _context = context;
            _environment = environment;
            _configuration = configuration;
        }

        [HttpGet]
        public async Task<IActionResult> Check()
        {
            var sw = Stopwatch.StartNew();
            bool dbConnected;
            try
            {
                dbConnected = await _context.Database.CanConnectAsync();
            }
            catch
            {
                dbConnected = false;
            }
            sw.Stop();

            var transport = !string.IsNullOrWhiteSpace(_configuration["EmailWebhook:Url"])
                ? "HTTPS Webhook (Port 443)"
                : !string.IsNullOrWhiteSpace(_configuration["Brevo:ApiKey"])
                    ? "Brevo REST API (Port 443)"
                    : "SMTP (Local Dev)";

            return Ok(new
            {
                status = "Online",
                serverTime = DateTime.UtcNow,
                runtime = RuntimeInformation.FrameworkDescription,
                environment = _environment.EnvironmentName,
                uptimeSeconds = Math.Round((DateTime.UtcNow - ProcessStartedAtUtc).TotalSeconds, 1),
                database = new
                {
                    connected = dbConnected,
                    provider = "Neon PostgreSQL",
                    latencyMs = Math.Round(sw.Elapsed.TotalMilliseconds, 1)
                },
                rateLimiting = new
                {
                    contactPolicy = "5 req / 60s",
                    visitorPolicy = "30 req / 60s",
                    playgroundPolicy = "6 req / 30s"
                },
                emailTransport = transport
            });
        }
    }
}
