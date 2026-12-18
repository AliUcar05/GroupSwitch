namespace GroupSwitch.Business.Interfaces
{
    public interface IHyperplanningImportService
    {
        Task<int> ImportAsync(string promotion, int week, string json,
            bool confirmEmptyWeek = false, CancellationToken cancellationToken = default);
    }
}
