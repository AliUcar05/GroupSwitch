using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Api.DTOs
{
    public class ExchangeApplyRequest
    {
        [Required]
        public List<int> RequestIds { get; set; } = new();

        public bool AllowConflict { get; set; }

        [MaxLength(1000)]
        public string? Justification { get; set; }
    }
}
