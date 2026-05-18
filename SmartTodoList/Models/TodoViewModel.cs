namespace SmartTodoList.Models
{
    public class TodoViewModel
    {
        public List<TodoTask> Todos { get; set; } = new();
        public string CurrentFilter { get; set; } = "All";
        public string? SearchQuery { get; set; }
        public string? SortBy { get; set; } = "DueDate";
        public int TotalCount { get; set; }
        public int ActiveCount { get; set; }
        public int CompletedCount { get; set; }
        public int OverdueCount { get; set; }
    }
}
