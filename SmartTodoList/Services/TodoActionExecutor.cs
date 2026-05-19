using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using SmartTodoList.Data;
using SmartTodoList.Models;
using System.Diagnostics;

namespace SmartTodoList.Services
{
    public class TodoActionExecutor : ITodoActionExecutor
    {
        private readonly AppDbContext _context;
        private readonly IResponseService _responseService;
        private readonly IConversationStateService _stateService;
        private readonly IShortcutResolver _shortcutResolver;

        public TodoActionExecutor(
            AppDbContext context, 
            IResponseService responseService,
            IConversationStateService stateService,
            IShortcutResolver shortcutResolver)
        {
            _context = context;
            _responseService = responseService;
            _stateService = stateService;
            _shortcutResolver = shortcutResolver;
        }

        public async Task<ChatActionResult> ExecuteActionAsync(
            Guid userId, 
            IntentType intent, 
            List<ExtractedEntity> entities, 
            ChatConversationState state, 
            string rawMessage, 
            string? confirmAction = null, 
            string? confirmTargetId = null)
        {
            var timer = Stopwatch.StartNew();
            var result = new ChatActionResult { Success = false };

            try
            {
                var strategy = _context.Database.CreateExecutionStrategy();
                await strategy.ExecuteAsync(async () =>
                {
                    using var transaction = await _context.Database.BeginTransactionAsync();
                    try
                    {
                        if (!string.IsNullOrEmpty(confirmAction))
                        {
                            if (confirmAction == "Delete") intent = IntentType.Delete;
                            else if (confirmAction == "ClearCompleted") intent = IntentType.ClearCompleted;
                            else if (confirmAction == "DeleteEvent") intent = IntentType.DeleteEvent;
                        }

                        switch (intent)
                        {
                            case IntentType.Create:
                                result = await HandleCreateAsync(userId, entities, state);
                                break;
                            case IntentType.Delete:
                                result = await HandleDeleteAsync(userId, entities, state, confirmAction, confirmTargetId);
                                break;
                            case IntentType.Complete:
                                result = await HandleCompleteAsync(userId, entities, state);
                                break;
                            case IntentType.List:
                                result = await HandleListAsync(userId, entities);
                                break;
                            case IntentType.Help:
                                result = new ChatActionResult 
                                { 
                                    Success = true, 
                                    Message = "I can help you add, delete, complete, or list tasks, clear completed tasks, create/list/delete calendar events, set light/dark theme, and read alerts." 
                                };
                                break;
                            case IntentType.ClearCompleted:
                                result = await HandleClearCompletedAsync(userId, confirmAction);
                                break;
                            case IntentType.CreateEvent:
                                result = await HandleCreateEventAsync(userId, entities, state);
                                break;
                            case IntentType.ListEvents:
                                result = await HandleListEventsAsync(userId, entities);
                                break;
                            case IntentType.DeleteEvent:
                                result = await HandleDeleteEventAsync(userId, entities, state, confirmAction, confirmTargetId);
                                break;
                            case IntentType.SetTheme:
                                result = await HandleSetThemeAsync(userId, rawMessage);
                                break;
                            case IntentType.GetAlerts:
                                result = await HandleGetAlertsAsync(userId);
                                break;
                            default:
                                result = new ChatActionResult { Success = false, Message = "I'm not sure how to do that yet. Try asking for 'help'." };
                                break;
                        }

                        if (result.Success && !result.RequiresClarification && !(result.Data is IDictionary<string, object> dict && dict.ContainsKey("requiresConfirmation")))
                        {
                            await transaction.CommitAsync();
                        }
                    }
                    catch (Exception)
                    {
                        try
                        {
                            await transaction.RollbackAsync();
                        }
                        catch (Exception)
                        {
                        }
                        throw;
                    }
                });
            }
            catch (Exception ex)
            {
                result = new ChatActionResult { Success = false, Message = _responseService.GetError(ex.Message) };
            }

            timer.Stop();
            return result;
        }


