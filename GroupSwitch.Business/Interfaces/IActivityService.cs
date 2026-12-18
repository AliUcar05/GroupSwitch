using GroupSwitch.Data.Models;

namespace GroupSwitch.Business.Interfaces;

public interface IActivityService
{
    Task<List<Activity>> GetAllAsync();
    Task<Activity?> GetByIdAsync(int id);
    Task<Activity> CreateAsync(Activity activity);
    Task<bool> UpdateAsync(int id, Activity activity);
    Task<bool> DeleteAsync(int id);
}
