using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using PortfolioAPI.Models;

namespace PortfolioAPI.Services
{
    public class EmailService
    {
        private readonly SmtpSettings _smtpSettings;
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;

        public EmailService(
            IOptions<SmtpSettings> smtpSettings,
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory)
        {
            _smtpSettings = smtpSettings.Value;
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
        }

        /// <summary>
        /// Sends a styled HTML notification to Amar and a styled HTML acknowledgment to the visitor.
        /// Prefers HTTPS port 443 transports (Webhook / Brevo) on cloud hosts like Render where SMTP ports are blocked.
        /// </summary>
        public async Task SendContactEmailsAsync(string name, string email, string message)
        {
            var ownerRecipient = string.IsNullOrWhiteSpace(_smtpSettings.RecipientEmail)
                ? _smtpSettings.Email
                : _smtpSettings.RecipientEmail;

            var ownerSubject = $"[Portfolio Inquiry] New message from {name}";
            var ownerHtml = BuildOwnerHtml(name, email, message);
            var ownerText = $"New Portfolio Inquiry\n\nFrom: {name} ({email})\n\nMessage:\n{message}";

            var ackSubject = "Thanks for contacting Amar Sharma — Message Received";
            var ackHtml = BuildVisitorHtml(name, message);
            var ackText = $"Hi {name},\n\nThank you for reaching out via my portfolio! I have received your message and will reply shortly.\n\nYour message:\n{message}\n\nBest regards,\nAmar Sharma";

            // 1. HTTPS Webhook transport (e.g., Google Apps Script Web App over port 443)
            var webhookUrl = _configuration["EmailWebhook:Url"];
            if (!string.IsNullOrWhiteSpace(webhookUrl))
            {
                await SendViaWebhookAsync(
                    webhookUrl,
                    _configuration["EmailWebhook:Secret"] ?? string.Empty,
                    ownerRecipient,
                    ownerSubject,
                    ownerHtml,
                    email,
                    ackSubject,
                    ackHtml,
                    name);
                return;
            }

            // 2. Brevo HTTPS REST API transport (port 443)
            var brevoKey = _configuration["Brevo:ApiKey"];
            if (!string.IsNullOrWhiteSpace(brevoKey))
            {
                var senderEmail = _configuration["Brevo:SenderEmail"] ?? _smtpSettings.Email;
                await SendViaBrevoAsync(brevoKey, senderEmail, ownerRecipient, ownerSubject, ownerHtml, email, name);
                await SendViaBrevoAsync(brevoKey, senderEmail, email, ackSubject, ackHtml, ownerRecipient, "Amar Sharma");
                return;
            }

            // 3. Fallback: SMTP (for local development; 8s timeout prevents 2-minute hangs)
            await SendViaSmtpAsync(ownerRecipient, name, email, ownerSubject, ownerHtml, ownerText, ackSubject, ackHtml, ackText);
        }

        private async Task SendViaWebhookAsync(
            string webhookUrl,
            string secret,
            string ownerEmail,
            string ownerSubject,
            string ownerHtml,
            string visitorEmail,
            string ackSubject,
            string ackHtml,
            string visitorName)
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(10);

            var payload = new
            {
                secret,
                ownerEmail,
                ownerSubject,
                ownerHtml,
                visitorEmail,
                visitorName,
                ackSubject,
                ackHtml
            };

            using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var response = await client.PostAsync(webhookUrl, content);
            response.EnsureSuccessStatusCode();
        }

        private async Task SendViaBrevoAsync(
            string apiKey,
            string senderEmail,
            string toEmail,
            string subject,
            string htmlContent,
            string replyToEmail,
            string replyToName)
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(10);

            var payload = new
            {
                sender = new { name = "Amar Sharma Portfolio", email = senderEmail },
                to = new[] { new { email = toEmail } },
                replyTo = new { email = replyToEmail, name = replyToName },
                subject,
                htmlContent
            };

