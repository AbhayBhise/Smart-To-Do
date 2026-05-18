using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace SmartTodoList.Models
{
    public enum Priority
    {
        Low = 0,
        Medium = 1,
        High = 2
    }

    public class TodoTask
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required(ErrorMessage = "Task title is required")]
        [StringLength(255)]
        [Display(Name = "Task Title")]
        public string Title { get; set; } = string.Empty;

        [DataType(DataType.MultilineText)]
        public string? Description { get; set; }

        [Display(Name = "Due Date")]
        [DataType(DataType.DateTime)]
        public DateTime? DueDate { get; set; }

        [Display(Name = "Is Completed")]
        public bool IsCompleted { get; set; } = false;

        public DateTime? EmailNotificationLockedAtUtc { get; set; }
        public DateTime? EmailNotificationSentAtUtc { get; set; }
        public DateTime? LastEmailAttemptAtUtc { get; set; }
        public int EmailNotificationAttempts { get; set; } = 0;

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

        public void UpdateTriggerTimes()
        {
            if (IsCompleted)
            {
                EmailNotificationTriggerTimeUtc = null;
                InAppAlertNotificationTriggerTimeUtc = null;
                return;
            }

            EmailNotificationTriggerTimeUtc = Services.NotificationTriggerCalculator.CalculateTriggerTimeUtc(
                EmailNotificationType,
                EmailNotificationOffsetMinutes,
                EmailSpecificDateTimeUtc,
                DueDate
            );

            InAppAlertNotificationTriggerTimeUtc = Services.NotificationTriggerCalculator.CalculateTriggerTimeUtc(
                InAppAlertNotificationType,
                InAppAlertNotificationOffsetMinutes,
                InAppAlertSpecificDateTimeUtc,
                DueDate
            );
        }

        [Required]
        public Priority Priority { get; set; } = Priority.Medium;

        [StringLength(100)]
        public string Category { get; set; } = "General";

        [ValidateNever]
        public Guid UserId { get; set; }
        
        [ForeignKey("UserId")]
        [ValidateNever]
        public User User { get; set; } = null!;

        // UI Helpers
        [NotMapped]
        public DateTime CreatedAt { get; set; } = DateTime.Now; // The provided schema doesn't have CreatedAt, I'll use it for logic if needed or skip if it's strictly DB-first.
        
        [NotMapped]
        public bool IsOverdue => !IsCompleted && DueDate.HasValue && DueDate.Value.Date < DateTime.Today;

        [NotMapped]
        public string PriorityClass => Priority switch
        {
            Priority.High => "priority-high",
            Priority.Medium => "priority-medium",
            Priority.Low => "priority-low",
            _ => "priority-medium"
        };

        [NotMapped]
        public string PriorityBgClass => Priority switch
        {
            Priority.High => "priority-high-bg",
            Priority.Medium => "priority-medium-bg",
            Priority.Low => "priority-low-bg",
            _ => "priority-low-bg"
        };

        public void CalculatePriority()
        {
            var now = DateTime.Now;
            var description = (Description ?? "").ToLower();
            var urgentKeywords = new[] { "urgent", "asap", "priority", "critical", "deadline", "immediate", "fast" };
            var mediumKeywords = new[] { "soon", "schedule", "plan", "important" };

            bool isUrgentText = urgentKeywords.Any(k => description.Contains(k));
            bool isMediumText = mediumKeywords.Any(k => description.Contains(k));

            if (DueDate.HasValue)
            {
                var timeLeft = DueDate.Value - now;
                if (timeLeft.TotalHours <= 24 || isUrgentText)
                    Priority = Priority.High;
                else if (timeLeft.TotalDays <= 3 || isMediumText)
                    Priority = Priority.Medium;
                else
                    Priority = Priority.Low;
            }
            else if (isUrgentText)
            {
                Priority = Priority.High;
            }
            else if (isMediumText)
            {
                Priority = Priority.Medium;
            }
            else
            {
                Priority = Priority.Low;
            }
        }

        [NotMapped]
        public string CategoryIcon => Category switch
        {
            "Work" => "work",
            "Personal" => "person",
            "Education" => "school",
            "Shopping" => "shopping_cart",
            "Health" => "favorite",
            "Finance" => "account_balance",
            _ => "label"
        };
    }
}
