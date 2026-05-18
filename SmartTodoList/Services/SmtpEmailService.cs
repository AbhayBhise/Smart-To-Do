using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;
using SmartTodoList.Models;

namespace SmartTodoList.Services
{
    public class SmtpEmailService : IEmailService
    {
        private readonly EmailSettings _settings;
        private readonly ILogger<SmtpEmailService> _logger;
        private readonly IEmailDiagnosticsStore _diagnosticsStore;

        public SmtpEmailService(IOptions<EmailSettings> settings, ILogger<SmtpEmailService> logger, IEmailDiagnosticsStore diagnosticsStore)
        {
            _settings = settings.Value;
            _logger = logger;
            _diagnosticsStore = diagnosticsStore;
        }

        public async Task SendEmailAsync(string to, string subject, string body)
        {
            var log = new SentEmailLog
            {
                To = to,
                Subject = subject,
                Body = body,
                SentAt = DateTime.UtcNow
            };

            // If settings are missing, just log to console (Development fallback)
            if (string.IsNullOrEmpty(_settings.SmtpServer))
            {
                _logger.LogWarning("SMTP Server not configured. Email to {To} suppressed. Subject: {Subject}", to, subject);
                _logger.LogInformation("EMAIL BODY: {Body}", body);

                log.IsSmtpSent = false;
                log.ErrorMessage = "SMTP Server not configured (Logger Fallback Mode)";
                _diagnosticsStore.AddLog(log);
                return;
            }

            try
            {
                using var client = new SmtpClient(_settings.SmtpServer, _settings.SmtpPort)
                {
                    Credentials = new NetworkCredential(_settings.SmtpUsername, _settings.SmtpPassword),
                    EnableSsl = _settings.EnableSsl,
                    Timeout = 10000
                };

                var mailMessage = new MailMessage
                {
                    From = new MailAddress(_settings.SenderEmail, _settings.SenderName),
                    Subject = subject,
                    Body = body,
                    IsBodyHtml = true
                };

                mailMessage.To.Add(to);

                await client.SendMailAsync(mailMessage);
                _logger.LogInformation("Email sent successfully to {To}", to);

                log.IsSmtpSent = true;
                _diagnosticsStore.AddLog(log);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send email to {To}", to);
                
                log.IsSmtpSent = false;
                log.ErrorMessage = ex.Message;
                _diagnosticsStore.AddLog(log);
            }
        }
    }
}
