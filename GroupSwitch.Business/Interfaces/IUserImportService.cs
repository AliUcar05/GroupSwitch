using GroupSwitch.Business.Models;

namespace GroupSwitch.Business.Interfaces;

public interface IUserImportService
{
    Task<CsvImportResult> ImportStudentUsersAsync(Stream file, string temporaryPassword);
}
