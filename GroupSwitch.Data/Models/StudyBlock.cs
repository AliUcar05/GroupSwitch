using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Data.Models
{
    public class StudyBlock
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(50)]
        public string Name { get; set; } = string.Empty;

        public ICollection<PedagogicalGroup> Groups { get; set; } = new List<PedagogicalGroup>();

        public ICollection<Assignment> Assignments { get; set; } = new List<Assignment>();
    }
}