        private async Task<ChatActionResult> HandleCreateAsync(Guid userId, List<ExtractedEntity> entities, ChatConversationState state)
        {
            // 0. Check for Shortcuts first
            foreach (var entity in entities)
            {
                var shortcutTask = await _shortcutResolver.ResolveShortcutAsync(userId, entity.RawText);
                if (shortcutTask != null)
                {
                    _context.TodoTasks.Add(shortcutTask);
                    await _context.SaveChangesAsync();
                    await _stateService.ClearStateAsync(userId, state.ConversationId);
                    return new ChatActionResult 
                    { 
                        Success = true, 
                        Message = _responseService.GetConfirmation("created from shortcut", shortcutTask.Title),
                        Data = shortcutTask 
                    };
                }
            }

            // 1. Get current slots from state or new entities
            var slots = string.IsNullOrEmpty(state.SlotsJson) 
                ? new Dictionary<string, string>() 
                : JsonConvert.DeserializeObject<Dictionary<string, string>>(state.SlotsJson) ?? new();

            foreach (var entity in entities)
            {
                slots[entity.Type] = entity.Value.ToString() ?? "";
            }

            var titleEntity = entities.FirstOrDefault(e => e.Type == "Title");
            var dateEntity = entities.FirstOrDefault(e => e.Type == "DateTime");
            
            if (titleEntity == null)
            {
                var fallback = entities.FirstOrDefault(e => e.Type != "DateTime" && e.Type != "Title");
                if (fallback != null) titleEntity = fallback;
            }

            var todo = new TodoTask
            {
                UserId = userId,
                Title = titleEntity?.Value.ToString() ?? 
                        (dateEntity != null ? $"Task for {((DateTime)dateEntity.Value).ToString("MMM d, h:mm tt")}" : "New Task"),
                DueDate = (DateTime?)dateEntity?.Value,
                Priority = (Priority)(entities.FirstOrDefault(e => e.Type == "Priority")?.Value ?? Priority.Medium),
                Category = entities.FirstOrDefault(e => e.Type == "Category")?.Value.ToString() ?? "General"
            };

            _context.TodoTasks.Add(todo);
            await _context.SaveChangesAsync();
            await _stateService.ClearStateAsync(userId, state.ConversationId);

            return new ChatActionResult 
            { 
                Success = true, 
                Message = _responseService.GetConfirmation("created", todo.Title),
                Data = todo 
            };
        }

        private async Task<ChatActionResult> HandleDeleteAsync(
            Guid userId, 
            List<ExtractedEntity> entities, 
            ChatConversationState state, 
            string? confirmAction = null, 
            string? confirmTargetId = null)
        {
            var searchTerm = entities.FirstOrDefault(e => e.Type == "Title")?.RawText ?? 
                             entities.FirstOrDefault()?.RawText ?? "";
            if (string.IsNullOrEmpty(searchTerm) && string.IsNullOrEmpty(confirmTargetId)) 
                return new ChatActionResult { Success = false, Message = "Which task should I delete?" };

            TodoTask? target = null;
            if (!string.IsNullOrEmpty(confirmTargetId) && Guid.TryParse(confirmTargetId, out var tid))
            {
                target = await _context.TodoTasks.FirstOrDefaultAsync(t => t.Id == tid && t.UserId == userId);
            }

            if (target == null)
            {
                var tasks = await _context.TodoTasks.Where(t => t.UserId == userId).ToListAsync();
                var matches = tasks.Select(t => new { Task = t, Score = FuzzyMatcher.GetSimilarity(searchTerm, t.Title) })
                                   .Where(m => m.Score > 0.5)
                                   .OrderByDescending(m => m.Score)
                                   .ToList();

                if (matches.Count == 0) return new ChatActionResult { Success = false, Message = "I couldn't find a task matching that." };
                if (matches.Count > 1 && matches[0].Score < 0.9)
                {
                    state.PendingIntent = IntentType.Delete.ToString();
                    state.AmbiguousMatchesJson = JsonConvert.SerializeObject(matches.Select(m => m.Task.Id).ToList());
                    await _stateService.UpdateStateAsync(state);
                    return new ChatActionResult 
                    { 
                        Success = true, 
                        RequiresClarification = true, 
                        Message = _responseService.GetDisambiguation(matches.Count, searchTerm) 
                    };
                }
                target = matches[0].Task;
            }

            if (confirmAction == "Delete")
            {
                await CreateActionLogAsync(userId, "Delete", target, "Deleted task: " + target.Title);
                _context.TodoTasks.Remove(target);
                await _context.SaveChangesAsync();
                return new ChatActionResult { Success = true, Message = _responseService.GetConfirmation("deleted", target.Title) };
            }
            else
            {
                return new ChatActionResult
                {
                    Success = true,
                    Message = $"Are you sure you want to delete task '{target.Title}'?",
                    Data = new Dictionary<string, object>
                    {
                        { "requiresConfirmation", true },
                        { "actionPayload", new { action = "Delete", targetId = target.Id.ToString() } }
                    }
                };
            }
        }

