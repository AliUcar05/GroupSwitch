using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Api.DTOs
{
    public class StudentVirtualCategoryDto
    {
        public int Id { get; set; }

        [Range(1, int.MaxValue)]
        public int StudentId { get; set; }

        [Range(1, int.MaxValue)]
        public int VirtualCategoryId { get; set; }
    }
}
