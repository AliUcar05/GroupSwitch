using GroupSwitch.Data.Models;

namespace GroupSwitch.Business.Interfaces;

public interface IPedagogicalGroupService
{
    Task<List<PedagogicalGroup>> GetAllAsync();
    Task<PedagogicalGroup?> GetByIdAsync(int id);
    Task<PedagogicalGroup> CreateAsync(PedagogicalGroup group);
    Task<bool> UpdateAsync(int id, PedagogicalGroup group);
    Task<bool> DeleteAsync(int id);
}
