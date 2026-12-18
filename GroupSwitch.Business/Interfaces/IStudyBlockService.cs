using GroupSwitch.Data.Models;

namespace GroupSwitch.Business.Interfaces;

public interface IStudyBlockService
{
    Task<List<StudyBlock>> GetAllAsync();
    Task<StudyBlock?> GetByIdAsync(int id);
    Task<StudyBlock> CreateAsync(StudyBlock block);
    Task<bool> UpdateAsync(int id, StudyBlock block);
    Task<bool> DeleteAsync(int id);
}
