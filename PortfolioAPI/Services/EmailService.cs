using MimeKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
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

        public async Task SendEmail(string name, string email, string message)
        {
            var emailMessage = new MimeMessage();

            emailMessage.From.Add(new MailboxAddress("Portfolio", _smtpSettings.Email));
            emailMessage.To.Add(new MailboxAddress("Amar", _smtpSettings.Email));

            emailMessage.Subject = "New Portfolio Contact Message";

            emailMessage.Body = new TextPart("plain")
            {
                Text = $"Name: {name}\nEmail: {email}\nMessage: {message}"
            };

            using var client = new SmtpClient();

            await client.ConnectAsync(_smtpSettings.Host, _smtpSettings.Port, SecureSocketOptions.StartTls);

            await client.AuthenticateAsync(_smtpSettings.Email, _smtpSettings.Password);

            await client.SendAsync(emailMessage);

            await client.DisconnectAsync(true);
        }
    }
}