using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Api.DTOs
{
    public class ScheduledSessionDto
    {
        public int Id { get; set; }

        [Range(1, int.MaxValue)]
        public int ActivityId { get; set; }

        public int? PedagogicalGroupId { get; set; }

        [MaxLength(10)]
        public string? HyperplanningGroupLabel { get; set; }

        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public string? Room { get; set; }
    }
}
