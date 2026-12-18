using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Api.DTOs
{
    public class AcceptChangeRequestDto
    {
        public bool AllowConflict { get; set; }

        [MaxLength(1000)]
        public string? Justification { get; set; }
    }
}
