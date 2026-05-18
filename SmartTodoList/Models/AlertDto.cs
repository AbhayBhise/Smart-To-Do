using System;

namespace SmartTodoList.Models
{
    public class AlertDto
    {
        public string Id { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty; // "task" | "event"
        public string Severity { get; set; } = "info";    // "info" | "warning" | "error"
        public string Title { get; set; } = string.Empty;
        public DateTime TriggerAtUtc { get; set; }
    }
}
