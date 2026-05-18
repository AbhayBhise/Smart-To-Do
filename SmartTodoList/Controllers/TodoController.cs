using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartTodoList.Data;
using SmartTodoList.Models;

namespace SmartTodoList.Controllers
{
    [Authorize]
    public class TodoController : BaseController
    {
        private readonly ILogger<TodoController> _logger;

        public TodoController(AppDbContext context, ILogger<TodoController> logger) : base(context)
        {
            _logger = logger;
        }


        // GET: Todo/Index
        public async Task<IActionResult> Index(string filter = "All", string? search = null, string sortBy = "DueDate")
        {
            var userId = CurrentUserId;
            var query = _context.TodoTasks.Where(t => t.UserId == userId);

            // Search
            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(t => t.Title.Contains(search) || (t.Description != null && t.Description.Contains(search)));
            }

            // Filter
            query = filter switch
            {
                "Active" => query.Where(t => !t.IsCompleted),
                "Completed" => query.Where(t => t.IsCompleted),
                "Overdue" => query.Where(t => !t.IsCompleted && t.DueDate != null && t.DueDate < DateTime.Now),
                "Today" => query.Where(t => !t.IsCompleted && t.DueDate != null && t.DueDate.Value.Date == DateTime.Today),
                _ => query
            };

            // Sort
            query = sortBy switch
            {
                "Title" => query.OrderBy(t => t.Title),
                "Priority" => query.OrderByDescending(t => t.Priority).ThenBy(t => t.DueDate),
                "Category" => query.OrderBy(t => t.Category).ThenBy(t => t.DueDate),
                "CreatedAt" => query.OrderByDescending(t => t.Id), // Dummy for creation order since we don't have CreatedAt in schema
                _ => query.OrderBy(t => t.IsCompleted).ThenBy(t => t.DueDate ?? DateTime.MaxValue)
            };

            var allUserItems = await _context.TodoTasks.Where(t => t.UserId == userId).ToListAsync();
            
            var viewModel = new TodoViewModel
            {
                Todos = await query.ToListAsync(),
                CurrentFilter = filter,
                SearchQuery = search,
                SortBy = sortBy,
                TotalCount = allUserItems.Count,
                ActiveCount = allUserItems.Count(t => !t.IsCompleted),
                CompletedCount = allUserItems.Count(t => t.IsCompleted),
                OverdueCount = allUserItems.Count(t => !t.IsCompleted && t.DueDate.HasValue && t.DueDate.Value < DateTime.Now)
            };

            return View(viewModel);
        }

        // GET: Todo/Create
        public IActionResult Create()
        {
            return View(new TodoTask { DueDate = DateTime.Today });
        }

