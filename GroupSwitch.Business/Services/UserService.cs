using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    public class UserService : IUserService
    {
        private readonly GroupSwitchDbContext _context;
        private readonly IPasswordHasher<AppUser> _passwordHasher;

        public UserService(
            GroupSwitchDbContext context,
            IPasswordHasher<AppUser> passwordHasher)
        {
            _context = context;
            _passwordHasher = passwordHasher;
        }

        public async Task<AppUser> CreateAsync(
            string username,
            string password,
            string role,
            int? studentId)
        {
            if (string.IsNullOrWhiteSpace(username) ||
                string.IsNullOrWhiteSpace(password))
            {
                throw new InvalidOperationException(
                    "Username and password are required.");
            }

            if (password.Length < 8)
            {
                throw new InvalidOperationException(
                    "The password must contain at least 8 characters.");
            }

            if (role != "Student" && role != "Coordinator")
            {
                throw new InvalidOperationException(
                    "The role must be Student or Coordinator.");
            }

            username = username.Trim().ToLowerInvariant();

            bool exists = await _context.Users
                .AnyAsync(u => u.Username == username);

            if (exists)
            {
                throw new InvalidOperationException(
                    "This username is already taken.");
            }

            if (role == "Student")
            {
                if (studentId == null)
                {
                    throw new InvalidOperationException(
                        "A student account must be linked to a student.");
                }

                bool studentExists = await _context.Students
                    .AnyAsync(s => s.Id == studentId);

                if (!studentExists)
                {
                    throw new InvalidOperationException(
                        "The student linked to this account does not exist.");
                }

                bool accountExists = await _context.Users
                    .AnyAsync(u => u.StudentId == studentId);

                if (accountExists)
                {
                    throw new InvalidOperationException(
                        "This student already has a user account.");
                }
            }
            else
            {
                if (studentId != null)
                {
                    throw new InvalidOperationException(
                        "A coordinator account must not be linked to a student.");
                }
            }

            var user = new AppUser
            {
                Username = username,
                Role = role,
                StudentId = studentId
            };

            user.PasswordHash = _passwordHasher.HashPassword(user, password);

            _context.Users.Add(user);

            await _context.SaveChangesAsync();

            return user;
        }

        public async Task ChangePasswordAsync(int userId, string currentPassword, string newPassword)
        {
            if (string.IsNullOrEmpty(currentPassword))
                throw new InvalidOperationException("Current password is required.");

            if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 8 || newPassword.Length > 128)
                throw new InvalidOperationException("New password must contain between 8 and 128 characters.");

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId)
                ?? throw new KeyNotFoundException("Account not found.");

            var currentResult = _passwordHasher.VerifyHashedPassword(
                user, user.PasswordHash, currentPassword);

            if (currentResult == PasswordVerificationResult.Failed)
                throw new InvalidOperationException("Current password is incorrect.");

            if (_passwordHasher.VerifyHashedPassword(user, user.PasswordHash, newPassword)
                != PasswordVerificationResult.Failed)
                throw new InvalidOperationException("Choose a new password different from the current password.");

            user.PasswordHash = _passwordHasher.HashPassword(user, newPassword);
            await _context.SaveChangesAsync();
        }

        public async Task<AppUser?> LoginAsync(string username, string password)
        {
            if (string.IsNullOrWhiteSpace(username) ||
                string.IsNullOrWhiteSpace(password))
            {
                return null;
            }

            username = username.Trim().ToLowerInvariant();

            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.Username == username);

            if (user == null)
            {
                return null;
            }

            var result = _passwordHasher.VerifyHashedPassword(
                user,
                user.PasswordHash,
                password);

            if (result == PasswordVerificationResult.Failed)
            {
                return null;
            }

            return user;
        }
    }
}