        private async Task<ChatActionResult> HandleCompleteAsync(Guid userId, List<ExtractedEntity> entities, ChatConversationState state)
        {
            var searchTerm = entities.FirstOrDefault()?.RawText ?? "";
            var tasks = await _context.TodoTasks.Where(t => t.UserId == userId && !t.IsCompleted).ToListAsync();
            var matches = tasks.Select(t => new { Task = t, Score = FuzzyMatcher.GetSimilarity(searchTerm, t.Title) })
                               .Where(m => m.Score > 0.5)
                               .OrderByDescending(m => m.Score)
                               .ToList();

            if (matches.Count == 0) return new ChatActionResult { Success = false, Message = "I couldn't find an active task matching that." };
            
            var target = matches[0].Task;

            await CreateActionLogAsync(userId, "Complete", target, "Completed task: " + target.Title);

            target.IsCompleted = true;
            await _context.SaveChangesAsync();
            return new ChatActionResult { Success = true, Message = _responseService.GetConfirmation("completed", target.Title) };
        }

        private async Task<ChatActionResult> HandleListAsync(Guid userId, List<ExtractedEntity> entities)
        {
            var query = _context.TodoTasks.Where(t => t.UserId == userId && !t.IsCompleted);
            var tasks = await query.OrderBy(t => t.DueDate).Take(5).ToListAsync();

            if (tasks.Count == 0) return new ChatActionResult { Success = true, Message = "You have no active tasks right now!" };

            var listMsg = "Here are your upcoming tasks:\n" + string.Join("\n", tasks.Select(t => $"- {t.Title} (Due: {t.DueDate?.ToString("MMM d") ?? "N/A"})"));
            return new ChatActionResult { Success = true, Message = listMsg, Data = tasks };
        }

        private async Task<ChatActionResult> HandleClearCompletedAsync(Guid userId, string? confirmAction = null)
        {
            var completedTasks = await _context.TodoTasks.Where(t => t.UserId == userId && t.IsCompleted).ToListAsync();
            if (completedTasks.Count == 0)
            {
                return new ChatActionResult { Success = true, Message = "You have no completed tasks to clear." };
            }

            if (confirmAction == "ClearCompleted")
            {
                _context.TodoTasks.RemoveRange(completedTasks);
                await _context.SaveChangesAsync();
                return new ChatActionResult { Success = true, Message = "All completed tasks have been cleared." };
            }
            else
            {
                return new ChatActionResult
                {
                    Success = true,
                    Message = $"Are you sure you want to clear all {completedTasks.Count} completed tasks?",
                    Data = new Dictionary<string, object>
                    {
                        { "requiresConfirmation", true },
                        { "actionPayload", new { action = "ClearCompleted" } }
                    }
                };
            }
        }

