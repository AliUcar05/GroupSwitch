namespace GroupSwitch.Business.Hyperplanning
{
    public class HyperplanningOptions
    {
        public bool IncludePastSessions { get; set; }
        public string AcademicYear { get; set; } = "2026-2027";
        public DateTime FromDate { get; set; } = new(2026, 11, 2);
        public DateTime UntilExclusive { get; set; } = new(2026, 12, 21);
    }
}
