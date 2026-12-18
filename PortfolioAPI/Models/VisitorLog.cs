namespace PortfolioAPI.Models
{
    /// <summary>
    /// Logs individual visitor sessions with masked IP and resolved city/country.
    /// </summary>
    public class VisitorLog
    {
        public int Id { get; set; }

        public string MaskedIp { get; set; } = string.Empty;

        public string City { get; set; } = string.Empty;

        public string Country { get; set; } = string.Empty;

        public DateTime VisitedAt { get; set; } = DateTime.UtcNow;
    }
}
