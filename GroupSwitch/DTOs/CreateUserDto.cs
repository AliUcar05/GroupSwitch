using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Api.DTOs
{
    public class CreateUserDto
    {
        [Required]
        public string Username { get; set; } = string.Empty;

        [Required]
        [MinLength(12)]
        public string Password { get; set; } = string.Empty;

        [Required]
        public string Role { get; set; } = string.Empty;

        public int? StudentId { get; set; }
    }
}