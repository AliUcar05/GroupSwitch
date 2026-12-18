namespace GroupSwitch.Business.Models
{
    public class SolutionSearchResult
    {
        public int ChangeRequestId { get; set; }
        public bool AiAvailable { get; set; }
        public string? AiWarning { get; set; }
        public AiRequestAnalysis? Analysis { get; set; }
        public List<GroupSolution> Groups { get; set; } = new();
        public List<ExchangeSolution> Exchanges { get; set; } = new();
    }

    public class GroupSolution
    {
        public int GroupId { get; set; }
        public string GroupName { get; set; } = string.Empty;
        public bool RequestedGroup { get; set; }
        public int Capacity { get; set; }
        public int StudentsCount { get; set; }
        public bool HasSpace { get; set; }
        public TimetableStatus TimetableStatus { get; set; }
        public string TimetableReason { get; set; } = string.Empty;
        public int SoftPreferenceViolations { get; set; }
        public List<string> Warnings { get; set; } = new();
        public bool TechnicallyPossible { get; set; }
        public bool NeedsCoordinatorReview { get; set; } = true;
    }

    public class ExchangeSolution
    {
        public List<int> RequestIds { get; set; } = new();
        public bool TimetablesCompatible { get; set; }
        public List<string> Warnings { get; set; } = new();
    }
}
