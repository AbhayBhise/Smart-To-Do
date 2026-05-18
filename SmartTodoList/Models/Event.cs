using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace SmartTodoList.Models
{
    public class Event
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        [StringLength(255)]
        public string Name { get; set; } = string.Empty;

        [DataType(DataType.MultilineText)]
        public string? Description { get; set; }

        [Required]
        [DataType(DataType.DateTime)]
        public DateTime Date { get; set; }

        [StringLength(100)]
        public string Category { get; set; } = "General";

        [StringLength(7)]
        public string ColorHex { get; set; } = "#FFD700";

        [ValidateNever]
        public Guid UserId { get; set; }

        [ForeignKey("UserId")]
        [ValidateNever]
        public User User { get; set; } = null!;

        // Custom Reminders Configuration
        public NotificationTriggerType EmailNotificationType { get; set; } = NotificationTriggerType.None;
        public int EmailNotificationOffsetMinutes { get; set; } = 0;
        public DateTime? EmailSpecificDateTimeUtc { get; set; }
        public DateTime? EmailNotificationTriggerTimeUtc { get; set; }

        public NotificationTriggerType InAppAlertNotificationType { get; set; } = NotificationTriggerType.None;
        public int InAppAlertNotificationOffsetMinutes { get; set; } = 0;
        public DateTime? InAppAlertSpecificDateTimeUtc { get; set; }
        public DateTime? InAppAlertNotificationTriggerTimeUtc { get; set; }
        public DateTime? InAppAlertSentAtUtc { get; set; }

        // Email Sync Fields
        public DateTime? EmailNotificationLockedAtUtc { get; set; }
        public DateTime? EmailNotificationSentAtUtc { get; set; }
        public DateTime? LastEmailAttemptAtUtc { get; set; }
        public int EmailNotificationAttempts { get; set; } = 0;

        public void UpdateTriggerTimes()
        {
            EmailNotificationTriggerTimeUtc = Services.NotificationTriggerCalculator.CalculateTriggerTimeUtc(
                EmailNotificationType,
                EmailNotificationOffsetMinutes,
                EmailSpecificDateTimeUtc,
                Date
            );

            InAppAlertNotificationTriggerTimeUtc = Services.NotificationTriggerCalculator.CalculateTriggerTimeUtc(
                InAppAlertNotificationType,
                InAppAlertNotificationOffsetMinutes,
                InAppAlertSpecificDateTimeUtc,
                Date
            );
        }
    }
}
