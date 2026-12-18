using GroupSwitch.Data.Models;

namespace GroupSwitch.Business.Interfaces;

public interface IAssignmentService
{
    Task<List<Assignment>> GetAllAsync();
    Task<Assignment?> GetByIdAsync(int id);
    Task<Assignment> CreateAsync(Assignment assignment);
    Task<bool> UpdateAsync(int id, Assignment assignment);
    Task<bool> DeleteAsync(int id);
}
