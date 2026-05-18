using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SmartTodoList.Models
{
    public class ChatConversationState
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public Guid Id { get; set; }

        [Required]
        public Guid UserId { get; set; }

        [Required]
        [StringLength(100)]
        public string ConversationId { get; set; } = "default";

        public string? PendingIntent { get; set; }

        public string? SlotsJson { get; set; }

        public string? AmbiguousMatchesJson { get; set; }

        public DateTime LastInteractionUtc { get; set; } = DateTime.UtcNow;

        [Timestamp]
        public byte[]? RowVersion { get; set; }

        [ForeignKey("UserId")]
        public User User { get; set; } = null!;
    }
}
