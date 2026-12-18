using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Data.Models
{
    public class PedagogicalGroup
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(50)]
        public string Name { get; set; } = string.Empty;

        [Range(1, int.MaxValue)]
        public int Capacity { get; set; }

        public int StudyBlockId { get; set; }

        public StudyBlock StudyBlock { get; set; } = null!;

        public ICollection<Assignment> Assignments { get; set; } = new List<Assignment>();

        public ICollection<ScheduledSession> ScheduledSessions { get; set; } = new List<ScheduledSession>();
    }
}