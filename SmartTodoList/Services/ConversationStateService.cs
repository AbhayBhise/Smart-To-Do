using Microsoft.EntityFrameworkCore;
using SmartTodoList.Data;
using SmartTodoList.Models;

namespace SmartTodoList.Services
{
    public class ConversationStateService : IConversationStateService
    {
        private readonly AppDbContext _context;
        private static readonly TimeSpan ConversationTimeout = TimeSpan.FromMinutes(20);

        public ConversationStateService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<ChatConversationState> GetOrCreateStateAsync(Guid userId, string conversationId = "default")
        {
            var state = await _context.ChatConversationStates
                .FirstOrDefaultAsync(s => s.UserId == userId && s.ConversationId == conversationId);

            if (state == null)
            {
                state = new ChatConversationState
                {
                    UserId = userId,
                    ConversationId = conversationId,
                    LastInteractionUtc = DateTime.UtcNow
                };
                _context.ChatConversationStates.Add(state);
                await _context.SaveChangesAsync();
            }
            else
            {
                // Check for timeout
                if (DateTime.UtcNow - state.LastInteractionUtc > ConversationTimeout)
                {
                    // Clear stale state
                    state.PendingIntent = null;
                    state.SlotsJson = null;
                    state.AmbiguousMatchesJson = null;
                }
                
                state.LastInteractionUtc = DateTime.UtcNow;
                await _context.SaveChangesAsync();
            }

            return state;
        }

        public async Task UpdateStateAsync(ChatConversationState state)
        {
            state.LastInteractionUtc = DateTime.UtcNow;
            _context.ChatConversationStates.Update(state);
            await _context.SaveChangesAsync();
        }

        public async Task ClearStateAsync(Guid userId, string conversationId = "default")
        {
            var state = await _context.ChatConversationStates
                .FirstOrDefaultAsync(s => s.UserId == userId && s.ConversationId == conversationId);

            if (state != null)
            {
                state.PendingIntent = null;
                state.SlotsJson = null;
                state.AmbiguousMatchesJson = null;
                state.LastInteractionUtc = DateTime.UtcNow;
                await _context.SaveChangesAsync();
            }
        }
    }
}