        // POST: Todo/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            TodoTask item,
            int EmailNotificationValue,
            DateTime? EmailSpecificDateTimeLocal,
            int InAppAlertNotificationValue,
            DateTime? InAppAlertSpecificDateTimeLocal)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    item.UserId = CurrentUserId;

                    // Map UI values to normalized offset minutes and UTC specific times
                    item.EmailNotificationOffsetMinutes = SmartTodoList.Services.NotificationTriggerCalculator.GetOffsetMinutes(item.EmailNotificationType, EmailNotificationValue);
                    item.EmailSpecificDateTimeUtc = SmartTodoList.Services.NotificationTriggerCalculator.ToUniversalTimeSafe(EmailSpecificDateTimeLocal);

                    item.InAppAlertNotificationOffsetMinutes = SmartTodoList.Services.NotificationTriggerCalculator.GetOffsetMinutes(item.InAppAlertNotificationType, InAppAlertNotificationValue);
                    item.InAppAlertSpecificDateTimeUtc = SmartTodoList.Services.NotificationTriggerCalculator.ToUniversalTimeSafe(InAppAlertSpecificDateTimeLocal);

                    item.UpdateTriggerTimes();

                    _context.TodoTasks.Add(item);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Task created successfully!";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex) when (ex is DbUpdateException || ex is MySqlConnector.MySqlException || ex is TimeoutException || ex is DbUpdateConcurrencyException)
                {
                    _logger.LogError(ex, "Database save failure creating task. [UserId: {UserId}]", CurrentUserId);
                    ModelState.AddModelError(string.Empty, "We are currently experiencing database connectivity issues. Your changes were not saved. Please try again.");
                    TempData["Error"] = "Failed to save: Database connection error.";
                }
            }
            return View(item);
        }

        // GET: Todo/Edit/5
        public async Task<IActionResult> Edit(Guid? id)
        {
            if (id == null) return NotFound();

            var item = await _context.TodoTasks.FirstOrDefaultAsync(t => t.Id == id && t.UserId == CurrentUserId);
            if (item == null) return NotFound();

            return View(item);
        }

        // POST: Todo/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            Guid id, 
            TodoTask item,
            int EmailNotificationValue,
            DateTime? EmailSpecificDateTimeLocal,
            int InAppAlertNotificationValue,
            DateTime? InAppAlertSpecificDateTimeLocal)
        {
            if (id != item.Id) return NotFound();

            if (ModelState.IsValid)
            {
                var existing = await _context.TodoTasks.FirstOrDefaultAsync(t => t.Id == id && t.UserId == CurrentUserId);
                if (existing == null) return NotFound();

                try
                {
                    existing.Title = item.Title;
                    existing.Description = item.Description;
                    existing.DueDate = item.DueDate;
                    existing.Category = item.Category;
                    existing.Priority = item.Priority;

                    // Bind reminder settings
                    existing.EmailNotificationType = item.EmailNotificationType;
                    existing.EmailNotificationOffsetMinutes = SmartTodoList.Services.NotificationTriggerCalculator.GetOffsetMinutes(item.EmailNotificationType, EmailNotificationValue);
                    existing.EmailSpecificDateTimeUtc = SmartTodoList.Services.NotificationTriggerCalculator.ToUniversalTimeSafe(EmailSpecificDateTimeLocal);

                    existing.InAppAlertNotificationType = item.InAppAlertNotificationType;
                    existing.InAppAlertNotificationOffsetMinutes = SmartTodoList.Services.NotificationTriggerCalculator.GetOffsetMinutes(item.InAppAlertNotificationType, InAppAlertNotificationValue);
                    existing.InAppAlertSpecificDateTimeUtc = SmartTodoList.Services.NotificationTriggerCalculator.ToUniversalTimeSafe(InAppAlertSpecificDateTimeLocal);

                    // Recalculate triggers
                    existing.UpdateTriggerTimes();

                    _context.Update(existing);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Task updated successfully!";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex) when (ex is DbUpdateException || ex is MySqlConnector.MySqlException || ex is TimeoutException || ex is DbUpdateConcurrencyException)
                {
                    _logger.LogError(ex, "Database save failure editing task {TaskId}. [UserId: {UserId}]", id, CurrentUserId);
                    ModelState.AddModelError(string.Empty, "We are currently experiencing database connectivity issues. Your changes were not saved. Please try again.");
                    TempData["Error"] = "Failed to save: Database connection error.";
                }
            }
            return View(item);
        }

        // POST: Todo/ToggleComplete/5
        [HttpPost]
        public async Task<IActionResult> ToggleComplete(Guid id)
        {
            var item = await _context.TodoTasks.FirstOrDefaultAsync(t => t.Id == id && t.UserId == CurrentUserId);
            if (item == null) return NotFound();

            try
            {
                item.IsCompleted = !item.IsCompleted;
                await _context.SaveChangesAsync();
                return Json(new { success = true, isCompleted = item.IsCompleted });
            }
            catch (Exception ex) when (ex is DbUpdateException || ex is MySqlConnector.MySqlException || ex is TimeoutException || ex is DbUpdateConcurrencyException)
            {
                _logger.LogError(ex, "Database save failure toggling task {TaskId}. [UserId: {UserId}]", id, CurrentUserId);
                return StatusCode(500, new { success = false, message = "A database connectivity or concurrency issue occurred. Your changes were not saved." });
            }
        }

        // POST: Todo/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(Guid id)
        {
            var item = await _context.TodoTasks.FirstOrDefaultAsync(t => t.Id == id && t.UserId == CurrentUserId);
            if (item == null) return NotFound();

            try
            {
                _context.TodoTasks.Remove(item);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Task deleted successfully!";
            }
            catch (Exception ex) when (ex is DbUpdateException || ex is MySqlConnector.MySqlException || ex is TimeoutException || ex is DbUpdateConcurrencyException)
            {
                _logger.LogError(ex, "Database save failure deleting task {TaskId}. [UserId: {UserId}]", id, CurrentUserId);
                TempData["Error"] = "Failed to delete task due to a database connection error. Please try again.";
            }
            return RedirectToAction(nameof(Index));
        }

        // POST: Todo/ClearCompleted
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ClearCompleted()
        {
            var userId = CurrentUserId;
            var completedItems = await _context.TodoTasks.Where(t => t.UserId == userId && t.IsCompleted).ToListAsync();

            try
            {
                _context.TodoTasks.RemoveRange(completedItems);
                await _context.SaveChangesAsync();
                TempData["Success"] = $"{completedItems.Count} completed tasks cleared!";
            }
            catch (Exception ex) when (ex is DbUpdateException || ex is MySqlConnector.MySqlException || ex is TimeoutException || ex is DbUpdateConcurrencyException)
            {
                _logger.LogError(ex, "Database save failure clearing completed tasks. [UserId: {UserId}]", CurrentUserId);
                TempData["Error"] = "Failed to clear completed tasks due to a database connection error.";
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
