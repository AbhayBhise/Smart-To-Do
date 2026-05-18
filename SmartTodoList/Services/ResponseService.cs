namespace SmartTodoList.Services
{
    public interface IResponseService
    {
        string GetConfirmation(string action, string target);
        string GetClarification(string missingField);
        string GetDisambiguation(int count, string term);
        string GetError(string message);
        string GetUndoNotification(string action);
    }

    public class ResponseService : IResponseService
    {
        public string GetConfirmation(string action, string target) => 
            $"Successfully {action}: **{target}**.";

        public string GetClarification(string missingField) => 
            $"I need a bit more info. What is the **{missingField}** for this task?";

        public string GetDisambiguation(int count, string term) => 
            $"I found {count} tasks matching '{term}'. Which one did you mean?";

        public string GetError(string message) => 
            $"Oops! {message}";

        public string GetUndoNotification(string action) => 
            $"Reverted: {action}. State restored.";
    }
}
