namespace GroupSwitch.Api.Hyperplanning;

public sealed class HyperplanningSyncRequest
{
    public string[] Promotions { get; set; } = ["IODA B1", "IODA B2", "IODA B3"];
    public int FromWeek { get; set; } = 8;
    public int ToWeek { get; set; } = 14;
}

public sealed record HyperplanningSyncProgress(
    string Promotion,
    int Week,
    bool Imported,
    int SessionsImported,
    string Message);

public sealed record HyperplanningSyncStatus(
    bool Running,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    string State,
    IReadOnlyList<HyperplanningSyncProgress> Results,
    string? Error);
