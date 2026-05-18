using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SmartTodoList.Services
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class ChatController : ControllerBase
    {
        private readonly IChatOrchestrator _orchestrator;
        private readonly ILogger<ChatController> _logger;

        public ChatController(IChatOrchestrator orchestrator, ILogger<ChatController> logger)
        {
            _orchestrator = orchestrator;
            _logger = logger;
        }

        private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        [HttpPost("message")]
        public async Task<IActionResult> PostMessage([FromBody] ChatMessageRequest request)
        {
            try 
            {
                if (string.IsNullOrWhiteSpace(request.Message))
                {
                    return BadRequest("Message cannot be empty.");
                }

                var result = await _orchestrator.ProcessMessageAsync(
                    CurrentUserId, 
                    request.Message, 
                    request.ConversationId ?? "default",
                    request.ConfirmAction,
                    request.ConfirmTargetId);
                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Chat Controller error for user {UserId}", User.FindFirstValue(ClaimTypes.NameIdentifier));
                return StatusCode(500, new { success = false, message = "The chat service is temporarily unavailable." });
            }
        }
    }

    public class ChatMessageRequest
    {
        public string Message { get; set; } = string.Empty;
        public string? ConversationId { get; set; }
        public string? ConfirmAction { get; set; }
        public string? ConfirmTargetId { get; set; }
    }
}
