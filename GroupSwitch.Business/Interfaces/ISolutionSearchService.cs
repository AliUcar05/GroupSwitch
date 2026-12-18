using GroupSwitch.Business.Models;

namespace GroupSwitch.Business.Interfaces
{
    public interface ISolutionSearchService
    {
        Task<SolutionSearchResult> FindSolutionsAsync(int changeRequestId);
    }
}
