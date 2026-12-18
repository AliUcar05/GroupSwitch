using GroupSwitch.Data.Models;

namespace GroupSwitch.Business.Interfaces
{
    public interface IStudentActivityService
    {
        Task<List<StudentActivity>> GetAllAsync();

        Task<List<StudentActivity>> GetByStudentAsync(int studentId);

        Task<StudentActivity> CreateAsync(int studentId, int activityId);

        Task<bool> DeleteAsync(int id);
    }
}