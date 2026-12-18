namespace GroupSwitch.Business.Interfaces;

public interface IGroupPdfService
{
    Task<byte[]> ExportGroupsPdfAsync(
        int studyBlockId,
        int? groupId = null);
}