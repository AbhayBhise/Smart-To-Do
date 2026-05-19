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
                await SaveChangesWithConcurrencyResolveAsync();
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
                await SaveChangesWithConcurrencyResolveAsync();
            }

            return state;
        }

        public async Task UpdateStateAsync(ChatConversationState state)
        {
            state.LastInteractionUtc = DateTime.UtcNow;
            _context.ChatConversationStates.Update(state);
            await SaveChangesWithConcurrencyResolveAsync();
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
                await SaveChangesWithConcurrencyResolveAsync();
            }
        }

        private async Task SaveChangesWithConcurrencyResolveAsync()
        {
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException ex)
            {
                foreach (var entry in ex.Entries)
                {
                    if (entry.Entity is ChatConversationState)
                    {
                        var databaseValues = await entry.GetDatabaseValuesAsync();
                        if (databaseValues == null)
                        {
                            entry.State = EntityState.Detached;
                        }
                        else
                        {
                            entry.OriginalValues.SetValues(databaseValues);
                        }
                    }
                }
                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    foreach (var entry in ex.Entries)
                    {
                        entry.State = EntityState.Detached;
                    }
                }
            }
        }
    }
}
