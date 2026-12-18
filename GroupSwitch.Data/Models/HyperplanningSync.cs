using System.ComponentModel.DataAnnotations;

namespace GroupSwitch.Data.Models
{
    // Marque les semaines réellement récupérées, même lorsqu'elles sont vides.
    public class HyperplanningSync
    {
        public int Id { get; set; }

        [MaxLength(20)]
        public string AcademicYear { get; set; } = string.Empty;

        [MaxLength(40)]
        public string Promotion { get; set; } = string.Empty;

        public int Week { get; set; }
        public DateTime ImportedAtUtc { get; set; }
        public int EventCount { get; set; }
    }
}
