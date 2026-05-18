using SmartTodoList.Models;

namespace SmartTodoList.Services
{
    public enum IntentType
    {
        Unknown,
        Create,
        Delete,
        Complete,
        List,
        Help,
        Cancel,
        Undo,
        Clarify,
        ClearCompleted,
        CreateEvent,
        ListEvents,
        DeleteEvent,
        SetTheme,
        GetAlerts
    }

    public class IntentScore
    {
        public IntentType Intent { get; set; }
        public double Confidence { get; set; }
        public List<string> Signals { get; set; } = new();
    }

    public class ExtractedEntity
    {
        public string Type { get; set; } = string.Empty; // Title, DateTime, Priority, Category
        public object Value { get; set; } = null!;
        public string RawText { get; set; } = string.Empty;
        public int StartIndex { get; set; }
        public int EndIndex { get; set; }
    }

    public interface IIntentDetectionService
    {
        Task<IntentScore> DetectIntentAsync(string input, string? pendingIntent = null);
    }

    public interface IEntityExtractionService
    {
        Task<List<ExtractedEntity>> ExtractEntitiesAsync(string input);
    }

    public interface IConversationStateService
    {
        Task<ChatConversationState> GetOrCreateStateAsync(Guid userId, string conversationId = "default");
        Task UpdateStateAsync(ChatConversationState state);
        Task ClearStateAsync(Guid userId, string conversationId = "default");
    }

    public class ChatActionResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public object? Data { get; set; }
        public bool RequiresClarification { get; set; }
        public IntentScore? Trace { get; set; }
    }

    public interface ITodoActionExecutor
    {
        Task<ChatActionResult> ExecuteActionAsync(
            Guid userId, 
            IntentType intent, 
            List<ExtractedEntity> entities, 
            ChatConversationState state, 
            string rawMessage,
            string? confirmAction = null,
            string? confirmTargetId = null);
        Task<ChatActionResult> UndoLastActionAsync(Guid userId);
    }
}
