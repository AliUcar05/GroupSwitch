using GroupSwitch.Data.Models;

namespace GroupSwitch.Business.Interfaces;

public interface IScheduledSessionService
{
    Task<List<ScheduledSession>> GetAllAsync();
    Task<ScheduledSession?> GetByIdAsync(int id);
    Task<ScheduledSession> CreateAsync(ScheduledSession session);
    Task<bool> UpdateAsync(int id, ScheduledSession session);
    Task<bool> DeleteAsync(int id);
}
