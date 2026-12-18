using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Api.DTOs
{
    public class PedagogicalGroupDto
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(50)]
        public string Name { get; set; } = string.Empty;

        [Range(1, int.MaxValue)]
        public int Capacity { get; set; }

        [Range(1, int.MaxValue)]
        public int StudyBlockId { get; set; }
    }
}
