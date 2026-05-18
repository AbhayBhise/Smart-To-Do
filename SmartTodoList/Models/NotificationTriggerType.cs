namespace SmartTodoList.Models
{
    public enum NotificationTriggerType
    {
        None = 0,
        AtTime = 1,
        HoursBefore = 2,
        DaysBefore = 3,
        WeeksBefore = 4,
        SpecificDateTime = 5
    }
}
