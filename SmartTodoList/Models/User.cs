using System.ComponentModel.DataAnnotations;

namespace SmartTodoList.Models
{
    public class User
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        [MaxLength(255)]
        public string Username { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [MaxLength(255)]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string PasswordHash { get; set; } = string.Empty;

        public string? ProfilePictureUrl { get; set; }

        [StringLength(50)]
        public string ThemePreference { get; set; } = "dark";

        public string? ResetToken { get; set; }
        public DateTime? ResetTokenExpiry { get; set; }

        // Navigation
        public ICollection<TodoTask> TodoTasks { get; set; } = new List<TodoTask>();
        public ICollection<Event> Events { get; set; } = new List<Event>();
    }
}
