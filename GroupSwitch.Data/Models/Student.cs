using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Data.Models
{
    public class Student
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(20)]
        public string StudentNumber { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string LastName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [MaxLength(254)]
        public string Email { get; set; } = string.Empty;

        public ICollection<Assignment> Assignments { get; set; } = new List<Assignment>();
        public ICollection<StudentActivity> StudentActivities { get; set; } = new List<StudentActivity>();

        public ICollection<StudentVirtualCategory> StudentVirtualCategories { get; set; } = new List<StudentVirtualCategory>();
    }
}