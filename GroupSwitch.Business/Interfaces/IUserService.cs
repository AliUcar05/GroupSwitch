using GroupSwitch.Data.Models;

namespace GroupSwitch.Business.Interfaces
{
    public interface IUserService
    {
        Task<AppUser> CreateAsync(string username, string password, string role, int? studentId);

        Task<AppUser?> LoginAsync(string username, string password);

        Task ChangePasswordAsync(int userId, string currentPassword, string newPassword);
    }
}