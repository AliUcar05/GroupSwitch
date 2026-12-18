namespace GroupSwitch.Business.Models
{
    public class InitialDistributionPreview
    {
        public int StudyBlockId { get; set; }

        public string StudyBlockName { get; set; } = string.Empty;

        public int Seed { get; set; }

        public int EligibleStudents { get; set; }

        public int AlreadyAssigned { get; set; }

        public int ToAssign { get; set; }

        public string PlanHash { get; set; } = string.Empty;

        public List<InitialDistributionGroupLoad> Groups { get; set; } = new();

        public List<InitialDistributionPlacement> Placements { get; set; } = new();
    }

    public class InitialDistributionGroupLoad
    {
        public int GroupId { get; set; }

        public string GroupName { get; set; } = string.Empty;

        public int Capacity { get; set; }

        public int Before { get; set; }

        public int After { get; set; }
    }

    public class InitialDistributionPlacement
    {
        public int StudentId { get; set; }

        public string StudentName { get; set; } = string.Empty;

        public int GroupId { get; set; }

        public string GroupName { get; set; } = string.Empty;
    }
}