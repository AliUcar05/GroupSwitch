using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Api.DTOs
{
    public class ActivityDto
    {
        public int Id { get; set; }

        [Required]
        public string Name { get; set; } = string.Empty;

        [Range(1, int.MaxValue)]
        public int StudyBlockId { get; set; }
    }
}
