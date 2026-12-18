namespace GroupSwitch.Business.Models
{
    public class AiRequestAnalysis
    {
        public string Summary { get; set; } = string.Empty;
        public List<string> Preferences { get; set; } = new();
        public List<string> HardConstraints { get; set; } = new();
        public List<string> MentionedActivities { get; set; } = new();
        public List<string> RequiredActivities { get; set; } = new();
        public List<string> Uncertainties { get; set; } = new();
        public List<AiTimePreference> TimePreferences { get; set; } = new();
    }

    public class AiTimePreference
    {
        public string Kind { get; set; } = string.Empty; // avoid / prefer
        public string Day { get; set; } = string.Empty;  // Monday ... Sunday / Any
        public string StartTime { get; set; } = string.Empty; // HH:mm
        public string EndTime { get; set; } = string.Empty;   // HH:mm
        public bool Mandatory { get; set; }
    }
}
