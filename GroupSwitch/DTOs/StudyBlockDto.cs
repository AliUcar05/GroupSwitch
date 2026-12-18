using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Api.DTOs
{
    public class StudyBlockDto
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(50)]
        public string Name { get; set; } = string.Empty;
    }
}
