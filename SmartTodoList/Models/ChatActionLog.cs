using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SmartTodoList.Models
{
    public class ChatActionLog
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        public Guid UserId { get; set; }

        [Required]
        [StringLength(50)]
        public string ActionType { get; set; } = string.Empty;

        public string? DetailsJson { get; set; }

        public string? SnapshotJson { get; set; }

        public string? TraceJson { get; set; }

        public bool IsReverted { get; set; } = false;

        public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;

        public double ExecutionTimeMs { get; set; }

        [ForeignKey("UserId")]
        public User User { get; set; } = null!;
    }
}
