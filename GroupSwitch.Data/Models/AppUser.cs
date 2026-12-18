using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Data.Models
{
    public class AppUser
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string Username { get; set; } = string.Empty;

        [Required]
        public string PasswordHash { get; set; } = string.Empty;

        [Required]
        public string Role { get; set; } = string.Empty;

        public int? StudentId { get; set; }

        public Student? Student { get; set; }
    }
}