        private async Task<ChatActionResult> HandleCreateEventAsync(Guid userId, List<ExtractedEntity> entities, ChatConversationState state)
        {
            var titleEntity = entities.FirstOrDefault(e => e.Type == "Title");
            var dateEntity = entities.FirstOrDefault(e => e.Type == "DateTime");
            var categoryEntity = entities.FirstOrDefault(e => e.Type == "Category");

            var name = titleEntity?.Value.ToString() ?? "New Calendar Event";
            var date = (DateTime?)dateEntity?.Value ?? DateTime.Now.AddHours(1);
            var category = categoryEntity?.Value.ToString() ?? "General";

            var colorHex = category.ToLower() switch
            {
                "work" => "#ACA3FF",
                "personal" => "#FFA3D7",
                "education" => "#83F9C5",
                "shopping" => "#FDE89C",
                "health" => "#81D4FA",
                _ => "#FFD700"
            };

            var ev = new Event
            {
                UserId = userId,
                Name = name,
                Date = date,
                Category = category,
                ColorHex = colorHex,
                InAppAlertNotificationType = NotificationTriggerType.HoursBefore,
                InAppAlertNotificationOffsetMinutes = 30
            };
            ev.UpdateTriggerTimes();

            _context.Events.Add(ev);
            await _context.SaveChangesAsync();

            return new ChatActionResult
            {
                Success = true,
                Message = $"Event '{name}' scheduled for {date.ToString("MMM d, h:mm tt")}.",
                Data = ev
            };
        }

        private async Task<ChatActionResult> HandleListEventsAsync(Guid userId, List<ExtractedEntity> entities)
        {
            var now = DateTime.Now;
            var events = await _context.Events
                .Where(e => e.UserId == userId && e.Date >= now)
                .OrderBy(e => e.Date)
                .Take(5)
                .ToListAsync();

            if (events.Count == 0)
            {
                return new ChatActionResult { Success = true, Message = "You have no upcoming calendar events." };
            }

            var msg = "Here are your upcoming calendar events:\n" + string.Join("\n", events.Select(e => $"- {e.Name} ({e.Date.ToString("MMM d, h:mm tt")})"));
            return new ChatActionResult { Success = true, Message = msg, Data = events };
        }

        private async Task<ChatActionResult> HandleDeleteEventAsync(
            Guid userId, 
            List<ExtractedEntity> entities, 
            ChatConversationState state, 
            string? confirmAction = null, 
            string? confirmTargetId = null)
        {
            var searchTerm = entities.FirstOrDefault(e => e.Type == "Title")?.RawText ?? 
                             entities.FirstOrDefault()?.RawText ?? "";
            if (string.IsNullOrEmpty(searchTerm) && string.IsNullOrEmpty(confirmTargetId)) 
                return new ChatActionResult { Success = false, Message = "Which event should I delete?" };

            Event? target = null;
            if (!string.IsNullOrEmpty(confirmTargetId) && Guid.TryParse(confirmTargetId, out var eid))
            {
                target = await _context.Events.FirstOrDefaultAsync(e => e.Id == eid && e.UserId == userId);
            }

            if (target == null)
            {
                var events = await _context.Events.Where(e => e.UserId == userId).ToListAsync();
                var matches = events.Select(e => new { Event = e, Score = FuzzyMatcher.GetSimilarity(searchTerm, e.Name) })
                                    .Where(m => m.Score > 0.5)
                                    .OrderByDescending(m => m.Score)
                                    .ToList();

                if (matches.Count == 0) return new ChatActionResult { Success = false, Message = "I couldn't find a calendar event matching that." };
                if (matches.Count > 1 && matches[0].Score < 0.9)
                {
                    return new ChatActionResult { Success = false, Message = $"Multiple events matched. Please be more specific about '{searchTerm}'." };
                }
                target = matches[0].Event;
            }

            if (confirmAction == "DeleteEvent")
            {
                _context.Events.Remove(target);
                await _context.SaveChangesAsync();
                return new ChatActionResult { Success = true, Message = $"Event '{target.Name}' has been deleted." };
            }
            else
            {
                return new ChatActionResult
                {
                    Success = true,
                    Message = $"Are you sure you want to delete event '{target.Name}'?",
                    Data = new Dictionary<string, object>
                    {
                        { "requiresConfirmation", true },
                        { "actionPayload", new { action = "DeleteEvent", targetId = target.Id.ToString() } }
                    }
                };
            }
        }

