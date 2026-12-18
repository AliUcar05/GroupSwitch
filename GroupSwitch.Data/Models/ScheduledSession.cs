using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Data.Models
{
    public class ScheduledSession
    {
        public int Id { get; set; }

        public int ActivityId { get; set; }
        public Activity Activity { get; set; } = null!;

        public int? PedagogicalGroupId { get; set; }

        public PedagogicalGroup? PedagogicalGroup { get; set; }

        [MaxLength(10)]
        public string? HyperplanningGroupLabel { get; set; }

        // Heures locales Europe/Brussels, comme dans le planning de la HELB.
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }

        [MaxLength(100)]
        public string? Room { get; set; }

        [MaxLength(300)]
        public string? Teacher { get; set; }

        // NULL pour les séances saisies manuellement.
        [MaxLength(64)]
        public string? SourceKey { get; set; }

        [MaxLength(20)]
        public string? AcademicYear { get; set; }

        public int? HyperplanningWeek { get; set; }

        [MaxLength(160)]
        public string? ExternalId { get; set; }

        public bool IsCancelled { get; set; }

        [MaxLength(300)]
        public string? CancellationReason { get; set; }

        public DateTime? ImportedAtUtc { get; set; }
    }
}
