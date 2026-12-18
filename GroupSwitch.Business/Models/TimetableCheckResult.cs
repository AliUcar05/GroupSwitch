namespace GroupSwitch.Business.Models;

public enum TimetableStatus
{
    Compatible,
    Conflict,
    Unknown
}

public class TimetableCheckResult
{
    public TimetableStatus Status { get; set; }
    public string Reason { get; set; } = string.Empty;
}
