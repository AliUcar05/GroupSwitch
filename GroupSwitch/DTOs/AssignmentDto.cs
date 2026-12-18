using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Api.DTOs
{
    public class AssignmentDto
    {
        public int Id { get; set; }

        [Range(1, int.MaxValue)]
        public int StudentId { get; set; }

        [Range(1, int.MaxValue)]
        public int GroupId { get; set; }
        public int StudyBlockId { get; set; }

    }
}
