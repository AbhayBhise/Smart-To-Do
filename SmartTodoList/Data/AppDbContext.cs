using Microsoft.EntityFrameworkCore;
using SmartTodoList.Models;

namespace SmartTodoList.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<User> Users { get; set; }
        public DbSet<TodoTask> TodoTasks { get; set; }
        public DbSet<Event> Events { get; set; }
        public DbSet<ChatConversationState> ChatConversationStates { get; set; }
        public DbSet<ChatShortcut> ChatShortcuts { get; set; }
        public DbSet<ChatActionLog> ChatActionLogs { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // User configuration
            modelBuilder.Entity<User>(entity =>
            {
                entity.ToTable("Users");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Username).IsRequired().HasMaxLength(255);
                entity.Property(e => e.Email).IsRequired().HasMaxLength(255);
                entity.Property(e => e.PasswordHash).IsRequired();
                entity.HasIndex(e => e.Username).IsUnique();
                entity.HasIndex(e => e.Email).IsUnique();
            });

            // TodoTask configuration
            modelBuilder.Entity<TodoTask>(entity =>
            {
                entity.ToTable("TodoTasks");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Title).IsRequired().HasMaxLength(255);
                entity.Property(e => e.Description).HasColumnType("TEXT");
                
                // Map Enum to Int
                entity.Property(e => e.Priority).HasConversion<int>();

                entity.HasOne(d => d.User)
                    .WithMany(p => p.TodoTasks)
                    .HasForeignKey(d => d.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Event configuration
            modelBuilder.Entity<Event>(entity =>
            {
                entity.ToTable("Events");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(255);
                entity.Property(e => e.Description).HasColumnType("TEXT");
                entity.Property(e => e.ColorHex).HasMaxLength(7).HasDefaultValue("#FFD700");

                entity.HasOne(d => d.User)
                    .WithMany(p => p.Events)
                    .HasForeignKey(d => d.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // ChatConversationState configuration
            modelBuilder.Entity<ChatConversationState>(entity =>
            {
                entity.ToTable("ChatConversationStates");
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => new { e.UserId, e.ConversationId }).IsUnique();
                
                entity.HasOne(d => d.User)
                    .WithMany()
                    .HasForeignKey(d => d.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // ChatShortcut configuration
            modelBuilder.Entity<ChatShortcut>(entity =>
            {
                entity.ToTable("ChatShortcuts");
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => new { e.UserId, e.Keyword }).IsUnique();

                entity.HasOne(d => d.User)
                    .WithMany()
                    .HasForeignKey(d => d.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // ChatActionLog configuration
            modelBuilder.Entity<ChatActionLog>(entity =>
            {
                entity.ToTable("ChatActionLogs");
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => e.UserId);

                entity.HasOne(d => d.User)
                    .WithMany()
                    .HasForeignKey(d => d.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Trigger Time Indexes
            modelBuilder.Entity<TodoTask>().HasIndex(t => t.EmailNotificationTriggerTimeUtc);
            modelBuilder.Entity<TodoTask>().HasIndex(t => t.InAppAlertNotificationTriggerTimeUtc);
            modelBuilder.Entity<Event>().HasIndex(e => e.EmailNotificationTriggerTimeUtc);
            modelBuilder.Entity<Event>().HasIndex(e => e.InAppAlertNotificationTriggerTimeUtc);
        }

        public override int SaveChanges()
        {
            ProcessRemindersBeforeSave();
            return base.SaveChanges();
        }

        public override Task<int> SaveChangesAsync(System.Threading.CancellationToken cancellationToken = default)
        {
            ProcessRemindersBeforeSave();
            return base.SaveChangesAsync(cancellationToken);
        }

        private void ProcessRemindersBeforeSave()
        {
            var entries = ChangeTracker.Entries();
            foreach (var entry in entries)
            {
                if (entry.State == EntityState.Added || entry.State == EntityState.Modified)
                {
                    if (entry.Entity is TodoTask task)
                    {
                        bool isNew = entry.State == EntityState.Added;
                        
                        // Check if relevant fields changed:
                        bool dueDateModified = entry.Property(nameof(TodoTask.DueDate)).IsModified;
                        bool emailTypeModified = entry.Property(nameof(TodoTask.EmailNotificationType)).IsModified;
                        bool emailOffsetModified = entry.Property(nameof(TodoTask.EmailNotificationOffsetMinutes)).IsModified;
                        bool emailSpecificModified = entry.Property(nameof(TodoTask.EmailSpecificDateTimeUtc)).IsModified;
                        
                        bool inAppTypeModified = entry.Property(nameof(TodoTask.InAppAlertNotificationType)).IsModified;
                        bool inAppOffsetModified = entry.Property(nameof(TodoTask.InAppAlertNotificationOffsetMinutes)).IsModified;
                        bool inAppSpecificModified = entry.Property(nameof(TodoTask.InAppAlertSpecificDateTimeUtc)).IsModified;
                        
                        bool isCompletedModified = entry.Property(nameof(TodoTask.IsCompleted)).IsModified;

                        bool shouldRecalculateEmail = isNew || dueDateModified || emailTypeModified || emailOffsetModified || emailSpecificModified || isCompletedModified;
                        bool shouldRecalculateInApp = isNew || dueDateModified || inAppTypeModified || inAppOffsetModified || inAppSpecificModified || isCompletedModified;

                        // Reset sent flag if trigger properties change
                        if (dueDateModified || emailTypeModified || emailOffsetModified || emailSpecificModified)
                        {
                            task.EmailNotificationSentAtUtc = null;
                            task.EmailNotificationAttempts = 0;
                            task.EmailNotificationLockedAtUtc = null;
                            task.LastEmailAttemptAtUtc = null;
                        }

                        if (dueDateModified || inAppTypeModified || inAppOffsetModified || inAppSpecificModified)
                        {
                            task.InAppAlertSentAtUtc = null;
                        }

                        if (shouldRecalculateEmail || shouldRecalculateInApp)
                        {
                            task.UpdateTriggerTimes();
                        }
                    }
                    else if (entry.Entity is Event ev)
                    {
                        bool isNew = entry.State == EntityState.Added;

                        bool dateModified = entry.Property(nameof(Event.Date)).IsModified;
                        bool emailTypeModified = entry.Property(nameof(Event.EmailNotificationType)).IsModified;
                        bool emailOffsetModified = entry.Property(nameof(Event.EmailNotificationOffsetMinutes)).IsModified;
                        bool emailSpecificModified = entry.Property(nameof(Event.EmailSpecificDateTimeUtc)).IsModified;
                        
                        bool inAppTypeModified = entry.Property(nameof(Event.InAppAlertNotificationType)).IsModified;
                        bool inAppOffsetModified = entry.Property(nameof(Event.InAppAlertNotificationOffsetMinutes)).IsModified;
                        bool inAppSpecificModified = entry.Property(nameof(Event.InAppAlertSpecificDateTimeUtc)).IsModified;

                        bool shouldRecalculateEmail = isNew || dateModified || emailTypeModified || emailOffsetModified || emailSpecificModified;
                        bool shouldRecalculateInApp = isNew || dateModified || inAppTypeModified || inAppOffsetModified || inAppSpecificModified;

                        // Reset sent flags if trigger properties change
                        if (dateModified || emailTypeModified || emailOffsetModified || emailSpecificModified)
                        {
                            ev.EmailNotificationSentAtUtc = null;
                            ev.EmailNotificationAttempts = 0;
                            ev.EmailNotificationLockedAtUtc = null;
                            ev.LastEmailAttemptAtUtc = null;
                        }

                        if (dateModified || inAppTypeModified || inAppOffsetModified || inAppSpecificModified)
                        {
                            ev.InAppAlertSentAtUtc = null;
                        }

                        if (shouldRecalculateEmail || shouldRecalculateInApp)
                        {
                            ev.UpdateTriggerTimes();
                        }
                    }
                }
            }
        }
    }
}
