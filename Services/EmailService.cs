using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MK.Pharmacy.Models;

namespace MK.Pharmacy.Services
{
    public class EmailService
    {
        private readonly SmtpSettings _smtpSettings;
        private readonly ILogger<EmailService> _logger;

        public EmailService(IOptions<SmtpSettings> smtpSettings, ILogger<EmailService> logger)
        {
            _smtpSettings = smtpSettings.Value;
            _logger = logger;
        }

        public async Task SendEmailAsync(string toEmail, string subject, string body)
        {
            try
            {
                using (var client = new SmtpClient(_smtpSettings.Host, _smtpSettings.Port))
                {
                    client.UseDefaultCredentials = false; // Important for Gmail
                    client.Credentials = new NetworkCredential(_smtpSettings.User, _smtpSettings.Pass);
                    client.EnableSsl = true;
                    client.DeliveryMethod = SmtpDeliveryMethod.Network;

                    var styledBody = GetEmailTemplate(subject, body);

                    var mailMessage = new MailMessage
                    {
                        From = new MailAddress(_smtpSettings.User, "MK.Pharmacy Support"),
                        Subject = subject,
                        Body = styledBody,
                        IsBodyHtml = true
                    };

                    mailMessage.To.Add(toEmail);

                    _logger.LogInformation("Sending email to {Email} with subject {Subject}", toEmail, subject);
                    await client.SendMailAsync(mailMessage);
                    _logger.LogInformation("Email sent successfully.");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send email to {Email}", toEmail);
                throw; // Rethrow to let controller handle/display error if needed
            }
        }

        private string GetEmailTemplate(string title, string content)
        {
            var brandColor = "#399c9e";
            var textColor = "#1f3b2f";
            var mutedColor = "#6c757d";
            var backgroundColor = "#f8f9fa";

            return $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
    <title>{title}</title>
    <style>
        body {{ margin: 0; padding: 0; font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; background-color: {backgroundColor}; }}
        .wrapper {{ width: 100%; table-layout: fixed; background-color: {backgroundColor}; padding-bottom: 40px; }}
        .header {{ background-color: {brandColor}; padding: 30px; text-align: center; }}
        .header h1 {{ color: #ffffff; margin: 0; font-size: 24px; font-weight: 700; letter-spacing: 1px; }}
        .content {{ background-color: #ffffff; margin: 0 auto; max-width: 600px; padding: 40px 30px; border-radius: 8px; box-shadow: 0 4px 6px rgba(0,0,0,0.05); color: {textColor}; font-size: 16px; line-height: 1.6; }}
        .footer {{ text-align: center; padding: 20px; font-size: 12px; color: {mutedColor}; }}
        a {{ color: {brandColor}; text-decoration: none; font-weight: 600; }}
        .btn {{ display: inline-block; padding: 12px 24px; background-color: {brandColor}; color: #ffffff !important; text-decoration: none; border-radius: 6px; font-weight: 600; margin-top: 20px; }}
    </style>
</head>
<body>
    <div class='wrapper'>
        <div style='max-width: 600px; margin: 0 auto;'>
            <div class='header' style='border-radius: 8px 8px 0 0;'>
                <h1>MK.Pharmacy</h1>
            </div>
            <div class='content' style='border-radius: 0 0 8px 8px;'>
                {content}
            </div>
            <div class='footer'>
                <p>&copy; {DateTime.Now.Year} MK.Pharmacy. All rights reserved.</p>
                <p>This is an automated message, please do not reply.</p>
            </div>
        </div>
    </div>
</body>
</html>";
        }
    }
}
