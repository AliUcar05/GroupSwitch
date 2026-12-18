using GroupSwitch.Business.Models;

namespace GroupSwitch.Business.Interfaces
{
    public interface IAiAnalysisService
    {
        Task<AiRequestAnalysis> AnalyzeAsync(string motif);
    }
}