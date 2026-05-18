using Newtonsoft.Json;
using SmartTodoList.Models;

namespace SmartTodoList.Services
{
    public interface IChatOrchestrator
    {
        Task<ChatActionResult> ProcessMessageAsync(
            Guid userId, 
            string message, 
            string conversationId = "default",
            string? confirmAction = null,
            string? confirmTargetId = null);
    }

    public class ChatOrchestrator : IChatOrchestrator
    {
        private readonly IIntentDetectionService _intentService;
        private readonly IEntityExtractionService _extractionService;
        private readonly IConversationStateService _stateService;
        private readonly ITodoActionExecutor _executor;

        private readonly ILogger<ChatOrchestrator> _logger;

        public ChatOrchestrator(
            IIntentDetectionService intentService,
            IEntityExtractionService extractionService,
            IConversationStateService stateService,
            ITodoActionExecutor executor,
            ILogger<ChatOrchestrator> logger)
        {
            _intentService = intentService;
            _extractionService = extractionService;
            _stateService = stateService;
            _executor = executor;
            _logger = logger;
        }

        public async Task<ChatActionResult> ProcessMessageAsync(
            Guid userId, 
            string message, 
            string conversationId = "default",
            string? confirmAction = null,
            string? confirmTargetId = null)
        {
            try
            {
                var state = await _stateService.GetOrCreateStateAsync(userId, conversationId);
                
                // 1. Detect Intent (taking pending state into account)
                var intentScore = await _intentService.DetectIntentAsync(message, state.PendingIntent);
                
                // 2. Extract Entities
                var entities = await _extractionService.ExtractEntitiesAsync(message);

                // 3. Handle "Cancel" / "Nevermind"
                if (intentScore.Intent == IntentType.Cancel)
                {
                    await _stateService.ClearStateAsync(userId, conversationId);
                    return new ChatActionResult 
                    { 
                        Success = true, 
                        Message = "Okay, I've cancelled that. What else can I help with?",
                        Trace = intentScore
                    };
                }

                // 4. Handle "Undo"
                if (intentScore.Intent == IntentType.Undo)
                {
                    return await _executor.UndoLastActionAsync(userId);
                }

                // 5. Orchestrate Execution
                var result = await _executor.ExecuteActionAsync(userId, intentScore.Intent, entities, state, message, confirmAction, confirmTargetId);
                
                // Add trace for observability
                result.Trace = intentScore;

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Critical error in ChatOrchestrator while processing message from User {UserId}", userId);
                return new ChatActionResult
                {
                    Success = false,
                    Message = "I'm sorry, I encountered an internal error while processing your request. Please try again or rephrase your command."
                };
            }
        }
    }
}
