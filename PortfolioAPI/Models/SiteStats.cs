namespace PortfolioAPI.Models
{
    /// <summary>
    /// Stores aggregate visitor counts and latest visitor location for the portfolio site.
    /// </summary>
    public class SiteStats
    {
        public int Id { get; set; }

        public long TotalVisits { get; set; }

        public DateTime LastVisitAt { get; set; } = DateTime.UtcNow;

        public string LastVisitorIp { get; set; } = string.Empty;

        public string LastVisitorCity { get; set; } = string.Empty;

        public string LastVisitorCountry { get; set; } = string.Empty;
    }
}
