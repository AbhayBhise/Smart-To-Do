using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using SmartTodoList.Data;
using SmartTodoList.Models;

namespace SmartTodoList.Services
{
    public interface IShortcutResolver
    {
        Task<TodoTask?> ResolveShortcutAsync(Guid userId, string input);
        Task<ChatActionResult> SaveShortcutAsync(Guid userId, string keyword, TodoTask template);
    }

    public class ShortcutResolver : IShortcutResolver
    {
        private readonly AppDbContext _context;

        public ShortcutResolver(AppDbContext context)
        {
            _context = context;
        }

        public async Task<TodoTask?> ResolveShortcutAsync(Guid userId, string input)
        {
            var shortcuts = await _context.ChatShortcuts
                .Where(s => s.UserId == userId)
                .ToListAsync();

            var match = shortcuts.FirstOrDefault(s => input.Contains(s.Keyword, StringComparison.OrdinalIgnoreCase));
            
            if (match != null)
            {
                var todo = JsonConvert.DeserializeObject<TodoTask>(match.TemplateJson);
                if (todo != null)
                {
                    todo.Id = Guid.NewGuid();
                    todo.UserId = userId;
                    return todo;
                }
            }

            return null;
        }

        public async Task<ChatActionResult> SaveShortcutAsync(Guid userId, string keyword, TodoTask template)
        {
            var existing = await _context.ChatShortcuts
                .FirstOrDefaultAsync(s => s.UserId == userId && s.Keyword.ToLower() == keyword.ToLower());

            if (existing != null)
            {
                existing.TemplateJson = JsonConvert.SerializeObject(template);
                _context.ChatShortcuts.Update(existing);
            }
            else
            {
                _context.ChatShortcuts.Add(new ChatShortcut
                {
                    UserId = userId,
                    Keyword = keyword,
                    TemplateJson = JsonConvert.SerializeObject(template)
                });
            }

            await _context.SaveChangesAsync();
            return new ChatActionResult { Success = true, Message = $"Shortcut '{keyword}' saved successfully." };
        }
    }
}
