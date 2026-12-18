using GroupSwitch.Data.Models;
using GroupSwitch.Business.Models;

namespace GroupSwitch.Business.Interfaces;

public interface IChangeRequestService
{
    Task<List<ChangeRequest>> GetAllAsync();
    Task<ChangeRequest?> GetByIdAsync(int id);
    Task<List<ChangeRequest>> GetByStudentAsync(int studentId);
    Task<List<ChangeRequest>> GetPendingAsync();
    Task<ChangeRequest> CreateAsync(int studentId, int assignmentId, int desiredGroupId, string reason);
    Task<TimetableCheckResult?> CheckTimetableAsync(int requestId);
    Task<bool> AcceptAsync(int requestId, bool allowConflict = false, string? justification = null);
    Task<bool> RejectAsync(int requestId);
}
