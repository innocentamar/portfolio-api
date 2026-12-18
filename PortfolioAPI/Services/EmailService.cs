using System.Net;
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

        public EmailService(IOptions<SmtpSettings> smtpSettings)
        {
            _smtpSettings = smtpSettings.Value;
        }

        /// <summary>
        /// Sends a styled HTML notification to Amar and a styled HTML acknowledgment to the visitor.
        /// </summary>
        public async Task SendContactEmailsAsync(string name, string email, string message)
        {
            var ownerRecipient = string.IsNullOrWhiteSpace(_smtpSettings.RecipientEmail)
                ? _smtpSettings.Email
                : _smtpSettings.RecipientEmail;

            var ownerMessage = BuildOwnerNotificationEmail(name, email, message, ownerRecipient);
            var ackMessage = BuildVisitorAcknowledgmentEmail(name, email, message);

            using var client = new SmtpClient();
            await client.ConnectAsync(_smtpSettings.Host, _smtpSettings.Port, SecureSocketOptions.StartTls);
            await client.AuthenticateAsync(_smtpSettings.Email, _smtpSettings.Password);

            await client.SendAsync(ownerMessage);
            await client.SendAsync(ackMessage);

            await client.DisconnectAsync(true);
        }

        private MimeMessage BuildOwnerNotificationEmail(string name, string email, string message, string ownerRecipient)
        {
            var safeName = WebUtility.HtmlEncode(name);
            var safeEmail = WebUtility.HtmlEncode(email);
            var safeMessage = WebUtility.HtmlEncode(message).Replace("\n", "<br/>");
            var timestamp = DateTime.UtcNow.ToString("dd MMM yyyy, HH:mm 'UTC'");

            var mime = new MimeMessage();
            mime.From.Add(new MailboxAddress("Portfolio Notification", _smtpSettings.Email));
            mime.To.Add(new MailboxAddress("Amar Sharma", ownerRecipient));
            mime.ReplyTo.Add(new MailboxAddress(name, email));
            mime.Subject = $"[Portfolio Inquiry] New message from {name}";

            var builder = new BodyBuilder
            {
                TextBody = $"New Portfolio Inquiry\n\nFrom: {name} ({email})\nTime: {timestamp}\n\nMessage:\n{message}",
                HtmlBody = $@"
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
              Saved to PostgreSQL (portfolio_db) • Amar Sharma Portfolio API
            </td>
          </tr>
        </table>
      </td>
    </tr>
  </table>
</body>
</html>"
            };

            mime.Body = builder.ToMessageBody();
            return mime;
        }

        private MimeMessage BuildVisitorAcknowledgmentEmail(string name, string email, string message)
        {
            var safeName = WebUtility.HtmlEncode(name);
            var safeMessage = WebUtility.HtmlEncode(message).Replace("\n", "<br/>");

            var mime = new MimeMessage();
            mime.From.Add(new MailboxAddress("Amar Sharma", _smtpSettings.Email));
            mime.To.Add(new MailboxAddress(name, email));
            if (!string.IsNullOrWhiteSpace(_smtpSettings.RecipientEmail))
            {
                mime.ReplyTo.Add(new MailboxAddress("Amar Sharma", _smtpSettings.RecipientEmail));
            }
            mime.Subject = "Thanks for contacting Amar Sharma — Message Received";

            var builder = new BodyBuilder
            {
                TextBody = $"Hi {name},\n\nThank you for reaching out via my portfolio! I have received your message and will reply shortly.\n\nYour message:\n{message}\n\nBest regards,\nAmar Sharma\nFull Stack .NET & Angular Engineer | Berlin, Germany\nhttps://www.linkedin.com/in/amar-sharma-software-engineer/",
                HtmlBody = $@"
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
</html>"
            };

            mime.Body = builder.ToMessageBody();
            return mime;
        }
    }
}
