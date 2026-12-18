using GroupSwitch.Business.Interfaces;
using GroupSwitch.Business.Models;

namespace GroupSwitch.Tests.Helpers;

public class FakeTimetableService : ITimetableService
{
    private readonly TimetableStatus _status;

    public FakeTimetableService(TimetableStatus status = TimetableStatus.Compatible)
    {
        _status = status;
    }

    public Task<TimetableCheckResult> CheckChangeAsync(int studentId, int assignmentId, int desiredGroupId)
    {
        return Task.FromResult(new TimetableCheckResult
        {
            Status = _status,
            Reason = "Horaire simulé pour les tests."
        });
    }
}
