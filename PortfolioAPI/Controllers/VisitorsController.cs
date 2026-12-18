using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using PortfolioAPI.Data;
using PortfolioAPI.Models;

namespace PortfolioAPI.Controllers
{
    /// <summary>
    /// Tracks live portfolio visitor counts along with country-level breakdowns.
    /// </summary>
    [ApiController]
    [Route("api/visitors")]
    public class VisitorsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<VisitorsController> _logger;

        public VisitorsController(
            AppDbContext context,
            IHttpClientFactory httpClientFactory,
            ILogger<VisitorsController> logger)
        {
            _context = context;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> GetCount()
        {
            return Ok(await BuildVisitorSummaryAsync());
        }

        [HttpPost("hit")]
        [EnableRateLimiting("visitorPolicy")]
        public async Task<IActionResult> RecordHit()
        {
            var now = DateTime.UtcNow;
            var rawIp = ExtractClientIp();
            var (city, country, resolvedIp) = await ResolveGeoLocationAsync(rawIp);
            var maskedIp = MaskIpAddress(resolvedIp);

            // Atomic upsert increments TotalVisits and updates latest geo info
            await _context.Database.ExecuteSqlInterpolatedAsync($@"
                INSERT INTO ""SiteStats"" (""Id"", ""TotalVisits"", ""LastVisitAt"", ""LastVisitorIp"", ""LastVisitorCity"", ""LastVisitorCountry"")
                VALUES (1, 1, {now}, {maskedIp}, {city}, {country})
                ON CONFLICT (""Id"") DO UPDATE
                SET ""TotalVisits"" = ""SiteStats"".""TotalVisits"" + 1,
                    ""LastVisitAt"" = EXCLUDED.""LastVisitAt"",
                    ""LastVisitorIp"" = EXCLUDED.""LastVisitorIp"",
                    ""LastVisitorCity"" = EXCLUDED.""LastVisitorCity"",
                    ""LastVisitorCountry"" = EXCLUDED.""LastVisitorCountry"";
            ");

            _context.VisitorLogs.Add(new VisitorLog
            {
                MaskedIp = maskedIp,
                City = city,
                Country = string.IsNullOrWhiteSpace(country) ? "Unknown" : country,
                VisitedAt = now
            });
            await _context.SaveChangesAsync();

            return Ok(await BuildVisitorSummaryAsync());
        }

        private async Task<object> BuildVisitorSummaryAsync()
        {
            var stats = await _context.SiteStats
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == 1);

            var countries = await _context.VisitorLogs
                .AsNoTracking()
                .GroupBy(v => string.IsNullOrWhiteSpace(v.Country) ? "Unknown" : v.Country)
                .Select(g => new
                {
                    country = g.Key,
                    count = g.Count()
                })
                .OrderByDescending(x => x.count)
                .ThenBy(x => x.country)
                .ToListAsync();

            return new
            {
                totalVisits = stats?.TotalVisits ?? 0,
                lastVisitAt = stats?.LastVisitAt,
                city = stats?.LastVisitorCity ?? string.Empty,
                country = stats?.LastVisitorCountry ?? string.Empty,
                countries
            };
        }

        private string ExtractClientIp()
        {
            var forwarded = Request.Headers["X-Forwarded-For"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(forwarded))
            {
                var first = forwarded.Split(',', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();
                if (!string.IsNullOrWhiteSpace(first))
                {
                    return first;
                }
            }

            return HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";
        }

        private static bool IsLocalOrPrivateIp(string ipString)
        {
            if (!IPAddress.TryParse(ipString, out var ip))
            {
                return true;
            }

            if (IPAddress.IsLoopback(ip))
            {
                return true;
            }

            if (ip.IsIPv4MappedToIPv6)
            {
                ip = ip.MapToIPv4();
            }

            if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
            {
                var bytes = ip.GetAddressBytes();
                return bytes[0] == 10
                    || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                    || (bytes[0] == 192 && bytes[1] == 168)
                    || bytes[0] == 127;
            }

            return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal;
        }

        private async Task<(string City, string Country, string PublicOrClientIp)> ResolveGeoLocationAsync(string rawIp)
        {
            try
            {
                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(2);

                var url = IsLocalOrPrivateIp(rawIp)
                    ? "http://ip-api.com/json/?fields=status,country,city,query"
                    : $"http://ip-api.com/json/{Uri.EscapeDataString(rawIp)}?fields=status,country,city,query";

                using var response = await client.GetAsync(url);
                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(json);
                    var root = doc.RootElement;

                    if (root.TryGetProperty("status", out var statusProp) &&
                        statusProp.GetString() == "success")
                    {
                        var city = root.TryGetProperty("city", out var cProp) ? (cProp.GetString() ?? string.Empty) : string.Empty;
                        var country = root.TryGetProperty("country", out var coProp) ? (coProp.GetString() ?? string.Empty) : string.Empty;
                        var queryIp = root.TryGetProperty("query", out var qProp) ? (qProp.GetString() ?? rawIp) : rawIp;

                        if (!string.IsNullOrWhiteSpace(city) || !string.IsNullOrWhiteSpace(country))
                        {
                            return (city, country, queryIp);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "GeoIP lookup failed; falling back to local label.");
            }

            return ("Berlin", "Germany", rawIp);
        }

        private static string MaskIpAddress(string ipString)
        {
            if (IPAddress.TryParse(ipString, out var ip))
            {
                if (ip.IsIPv4MappedToIPv6)
                {
                    ip = ip.MapToIPv4();
                }

                if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                {
                    var parts = ip.ToString().Split('.');
                    if (parts.Length == 4)
                    {
                        return $"{parts[0]}.{parts[1]}.*.*";
                    }
                }
                else
                {
                    var segments = ip.ToString().Split(':');
                    if (segments.Length >= 2)
                    {
                        return $"{segments[0]}:{segments[1]}:*:*";
                    }
                }
            }

            return "127.0.*.*";
        }
    }
}
