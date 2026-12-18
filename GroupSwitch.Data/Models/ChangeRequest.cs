using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Data.Models
{
    public class ChangeRequest
    {
        public int Id { get; set; }

        public int AssignmentId { get; set; }

        public Assignment Assignment { get; set; } = null!;

        public int StudyBlockId { get; set; }

        public int CurrentGroupId { get; set; }

        public PedagogicalGroup CurrentGroup { get; set; } = null!;

        public int DesiredGroupId { get; set; }

        public PedagogicalGroup DesiredGroup { get; set; } = null!;

        [Required]
        [MaxLength(1000)]
        public string Reason { get; set; } = string.Empty;

        public ChangeRequestStatus Status { get; set; } = ChangeRequestStatus.Pending;
    }

    public enum ChangeRequestStatus
    {
        Pending,
        Accepted,
        Rejected
    }
}