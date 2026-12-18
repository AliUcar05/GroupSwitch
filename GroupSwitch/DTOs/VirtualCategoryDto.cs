using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Api.DTOs
{
    public class VirtualCategoryDto
    {
        public int Id { get; set; }

        [Required]
        public string Name { get; set; } = string.Empty;

        public string? Description { get; set; }
    }
}
