namespace GroupSwitch.Data.Models
{
    public class Notification
    {
        public int Id { get; set; }

        public int? StudentId { get; set; }

        public bool ForCoordinators { get; set; }

        public int ChangeRequestId { get; set; }

        public int StudyBlockId { get; set; }

        public string Title { get; set; } = "";

        public string Message { get; set; } = "";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}