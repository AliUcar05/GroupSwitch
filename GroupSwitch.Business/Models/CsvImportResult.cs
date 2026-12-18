namespace GroupSwitch.Business.Models;

public record CsvImportError(long Line, string Message);

public class CsvImportResult
{
    public int ImportedCount { get; set; }
    public List<CsvImportError> Errors { get; set; } = [];
    public int ErrorCount => Errors.Count;
}
