namespace GroupSwitch.Data.Models
{
    public class NotificationRead
    {
        public int NotificationId { get; set; }

        public string UserId { get; set; } = "";

        public DateTime ReadAt { get; set; } = DateTime.UtcNow;
    }
}