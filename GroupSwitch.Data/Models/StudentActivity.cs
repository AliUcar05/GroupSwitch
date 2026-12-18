namespace GroupSwitch.Data.Models
{
    public class StudentActivity
    {
        public int Id { get; set; }

        public int StudentId { get; set; }

        public int ActivityId { get; set; }

        public Student Student { get; set; } = null!;

        public Activity Activity { get; set; } = null!;
    }
}