namespace GroupSwitch.Api.DTOs
{
    public class ChangeRequestResponse
    {
        public int Id { get; set; }
        public int AssignmentId { get; set; }
        public int StudyBlockId { get; set; }
        public int CurrentGroupId { get; set; }
        public int DesiredGroupId { get; set; }
        public string Reason { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
    }
}
