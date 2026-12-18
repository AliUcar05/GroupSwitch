namespace GroupSwitch.Data.Models
{
    public class StudentVirtualCategory
    {
        public int Id { get; set; }

        public int StudentId { get; set; }

        public Student Student { get; set; } = null!;

        public int VirtualCategoryId { get; set; }

        public VirtualCategory VirtualCategory { get; set; } = null!;
    }
}