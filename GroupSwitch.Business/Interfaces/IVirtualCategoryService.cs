using GroupSwitch.Data.Models;

namespace GroupSwitch.Business.Interfaces;

public interface IVirtualCategoryService
{
    Task<List<VirtualCategory>> GetAllAsync();
    Task<VirtualCategory?> GetByIdAsync(int id);
    Task<VirtualCategory> CreateAsync(VirtualCategory category);
    Task<bool> UpdateAsync(int id, VirtualCategory category);
    Task<bool> DeleteAsync(int id);
}