            using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            req.Headers.Add("api-key", apiKey);
            req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            using var response = await client.SendAsync(req);
            response.EnsureSuccessStatusCode();
        }

        private async Task SendViaSmtpAsync(
            string ownerRecipient,
            string visitorName,
            string visitorEmail,
            string ownerSubject,
            string ownerHtml,
            string ownerText,
            string ackSubject,
            string ackHtml,
            string ackText)
        {
            var ownerMime = new MimeMessage();
            ownerMime.From.Add(new MailboxAddress("Portfolio Notification", _smtpSettings.Email));
            ownerMime.To.Add(new MailboxAddress("Amar Sharma", ownerRecipient));
            ownerMime.ReplyTo.Add(new MailboxAddress(visitorName, visitorEmail));
            ownerMime.Subject = ownerSubject;
            ownerMime.Body = new BodyBuilder { TextBody = ownerText, HtmlBody = ownerHtml }.ToMessageBody();

            var ackMime = new MimeMessage();
            ackMime.From.Add(new MailboxAddress("Amar Sharma", _smtpSettings.Email));
            ackMime.To.Add(new MailboxAddress(visitorName, visitorEmail));
            if (!string.IsNullOrWhiteSpace(_smtpSettings.RecipientEmail))
            {
                ackMime.ReplyTo.Add(new MailboxAddress("Amar Sharma", _smtpSettings.RecipientEmail));
            }
            ackMime.Subject = ackSubject;
            ackMime.Body = new BodyBuilder { TextBody = ackText, HtmlBody = ackHtml }.ToMessageBody();

            using var client = new SmtpClient();
            client.Timeout = 8000;
            await client.ConnectAsync(_smtpSettings.Host, _smtpSettings.Port, SecureSocketOptions.StartTls);
            await client.AuthenticateAsync(_smtpSettings.Email, _smtpSettings.Password);
            await client.SendAsync(ownerMime);
            await client.SendAsync(ackMime);
            await client.DisconnectAsync(true);
        }

        private static string BuildOwnerHtml(string name, string email, string message)
        {
            var safeName = WebUtility.HtmlEncode(name);
            var safeEmail = WebUtility.HtmlEncode(email);
            var safeMessage = WebUtility.HtmlEncode(message).Replace("\n", "<br/>");
            var timestamp = DateTime.UtcNow.ToString("dd MMM yyyy, HH:mm 'UTC'");

            return $@"
<!DOCTYPE html>
<html>
<body style=""margin:0;padding:0;background:#FAF1E6;font-family:Arial,Helvetica,sans-serif;color:#1E2923;"">
  <table width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""padding:28px 14px;background:#FAF1E6;"">
    <tr>
      <td align=""center"">
        <table width=""600"" cellpadding=""0"" cellspacing=""0"" style=""max-width:600px;width:100%;background:#FDFAF6;border:1px solid #D5E3D0;border-radius:14px;overflow:hidden;"">
          <tr>
            <td style=""padding:24px 28px;background:#99BC85;color:#1E2923;"">
              <div style=""font-size:12px;font-weight:700;letter-spacing:1.5px;text-transform:uppercase;color:#1E2923;"">Portfolio Alert</div>
              <h1 style=""margin:6px 0 0;font-size:22px;color:#1E2923;"">New Contact Message Received</h1>
            </td>
          </tr>
          <tr>
            <td style=""padding:24px 28px;"">
              <table width=""100%"" cellpadding=""8"" cellspacing=""0"" style=""background:#E4EFE7;border-radius:10px;border:1px solid #C8DAC9;margin-bottom:18px;"">
                <tr>
                  <td style=""color:#4A5D52;font-size:13px;width:110px;"">Visitor</td>
                  <td style=""color:#1E2923;font-size:14px;font-weight:700;"">{safeName}</td>
                </tr>
                <tr>
                  <td style=""color:#4A5D52;font-size:13px;"">Email</td>
                  <td style=""color:#3E6B38;font-size:14px;font-weight:600;"">{safeEmail}</td>
                </tr>
                <tr>
                  <td style=""color:#4A5D52;font-size:13px;"">Received</td>
                  <td style=""color:#3B4D42;font-size:13px;"">{timestamp}</td>
                </tr>
              </table>

              <div style=""font-size:13px;color:#4A5D52;margin-bottom:8px;text-transform:uppercase;letter-spacing:1px;"">Message</div>
              <div style=""background:#FAF1E6;border-left:4px solid #99BC85;padding:16px;border-radius:8px;color:#1E2923;font-size:14px;line-height:1.6;"">
                {safeMessage}
              </div>

              <div style=""margin-top:24px;text-align:center;"">
                <a href=""mailto:{safeEmail}?subject=Re:%20Your%20Portfolio%20Inquiry"" style=""display:inline-block;padding:12px 24px;background:#4A6F3D;color:#FDFAF6;font-weight:700;text-decoration:none;border-radius:8px;font-size:14px;"">
                  Reply to {safeName}
                </a>
              </div>
            </td>
          </tr>
          <tr>
            <td style=""padding:14px 28px;background:#E4EFE7;color:#4A5D52;font-size:12px;text-align:center;"">
              Saved to Neon PostgreSQL • Amar Sharma Portfolio API
            </td>
          </tr>
        </table>
      </td>
    </tr>
  </table>
</body>
</html>";
        }

        private static string BuildVisitorHtml(string name, string message)
        {
            var safeName = WebUtility.HtmlEncode(name);
            var safeMessage = WebUtility.HtmlEncode(message).Replace("\n", "<br/>");

            return $@"
<!DOCTYPE html>
<html>
<body style=""margin:0;padding:0;background:#FAF1E6;font-family:Arial,Helvetica,sans-serif;color:#1E2923;"">
  <table width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""padding:28px 14px;background:#FAF1E6;"">
    <tr>
      <td align=""center"">
        <table width=""600"" cellpadding=""0"" cellspacing=""0"" style=""max-width:600px;width:100%;background:#FDFAF6;border:1px solid #D5E3D0;border-radius:14px;overflow:hidden;"">
          <tr>
            <td style=""padding:26px 28px;background:#E4EFE7;border-bottom:3px solid #99BC85;"">
              <div style=""display:inline-block;padding:4px 12px;border-radius:14px;background:#99BC85;color:#1E2923;font-size:11px;font-weight:700;letter-spacing:1px;"">
                MESSAGE CONFIRMED
              </div>
              <h1 style=""margin:12px 0 4px;font-size:22px;color:#1E2923;"">Thank you, {safeName}!</h1>
              <p style=""margin:0;color:#3B4D42;font-size:14px;"">
                Your message has been delivered to Amar Sharma (Berlin, Germany).
              </p>
            </td>
          </tr>
          <tr>
            <td style=""padding:24px 28px;"">
              <p style=""margin:0 0 16px;font-size:14px;line-height:1.6;color:#3B4D42;"">
                I appreciate you reaching out. I review all messages personally and typically respond within 24 hours.
              </p>

              <div style=""background:#E4EFE7;border:1px solid #C8DAC9;border-radius:10px;padding:14px 16px;margin-bottom:20px;"">
                <div style=""font-size:12px;color:#3E6B38;font-weight:700;margin-bottom:8px;"">QUICK PROFILE SNAPSHOT</div>
                <div style=""font-size:13px;color:#1E2923;line-height:1.6;"">
                  • <strong>Role:</strong> Full Stack .NET &amp; Angular Engineer (3.5+ yrs)<br/>
                  • <strong>Stack:</strong> C#, ASP.NET Core, Angular 14+, SQL Server, Azure, Docker<br/>
                  • <strong>Work Rights:</strong> German Chancenkarte (Available Immediately • 2-Week Trial Allowed)
                </div>
              </div>

              <div style=""font-size:12px;color:#4A5D52;margin-bottom:6px;text-transform:uppercase;letter-spacing:1px;"">Copy of Your Message</div>
              <div style=""background:#FAF1E6;border-left:4px solid #99BC85;padding:14px 16px;border-radius:8px;color:#1E2923;font-size:13px;line-height:1.6;"">
                {safeMessage}
              </div>

              <div style=""margin-top:24px;text-align:center;"">
                <a href=""https://www.linkedin.com/in/amar-sharma-software-engineer/"" style=""display:inline-block;margin:4px 6px;padding:10px 18px;background:#4A6F3D;color:#FDFAF6;font-weight:700;text-decoration:none;border-radius:8px;font-size:13px;"">
                  LinkedIn Profile
                </a>
                <a href=""https://github.com/innocentamar"" style=""display:inline-block;margin:4px 6px;padding:10px 18px;background:#E4EFE7;border:1px solid #99BC85;color:#1E2923;font-weight:700;text-decoration:none;border-radius:8px;font-size:13px;"">
                  GitHub Repositories
                </a>
              </div>
            </td>
          </tr>
          <tr>
            <td style=""padding:14px 28px;background:#E4EFE7;color:#4A5D52;font-size:12px;text-align:center;"">
              Amar Sharma • 13407 Berlin, Germany • amarsharma.de@gmail.com
            </td>
          </tr>
        </table>
      </td>
    </tr>
  </table>
</body>
</html>";
        }
    }
}
