using GroupSwitch.Business.Models;

namespace GroupSwitch.Business.Interfaces
{
    public interface IInitialDistributionService
    {
        Task<InitialDistributionPreview> PreviewAsync(int studyBlockId, int seed);

        Task<int> ApplyAsync(int studyBlockId, int seed, string expectedPlanHash);
    }
}