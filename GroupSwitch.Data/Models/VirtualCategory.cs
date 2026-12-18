using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Data.Models
{
    public class VirtualCategory
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(50)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(200)]
        public string? Description { get; set; }

        public ICollection<StudentVirtualCategory> StudentVirtualCategories { get; set; } = new List<StudentVirtualCategory>();
    }
}