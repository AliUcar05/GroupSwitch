using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Api.DTOs
{
    public class StudentDto
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(20)]
        public string StudentNumber { get; set; } = string.Empty;

        [Required]
        public string FirstName { get; set; } = string.Empty;

        [Required]
        public string LastName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [MaxLength(254)]
        public string Email { get; set; } = string.Empty;
    }
}
