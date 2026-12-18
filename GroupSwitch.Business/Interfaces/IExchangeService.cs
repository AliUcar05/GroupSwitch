using GroupSwitch.Business.Models;

namespace GroupSwitch.Business.Interfaces;

public interface IExchangeService
{
    Task<List<ExchangeProposal>> FindCyclesAsync(int studyBlockId);
    Task ApplyCycleAsync(IReadOnlyCollection<int> requestIds,
        bool allowConflict = false, string? justification = null);
}
