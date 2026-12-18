using GroupSwitch.Data.Models;

namespace GroupSwitch.Business.Interfaces;

public interface IStudentVirtualCategoryService
{
    Task<List<StudentVirtualCategory>> GetAllAsync();
    Task<List<StudentVirtualCategory>> GetByStudentAsync(int studentId);
    Task<StudentVirtualCategory> CreateAsync(int studentId, int categoryId);
    Task<bool> DeleteAsync(int id);
}
