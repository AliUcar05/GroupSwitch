using GroupSwitch.Business.Models;

namespace GroupSwitch.Business.Interfaces;

public interface ICsvService
{
    Task<CsvImportResult> ImportStudentsAsync(Stream file);
    Task<CsvImportResult> ImportGroupsAsync(Stream file);
    Task<CsvImportResult> ImportActivitiesAsync(Stream file);
    Task<CsvImportResult> ImportAssignmentsAsync(Stream file);
    Task<CsvImportResult> ImportStudentActivitiesAsync(Stream file);
    Task<byte[]> ExportGroupsAsync(int studyBlockId, int? groupId = null);
}
