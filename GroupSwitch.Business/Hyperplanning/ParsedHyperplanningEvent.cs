namespace GroupSwitch.Business.Hyperplanning
{
    public class ParsedHyperplanningEvent
    {
        public string ExternalId { get; set; } = string.Empty;
        public int Week { get; set; }
        public string? GroupLabel { get; set; }
        public string Subject { get; set; } = string.Empty;
        public string? Teachers { get; set; }
        public string? Rooms { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public bool IsCancelled { get; set; }
        public string? CancellationReason { get; set; }
    }
}
