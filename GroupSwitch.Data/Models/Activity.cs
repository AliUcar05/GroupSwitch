using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Data.Models
{
    public class Activity
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public int StudyBlockId { get; set; }

        public StudyBlock StudyBlock { get; set; } = null!;

        public ICollection<StudentActivity> StudentActivities { get; set; } = new List<StudentActivity>();

        public ICollection<ScheduledSession> ScheduledSessions { get; set; } = new List<ScheduledSession>();
    }
}