        private async Task<ChatActionResult> HandleSetThemeAsync(Guid userId, string rawMessage)
        {
            var isLight = rawMessage.Contains("light", StringComparison.OrdinalIgnoreCase);
            var isDark = rawMessage.Contains("dark", StringComparison.OrdinalIgnoreCase);
            var theme = "dark";
            
            if (isLight) theme = "light";
            else if (isDark) theme = "dark";
            else
            {
                var currentUser = await _context.Users.FindAsync(userId);
                theme = (currentUser?.ThemePreference == "light") ? "dark" : "light";
            }

            var user = await _context.Users.FindAsync(userId);
            if (user != null)
            {
                user.ThemePreference = theme;
                _context.Users.Update(user);
                await _context.SaveChangesAsync();
            }

            return new ChatActionResult
            {
                Success = true,
                Message = $"Theme changed to {theme}.",
                Data = new Dictionary<string, string> { { "action", "theme" }, { "value", theme } }
            };
        }

        private async Task<ChatActionResult> HandleGetAlertsAsync(Guid userId)
        {
            var nowUtc = DateTime.UtcNow;

            var tasks = await _context.TodoTasks
                .Where(t => t.UserId == userId && !t.IsCompleted && t.InAppAlertNotificationTriggerTimeUtc != null && t.InAppAlertNotificationTriggerTimeUtc <= nowUtc)
                .OrderBy(t => t.DueDate)
                .ToListAsync();

            var events = await _context.Events
                .Where(e => e.UserId == userId && e.InAppAlertNotificationTriggerTimeUtc != null && e.InAppAlertNotificationTriggerTimeUtc <= nowUtc)
                .OrderBy(e => e.Date)
                .ToListAsync();

            var totalAlerts = tasks.Count + events.Count;
            if (totalAlerts == 0)
            {
                return new ChatActionResult
                {
                    Success = true,
                    Message = "You have no active alerts."
                };
            }

            var listMsg = "Here are your active alerts:\n";
            var spokenMsg = "";

            var titles = tasks.Select(t => $"Task: {t.Title}").Concat(events.Select(e => $"Event: {e.Name}")).ToList();

            if (totalAlerts <= 3)
            {
                spokenMsg = $"You have {totalAlerts} active alerts: " + string.Join(", ", titles) + ".";
            }
            else
            {
                spokenMsg = $"You have {totalAlerts} active alerts. The first 3 are: " + string.Join(", ", titles.Take(3)) + ".";
            }

            listMsg += string.Join("\n", titles.Select(t => $"- {t}"));

            return new ChatActionResult
            {
                Success = true,
                Message = listMsg,
                Data = new Dictionary<string, object>
                {
                    { "spoken", spokenMsg },
                    { "alertsCount", totalAlerts }
                }
            };
        }

        public async Task<ChatActionResult> UndoLastActionAsync(Guid userId)
        {
            var lastLog = await _context.ChatActionLogs
                .Where(l => l.UserId == userId && !l.IsReverted && l.SnapshotJson != null)
                .OrderByDescending(l => l.TimestampUtc)
                .FirstOrDefaultAsync();

            if (lastLog == null)
            {
                return new ChatActionResult { Success = false, Message = "I couldn't find anything to undo." };
            }

            try
            {
                var snapshot = JsonConvert.DeserializeObject<TodoTask>(lastLog.SnapshotJson!);
                if (snapshot == null) return new ChatActionResult { Success = false, Message = "Failed to restore state." };

                if (lastLog.ActionType == "Delete")
                {
                    snapshot.Id = Guid.NewGuid(); 
                    _context.TodoTasks.Add(snapshot);
                }
                else if (lastLog.ActionType == "Complete")
                {
                    var task = await _context.TodoTasks.FindAsync(snapshot.Id);
                    if (task != null)
                    {
                        task.IsCompleted = false;
                    }
                }

                lastLog.IsReverted = true;
                await _context.SaveChangesAsync();
                return new ChatActionResult { Success = true, Message = _responseService.GetUndoNotification(lastLog.ActionType) };
            }
            catch (Exception ex)
            {
                return new ChatActionResult { Success = false, Message = "Error during undo: " + ex.Message };
            }
        }

        private async Task CreateActionLogAsync(Guid userId, string type, TodoTask target, string details)
        {
            var log = new ChatActionLog
            {
                UserId = userId,
                ActionType = type,
                DetailsJson = details,
                SnapshotJson = JsonConvert.SerializeObject(target),
                TimestampUtc = DateTime.UtcNow
            };
            _context.ChatActionLogs.Add(log);
            await _context.SaveChangesAsync();
        }
    }
}
