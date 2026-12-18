using GroupSwitch.Business.Models;

namespace GroupSwitch.Business.Interfaces;

public interface ITimetableService
{
    Task<TimetableCheckResult> CheckChangeAsync(int studentId, int assignmentId, int desiredGroupId);
}
