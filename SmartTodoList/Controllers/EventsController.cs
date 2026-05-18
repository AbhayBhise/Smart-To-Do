using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartTodoList.Data;
using SmartTodoList.Models;

namespace SmartTodoList.Controllers
{
    [Authorize]
    public class EventsController : Controller
    {
        private readonly AppDbContext _context;
        private readonly ILogger<EventsController> _logger;

        public EventsController(AppDbContext context, ILogger<EventsController> logger)
        {
            _context = context;
            _logger = logger;
        }

        private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        // GET: Events
        public async Task<IActionResult> Index()
        {
            var userId = CurrentUserId;
            var events = await _context.Events
                .Where(e => e.UserId == userId)
                .OrderBy(e => e.Date)
                .ToListAsync();
            return View(events);
        }

        // GET: Events/Create
        public IActionResult Create()
        {
            return View(new Event { Date = DateTime.Now.AddDays(1) });
        }

        // POST: Events/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            Event myEvent,
            int EmailNotificationValue,
            DateTime? EmailSpecificDateTimeLocal,
            int InAppAlertNotificationValue,
            DateTime? InAppAlertSpecificDateTimeLocal)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    myEvent.UserId = CurrentUserId;

                    // Map UI values to normalized offset minutes and UTC specific times
                    myEvent.EmailNotificationOffsetMinutes = SmartTodoList.Services.NotificationTriggerCalculator.GetOffsetMinutes(myEvent.EmailNotificationType, EmailNotificationValue);
                    myEvent.EmailSpecificDateTimeUtc = SmartTodoList.Services.NotificationTriggerCalculator.ToUniversalTimeSafe(EmailSpecificDateTimeLocal);

                    myEvent.InAppAlertNotificationOffsetMinutes = SmartTodoList.Services.NotificationTriggerCalculator.GetOffsetMinutes(myEvent.InAppAlertNotificationType, InAppAlertNotificationValue);
                    myEvent.InAppAlertSpecificDateTimeUtc = SmartTodoList.Services.NotificationTriggerCalculator.ToUniversalTimeSafe(InAppAlertSpecificDateTimeLocal);

                    myEvent.UpdateTriggerTimes();

                    _context.Events.Add(myEvent);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Event added successfully!";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex) when (ex is DbUpdateException || ex is MySqlConnector.MySqlException || ex is TimeoutException || ex is DbUpdateConcurrencyException)
                {
                    _logger.LogError(ex, "Database save failure creating event. [UserId: {UserId}]", CurrentUserId);
                    ModelState.AddModelError(string.Empty, "We are currently experiencing database connectivity issues. Your changes were not saved. Please try again.");
                    TempData["Error"] = "Failed to add event: Database connection error.";
                }
            }
            return View(myEvent);
        }

        // GET: Events/Edit/5
        public async Task<IActionResult> Edit(Guid? id)
        {
            if (id == null) return NotFound();

            var myEvent = await _context.Events.FirstOrDefaultAsync(e => e.Id == id && e.UserId == CurrentUserId);
            if (myEvent == null) return NotFound();

            return View(myEvent);
        }

        // POST: Events/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            Guid id, 
            Event myEvent,
            int EmailNotificationValue,
            DateTime? EmailSpecificDateTimeLocal,
            int InAppAlertNotificationValue,
            DateTime? InAppAlertSpecificDateTimeLocal)
        {
            if (id != myEvent.Id) return NotFound();

            if (ModelState.IsValid)
            {
                var existing = await _context.Events.FirstOrDefaultAsync(e => e.Id == id && e.UserId == CurrentUserId);
                if (existing == null) return NotFound();

                try
                {
                    existing.Name = myEvent.Name;
                    existing.Description = myEvent.Description;
                    existing.Date = myEvent.Date;
                    existing.Category = myEvent.Category;
                    existing.ColorHex = myEvent.ColorHex;

                    // Bind reminder settings
                    existing.EmailNotificationType = myEvent.EmailNotificationType;
                    existing.EmailNotificationOffsetMinutes = SmartTodoList.Services.NotificationTriggerCalculator.GetOffsetMinutes(myEvent.EmailNotificationType, EmailNotificationValue);
                    existing.EmailSpecificDateTimeUtc = SmartTodoList.Services.NotificationTriggerCalculator.ToUniversalTimeSafe(EmailSpecificDateTimeLocal);

                    existing.InAppAlertNotificationType = myEvent.InAppAlertNotificationType;
                    existing.InAppAlertNotificationOffsetMinutes = SmartTodoList.Services.NotificationTriggerCalculator.GetOffsetMinutes(myEvent.InAppAlertNotificationType, InAppAlertNotificationValue);
                    existing.InAppAlertSpecificDateTimeUtc = SmartTodoList.Services.NotificationTriggerCalculator.ToUniversalTimeSafe(InAppAlertSpecificDateTimeLocal);

                    // Recalculate triggers
                    existing.UpdateTriggerTimes();

                    _context.Update(existing);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Event updated successfully!";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex) when (ex is DbUpdateException || ex is MySqlConnector.MySqlException || ex is TimeoutException || ex is DbUpdateConcurrencyException)
                {
                    _logger.LogError(ex, "Database save failure editing event {EventId}. [UserId: {UserId}]", id, CurrentUserId);
                    ModelState.AddModelError(string.Empty, "We are currently experiencing database connectivity issues. Your changes were not saved. Please try again.");
                    TempData["Error"] = "Failed to update event: Database connection error.";
                }
            }
            return View(myEvent);
        }

        // POST: Events/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(Guid id)
        {
            var myEvent = await _context.Events.FirstOrDefaultAsync(e => e.Id == id && e.UserId == CurrentUserId);
            if (myEvent != null)
            {
                try
                {
                    _context.Events.Remove(myEvent);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Event deleted!";
                }
                catch (Exception ex) when (ex is DbUpdateException || ex is MySqlConnector.MySqlException || ex is TimeoutException || ex is DbUpdateConcurrencyException)
                {
                    _logger.LogError(ex, "Database save failure deleting event {EventId}. [UserId: {UserId}]", id, CurrentUserId);
                    TempData["Error"] = "Failed to delete event due to a database connection error. Please try again.";
                }
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
