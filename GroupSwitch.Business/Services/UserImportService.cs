using System.Text;
using System.Text.RegularExpressions;
using GroupSwitch.Business.Csv;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Business.Models;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services;

public class UserImportService : IUserImportService
{
    private readonly GroupSwitchDbContext _context;
    private readonly IPasswordHasher<AppUser> _passwordHasher;

    public UserImportService(GroupSwitchDbContext context, IPasswordHasher<AppUser> passwordHasher)
    {
        _context = context;
        _passwordHasher = passwordHasher;
    }

    public async Task<CsvImportResult> ImportStudentUsersAsync(Stream file, string temporaryPassword)
    {
        if (string.IsNullOrWhiteSpace(temporaryPassword) ||
            temporaryPassword.Length < 8 || temporaryPassword.Length > 128)
            throw new InvalidOperationException(
                "Configure UserImport:TemporaryPassword in User Secrets (8 to 128 characters).");

        using var reader = new StreamReader(
            file, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true),
            detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var csv = await reader.ReadToEndAsync();
        var rows = CsvFormat.Parse(csv);
        if (rows.Count == 0 || rows[0].Error != null || rows[0].Values.Length != 2 ||
            !rows[0].Values[0].Trim().Equals("StudentNumber", StringComparison.OrdinalIgnoreCase) ||
            !rows[0].Values[1].Trim().Equals("Username", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "Expected CSV header: StudentNumber;Username (semicolon separator).");

        var result = new CsvImportResult();
        var seenNumbers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows.Skip(1))
        {
            if (row.Error != null || row.Values.Length != 2)
            {
                result.Errors.Add(new CsvImportError(row.Line, row.Error ?? "Deux colonnes sont attendues."));
                continue;
            }

            var studentNumber = row.Values[0].Trim();
            var username = row.Values[1].Trim().ToLowerInvariant();

            if (studentNumber.Length == 0 || studentNumber.Length > 20 ||
                !Regex.IsMatch(username, @"^[a-z0-9][a-z0-9._-]{2,49}$", RegexOptions.CultureInvariant))
            {
                result.Errors.Add(new CsvImportError(row.Line,
                    "Invalid student number or username (3 to 50 characters: a-z, 0-9, . _ -)."));
                continue;
            }

            if (!seenNumbers.Add(studentNumber) || !seenNames.Add(username))
            {
                result.Errors.Add(new CsvImportError(row.Line, "Doublon dans le fichier CSV."));
                continue;
            }

            var student = await _context.Students.AsNoTracking()
                .FirstOrDefaultAsync(s => s.StudentNumber.ToUpper() == studentNumber.ToUpper());
            if (student == null)
            {
                result.Errors.Add(new CsvImportError(row.Line,
                    $"Student number '{studentNumber}' was not found. Import students first."));
                continue;
            }

            if (await _context.Users.AnyAsync(u => u.StudentId == student.Id || u.Username == username))
            {
                result.Errors.Add(new CsvImportError(row.Line,
                    "This student already has an account, or the username is taken."));
                continue;
            }

            // Jamais de mot de passe en clair dans la DB, le CSV, la réponse ou les logs.
            var user = new AppUser
            {
                Username = username,
                Role = "Student", // Le fichier CSV ne peut jamais créer un Coordinator.
                StudentId = student.Id
            };
            user.PasswordHash = _passwordHasher.HashPassword(user, temporaryPassword);
            _context.Users.Add(user);

            try
            {
                await _context.SaveChangesAsync();
                result.ImportedCount++;
            }
            catch (DbUpdateException)
            {
                _context.Entry(user).State = EntityState.Detached;
                result.Errors.Add(new CsvImportError(row.Line,
                    "Cannot create the account (username or student account already exists)."));
            }
        }

        return result;
    }
}
