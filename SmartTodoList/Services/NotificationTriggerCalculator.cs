using System;
using SmartTodoList.Models;

namespace SmartTodoList.Services
{
    public static class NotificationTriggerCalculator
    {
        /// <summary>
        /// Converts unspecified or local datetimes safely to Universal Time (UTC).
        /// </summary>
        public static DateTime? ToUniversalTimeSafe(DateTime? dt)
        {
            if (!dt.HasValue) return null;
            if (dt.Value.Kind == DateTimeKind.Utc) return dt.Value;
            if (dt.Value.Kind == DateTimeKind.Local) return dt.Value.ToUniversalTime();
            // Treat Unspecified (like browser datetime-local inputs) as Local and convert to UTC
            return DateTime.SpecifyKind(dt.Value, DateTimeKind.Local).ToUniversalTime();
        }

        /// <summary>
        /// Calculates the exact trigger timestamp in UTC based on trigger type, canonical offset, and base date.
        /// Enforces temporal bounds: UtcNow <= Trigger <= BaseDateUtc
        /// </summary>
        public static DateTime? CalculateTriggerTimeUtc(
            NotificationTriggerType type,
            int offsetMinutes,
            DateTime? specificTimeUtc,
            DateTime? baseDateUtc)
        {
            if (type == NotificationTriggerType.None) return null;

            DateTime? triggerUtc = null;

            if (type == NotificationTriggerType.SpecificDateTime)
            {
                if (specificTimeUtc.HasValue)
                {
                    triggerUtc = ToUniversalTimeSafe(specificTimeUtc.Value);
                }
            }
            else if (baseDateUtc.HasValue)
            {
                var baseUtc = ToUniversalTimeSafe(baseDateUtc.Value);
                if (baseUtc.HasValue)
                {
                    triggerUtc = type switch
                    {
                        NotificationTriggerType.AtTime => baseUtc.Value,
                        NotificationTriggerType.HoursBefore => baseUtc.Value.AddMinutes(-offsetMinutes),
                        NotificationTriggerType.DaysBefore => baseUtc.Value.AddMinutes(-offsetMinutes),
                        NotificationTriggerType.WeeksBefore => baseUtc.Value.AddMinutes(-offsetMinutes),
                        _ => null
                    };
                }
            }

            if (triggerUtc.HasValue)
            {
                var nowUtc = DateTime.UtcNow;

                // 1. Enforce upper bound: trigger time cannot be in the future of the due/event date
                if (baseDateUtc.HasValue)
                {
                    var baseUtc = ToUniversalTimeSafe(baseDateUtc.Value);
                    if (baseUtc.HasValue && triggerUtc.Value > baseUtc.Value)
                    {
                        return null; // Invalid trigger time after due/event date
                    }
                }

                // 2. Enforce lower bound: trigger time cannot be in the past by more than 10 minutes
                if (triggerUtc.Value < nowUtc.AddMinutes(-10))
                {
                    return null; // Already in the past
                }
            }

            return triggerUtc;
        }

        /// <summary>
        /// Helper to convert user selected trigger type and raw UI integer value into canonical offset minutes.
        /// </summary>
        public static int GetOffsetMinutes(NotificationTriggerType type, int rawUiValue)
        {
            if (rawUiValue <= 0) rawUiValue = 1;
            
            return type switch
            {
                NotificationTriggerType.HoursBefore => rawUiValue * 60,
                NotificationTriggerType.DaysBefore => rawUiValue * 24 * 60,
                NotificationTriggerType.WeeksBefore => rawUiValue * 7 * 24 * 60,
                _ => 0
            };
        }

        /// <summary>
        /// Helper to convert stored offset minutes back into a readable raw UI value.
        /// </summary>
        public static int GetUiValueFromOffset(NotificationTriggerType type, int offsetMinutes)
        {
            return type switch
            {
                NotificationTriggerType.HoursBefore => offsetMinutes / 60,
                NotificationTriggerType.DaysBefore => offsetMinutes / (24 * 60),
                NotificationTriggerType.WeeksBefore => offsetMinutes / (7 * 24 * 60),
                _ => 0
            };
        }
    }
}
