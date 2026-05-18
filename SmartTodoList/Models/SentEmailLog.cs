using System;

namespace SmartTodoList.Models
{
    public class SentEmailLog
    {
        public Guid TraceId { get; set; } = Guid.NewGuid();
        public DateTime SentAt { get; set; } = DateTime.UtcNow;
        public string To { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string? ExtractedResetLink { get; set; }
        public bool IsSmtpSent { get; set; }
        public string? ErrorMessage { get; set; }
    }
}
