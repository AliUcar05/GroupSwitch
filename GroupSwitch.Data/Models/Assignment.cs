namespace GroupSwitch.Data.Models
{
    public class Assignment
    {
        public int Id { get; set; }

        public int StudentId { get; set; }

        public Student Student { get; set; } = null!;

        public int GroupId { get; set; }

        public PedagogicalGroup Group { get; set; } = null!;

        public int StudyBlockId { get; set; }

        public StudyBlock StudyBlock { get; set; } = null!;
    }
}