using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartTodoList.Models;
using SmartTodoList.Services;

namespace SmartTodoList.Controllers
{
    [Authorize]
    public class DiagnosticsController : Controller
    {
        private readonly IWebHostEnvironment _env;
        private readonly IEmailDiagnosticsStore _diagnosticsStore;
        private readonly IEmailService _emailService;
        private readonly EmailSettings _settings;
        private readonly ILogger<DiagnosticsController> _logger;

        public DiagnosticsController(
            IWebHostEnvironment env,
            IEmailDiagnosticsStore diagnosticsStore,
            IEmailService emailService,
            IOptions<EmailSettings> settings,
            ILogger<DiagnosticsController> logger)
        {
            _env = env;
            _diagnosticsStore = diagnosticsStore;
            _emailService = emailService;
            _settings = settings.Value;
            _logger = logger;
        }

        // GET: /Diagnostics/Email
        [HttpGet]
        public IActionResult Email()
        {
            // 1. Hard environment gate: Never route in Production
            if (!_env.IsDevelopment())
            {
                _logger.LogWarning("Security Alert: Production access attempt blocked for Email Diagnostics from IP: {IP}, User: {User}",
                    HttpContext.Connection.RemoteIpAddress, User.Identity?.Name ?? "Anonymous");
                return NotFound();
            }

            // 2. Set strict security and cache headers
            SetSecurityHeaders();

            // 3. Prepare masked model
            var maskedSettings = new EmailSettings
            {
                SmtpServer = MaskString(_settings.SmtpServer, 3, 3),
                SmtpPort = _settings.SmtpPort,
                SmtpUsername = MaskString(_settings.SmtpUsername, 2, 4),
                SmtpPassword = string.IsNullOrEmpty(_settings.SmtpPassword) ? "Not Configured" : "••••••••",
                SenderEmail = MaskString(_settings.SenderEmail, 2, 4),
                SenderName = _settings.SenderName,
                EnableSsl = _settings.EnableSsl
            };

            ViewBag.Settings = maskedSettings;
            ViewBag.IsSmtpConfigured = !string.IsNullOrEmpty(_settings.SmtpServer);
            
            var logs = _diagnosticsStore.GetLogs();
            return View(logs);
        }

        // POST: /Diagnostics/SendTestEmail
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendTestEmail(string recipientEmail)
        {
            if (!_env.IsDevelopment())
            {
                _logger.LogWarning("Security Alert: Production test email trigger blocked from IP: {IP}, User: {User}",
                    HttpContext.Connection.RemoteIpAddress, User.Identity?.Name ?? "Anonymous");
                return NotFound();
            }

            if (string.IsNullOrEmpty(recipientEmail))
            {
                return BadRequest(new { success = false, message = "Recipient email is required." });
            }

            // 1. Recipient Validation: strictly restrict to logged-in user or sender email to avoid spam abuse
            var currentUserEmail = User.FindFirstValue(ClaimTypes.Email);
            var senderEmail = _settings.SenderEmail;

            if (recipientEmail != currentUserEmail && recipientEmail != senderEmail)
            {
                _logger.LogWarning("Diagnostics Blocked: User {User} attempted to send a test email to unwhitelisted address {Address}.",
                    User.Identity?.Name, recipientEmail);
                return BadRequest(new { success = false, message = "For security, test emails can only be sent to your own logged-in email or the configured sender email." });
            }

            try
            {
                string subject = "Smart Todo List - Diagnostic Test Email";
                string body = $@"
                    <div style='font-family: sans-serif; max-width: 600px; margin: 0 auto; padding: 25px; border: 1px solid rgba(255, 255, 255, 0.08); border-radius: 12px; background-color: #1e1c29; color: #f3effc;'>
                        <div style='text-align: center; margin-bottom: 20px;'>
                            <span style='font-size: 2.5rem;'>⚡</span>
                        </div>
                        <h2 style='color: #aca3ff; text-align: center; margin-top: 0;'>Diagnostic Connection Test</h2>
                        <p style='font-size: 0.95rem; line-height: 1.6;'>Hello developer,</p>
                        <p style='font-size: 0.95rem; line-height: 1.6;'>This is a secure connection test email dispatched from the <strong>Smart Todo List Email Diagnostics Dashboard</strong>.</p>
                        <div style='background: rgba(255,255,255,0.03); border-radius: 8px; padding: 15px; margin: 20px 0; border: 1px dashed rgba(255,255,255,0.1); font-family: monospace; font-size: 0.85rem;'>
                            Timestamp: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC<br/>
                            Triggered By: {User.Identity?.Name}<br/>
                            Status: SMTP Client Active Connection
                        </div>
                        <p style='color: #a4a1b5; font-size: 0.85rem; border-top: 1px solid rgba(255,255,255,0.05); padding-top: 15px; text-align: center;'>
                            Development Sandbox Mode
                        </p>
                    </div>";

                await _emailService.SendEmailAsync(recipientEmail, subject, body);
                
                return Json(new { success = true, message = "Test email processed. Check the timeline below to see details!" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Diagnostics failure sending test email to {To}", recipientEmail);
                return Json(new { success = false, message = $"Failed to dispatch: {ex.Message}" });
            }
        }

        // POST: /Diagnostics/ClearEmailLogs
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ClearEmailLogs()
        {
            if (!_env.IsDevelopment())
            {
                return NotFound();
            }

            _diagnosticsStore.ClearLogs();
            _logger.LogInformation("Diagnostics store logs cleared by developer: {User}", User.Identity?.Name);
            return RedirectToAction(nameof(Email));
        }

        private void SetSecurityHeaders()
        {
            Response.Headers.Append("X-Frame-Options", "DENY");
            Response.Headers.Append("Content-Security-Policy", "default-src 'self'; style-src 'self' 'unsafe-inline'; iframe-src 'self' data:;");
            Response.Headers.Append("Cache-Control", "no-store, no-cache, must-revalidate");
            Response.Headers.Append("Pragma", "no-cache");
            Response.Headers.Append("Expires", "0");
        }

        private string MaskString(string? value, int prefixLength, int suffixLength)
        {
            if (string.IsNullOrEmpty(value)) return "Not Configured";
            if (value.Length <= prefixLength + suffixLength) return "••••••••";

            var prefix = value.Substring(0, prefixLength);
            var suffix = value.Substring(value.Length - suffixLength);
            return $"{prefix}***{suffix}";
        }
    }
}
