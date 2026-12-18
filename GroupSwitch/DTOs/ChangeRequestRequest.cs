using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Api.DTOs
{
    public class ChangeRequestRequest
    {
        [Range(1, int.MaxValue)]
        public int AssignmentId { get; set; }

        [Range(1, int.MaxValue)]
        public int DesiredGroupId { get; set; }

        [Required]
        [MaxLength(1000)]
        public string Reason { get; set; } = string.Empty;
    }
}
