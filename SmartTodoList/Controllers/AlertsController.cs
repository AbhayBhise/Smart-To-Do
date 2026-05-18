using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartTodoList.Data;
using SmartTodoList.Models;

namespace SmartTodoList.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class AlertsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public AlertsController(AppDbContext context)
        {
            _context = context;
        }

        // Standard user context mapping
        private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        [HttpGet("upcoming")]
        public async Task<IActionResult> GetUpcomingAlerts()
        {
            try
            {
                var userId = CurrentUserId;
                var nowUtc = DateTime.UtcNow;

                // 1. Query pending candidate tasks
                var tasks = await _context.TodoTasks
                    .Where(t => t.UserId == userId && !t.IsCompleted && t.InAppAlertNotificationTriggerTimeUtc != null)
                    .Where(t => t.InAppAlertNotificationTriggerTimeUtc <= nowUtc)
                    .Where(t => t.InAppAlertSentAtUtc == null)
                    .ToListAsync();

                // 2. Query pending candidate events
                var events = await _context.Events
                    .Where(e => e.UserId == userId && e.InAppAlertNotificationTriggerTimeUtc != null)
                    .Where(e => e.InAppAlertNotificationTriggerTimeUtc <= nowUtc)
                    .Where(e => e.InAppAlertSentAtUtc == null)
                    .ToListAsync();

                var alertDtos = new List<AlertDto>();

                foreach (var t in tasks)
                {
                    // Mark alert as delivered
                    t.InAppAlertSentAtUtc = nowUtc;

                    var triggerUtc = t.InAppAlertNotificationTriggerTimeUtc!.Value;

                    alertDtos.Add(new AlertDto
                    {
                        Id = t.Id.ToString(),
                        Type = "task",
                        Severity = (t.DueDate.HasValue && t.DueDate.Value.ToUniversalTime() < nowUtc) ? "error" : "warning",
                        Title = t.Title,
                        TriggerAtUtc = triggerUtc
                    });
                }

                foreach (var e in events)
                {
                    // Mark alert as delivered
                    e.InAppAlertSentAtUtc = nowUtc;

                    var triggerUtc = e.InAppAlertNotificationTriggerTimeUtc!.Value;

                    alertDtos.Add(new AlertDto
                    {
                        Id = e.Id.ToString(),
                        Type = "event",
                        Severity = "info",
                        Title = e.Name,
                        TriggerAtUtc = triggerUtc
                    });
                }

                if (tasks.Any() || events.Any())
                {
                    await _context.SaveChangesAsync();
                }

                return Ok(alertDtos);
            }
            catch (Exception)
            {
                return StatusCode(500, new { message = "Failed to query alerts database services." });
            }
        }

        [HttpGet("check/{id}")]
        public async Task<IActionResult> CheckAlertStatus(Guid id)
        {
            try
            {
                var userId = CurrentUserId;
                var task = await _context.TodoTasks
                    .AsNoTracking()
                    .FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId);

                if (task == null)
                {
                    return NotFound(new { message = "Task not found." });
                }

                DateTime? dueDateUtc = null;
                if (task.DueDate.HasValue)
                {
                    var rawDate = task.DueDate.Value;
                    dueDateUtc = rawDate.Kind == DateTimeKind.Utc 
                        ? rawDate 
                        : rawDate.ToUniversalTime();
                }

                return Ok(new
                {
                    id = task.Id,
                    isCompleted = task.IsCompleted,
                    dueDateUtc = dueDateUtc
                });
            }
            catch (Exception)
            {
                return StatusCode(500, new { message = "Failed to query alert status." });
            }
        }
    }
}
