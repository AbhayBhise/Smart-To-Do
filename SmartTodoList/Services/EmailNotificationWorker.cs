using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SmartTodoList.Data;
using SmartTodoList.Models;

namespace SmartTodoList.Services
{
    public class EmailNotificationWorker : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<EmailNotificationWorker> _logger;
        private readonly TimeSpan _checkInterval = TimeSpan.FromSeconds(5);

        public EmailNotificationWorker(IServiceProvider serviceProvider, ILogger<EmailNotificationWorker> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("EmailNotificationWorker background hosted service bootstrapped and started running.");

            while (!stoppingToken.IsCancellationRequested)
            {
                var correlationId = Guid.NewGuid().ToString("N").Substring(0, 6);

                try
                {
                    _logger.LogDebug("[Cycle: {CorrelationId}] Background check loop started.", correlationId);

                    await ProcessDueTasksAsync(correlationId, stoppingToken);
                    await ProcessDueEventsAsync(correlationId, stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[Cycle: {CorrelationId}] Unhandled exception occurred in notification loop. Hosted service thread preserved.", correlationId);
                }

                await Task.Delay(_checkInterval, stoppingToken);
            }

            _logger.LogInformation("EmailNotificationWorker hosted service stopping gracefully.");
        }

        private async Task ProcessDueTasksAsync(string correlationId, CancellationToken cancellationToken)
        {
            using var scope = _serviceProvider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();

            var nowUtc = DateTime.UtcNow;
            var staleLockThreshold = nowUtc.AddMinutes(-5);
            var retryBackoffThreshold = nowUtc.AddMinutes(-5);

            // 1. Query pending candidates due at or before now (UTC)
            var tasksToProcess = await dbContext.TodoTasks
                .Include(t => t.User)
                .Where(t => !t.IsCompleted && t.EmailNotificationTriggerTimeUtc != null)
                .Where(t => t.EmailNotificationTriggerTimeUtc <= nowUtc)
                .Where(t => t.EmailNotificationSentAtUtc == null)
                .Where(t => t.EmailNotificationAttempts < 3)
                .Where(t => t.EmailNotificationLockedAtUtc == null || t.EmailNotificationLockedAtUtc < staleLockThreshold)
                .Where(t => t.LastEmailAttemptAtUtc == null || t.LastEmailAttemptAtUtc < retryBackoffThreshold)
                .OrderBy(t => t.EmailNotificationTriggerTimeUtc)
                .Take(50)
                .ToListAsync(cancellationToken);

            if (!tasksToProcess.Any())
            {
                return;
            }

            _logger.LogInformation(
                "[Cycle: {CorrelationId}] Identified {Count} tasks due for email notification dispatch.",
                correlationId,
                tasksToProcess.Count
            );

            // 2. Lock candidates
            foreach (var task in tasksToProcess)
            {
                task.EmailNotificationLockedAtUtc = nowUtc;
                task.EmailNotificationAttempts++;
                task.LastEmailAttemptAtUtc = nowUtc;
            }

            await dbContext.SaveChangesAsync(cancellationToken);

            // 3. Process email delivery
            foreach (var task in tasksToProcess)
            {
                if (task.User == null || string.IsNullOrWhiteSpace(task.User.Email))
                {
                    task.EmailNotificationLockedAtUtc = null;
                    await dbContext.SaveChangesAsync(cancellationToken);
                    continue;
                }

                try
                {
                    var subject = $"Task Reminder: \"{task.Title}\" is now due!";
                    var body = $@"
                    <div style='font-family: sans-serif; padding: 20px; border: 1px solid #ddd; max-width: 600px; border-radius: 8px;'>
                        <h2 style='color: #d4af37;'>Smart Todo List Reminder</h2>
                        <p>Hello, this is a reminder for your task: <strong>{task.Title}</strong></p>
                        <p><strong>Due Date:</strong> {task.DueDate?.ToString("yyyy-MM-dd HH:mm")} (UTC)</p>
                        <p><strong>Priority:</strong> {task.Priority}</p>
                        {(string.IsNullOrWhiteSpace(task.Description) ? "" : $"<p><strong>Description:</strong> {task.Description}</p>")}
                    </div>";

                    await emailService.SendEmailAsync(task.User.Email, subject, body);

                    task.EmailNotificationSentAtUtc = DateTime.UtcNow;
                    task.EmailNotificationLockedAtUtc = null;
                }
                catch (Exception ex)
                {
                    task.EmailNotificationLockedAtUtc = null;
                    _logger.LogWarning(ex, "[Cycle: {CorrelationId}] Task {TaskId} email dispatch failed.", correlationId, task.Id);
                }

                await dbContext.SaveChangesAsync(cancellationToken);
            }
        }

        private async Task ProcessDueEventsAsync(string correlationId, CancellationToken cancellationToken)
        {
            using var scope = _serviceProvider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();

            var nowUtc = DateTime.UtcNow;
            var staleLockThreshold = nowUtc.AddMinutes(-5);
            var retryBackoffThreshold = nowUtc.AddMinutes(-5);

            // 1. Query pending candidate events due at or before now (UTC)
            var eventsToProcess = await dbContext.Events
                .Include(e => e.User)
                .Where(e => e.EmailNotificationTriggerTimeUtc != null)
                .Where(e => e.EmailNotificationTriggerTimeUtc <= nowUtc)
                .Where(e => e.EmailNotificationSentAtUtc == null)
                .Where(e => e.EmailNotificationAttempts < 3)
                .Where(e => e.EmailNotificationLockedAtUtc == null || e.EmailNotificationLockedAtUtc < staleLockThreshold)
                .Where(e => e.LastEmailAttemptAtUtc == null || e.LastEmailAttemptAtUtc < retryBackoffThreshold)
                .OrderBy(e => e.EmailNotificationTriggerTimeUtc)
                .Take(50)
                .ToListAsync(cancellationToken);

            if (!eventsToProcess.Any())
            {
                return;
            }

            _logger.LogInformation(
                "[Cycle: {CorrelationId}] Identified {Count} events due for email notification dispatch.",
                correlationId,
                eventsToProcess.Count
            );

            // 2. Lock candidates
            foreach (var ev in eventsToProcess)
            {
                ev.EmailNotificationLockedAtUtc = nowUtc;
                ev.EmailNotificationAttempts++;
                ev.LastEmailAttemptAtUtc = nowUtc;
            }

            await dbContext.SaveChangesAsync(cancellationToken);

            // 3. Process email delivery
            foreach (var ev in eventsToProcess)
            {
                if (ev.User == null || string.IsNullOrWhiteSpace(ev.User.Email))
                {
                    ev.EmailNotificationLockedAtUtc = null;
                    await dbContext.SaveChangesAsync(cancellationToken);
                    continue;
                }

                try
                {
                    var subject = $"Event Reminder: \"{ev.Name}\" is upcoming!";
                    var body = $@"
                    <div style='font-family: sans-serif; padding: 20px; border: 1px solid #ddd; max-width: 600px; border-radius: 8px;'>
                        <h2 style='color: #d4af37;'>Upcoming Event Reminder</h2>
                        <p>Hello, this is a reminder for your event: <strong>{ev.Name}</strong></p>
                        <p><strong>Date & Time:</strong> {ev.Date.ToString("yyyy-MM-dd HH:mm")} (UTC)</p>
                        <p><strong>Category:</strong> {ev.Category}</p>
                        {(string.IsNullOrWhiteSpace(ev.Description) ? "" : $"<p><strong>Description:</strong> {ev.Description}</p>")}
                    </div>";

                    await emailService.SendEmailAsync(ev.User.Email, subject, body);

                    ev.EmailNotificationSentAtUtc = DateTime.UtcNow;
                    ev.EmailNotificationLockedAtUtc = null;
                }
                catch (Exception ex)
                {
                    ev.EmailNotificationLockedAtUtc = null;
                    _logger.LogWarning(ex, "[Cycle: {CorrelationId}] Event {EventId} email dispatch failed.", correlationId, ev.Id);
                }

                await dbContext.SaveChangesAsync(cancellationToken);
            }
        }
    }
}
