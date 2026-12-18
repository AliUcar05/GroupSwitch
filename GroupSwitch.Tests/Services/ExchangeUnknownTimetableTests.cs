using GroupSwitch.Business.Models;
using GroupSwitch.Business.Services;
using GroupSwitch.Data.Models;
using GroupSwitch.Tests.Helpers;

namespace GroupSwitch.Tests.Services;

public class ExchangeUnknownTimetableTests
{
    [Fact]
    public async Task ApplyCycle_RejectsUnknownTimetable_ForAnyParticipant()
    {
        using var db = TestDbContextFactory.Create();
        await TestDataSeeder.SeedAsync(db, 2);
        var requests = new ChangeRequestService(db, new FakeTimetableService());
        var first = await requests.CreateAsync(1, 1, 2, "Échange");
        var second = await requests.CreateAsync(2, 2, 1, "Échange");
        var service = new ExchangeService(db, new FakeTimetableService(TimetableStatus.Unknown));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ApplyCycleAsync(new[] { first.Id, second.Id }));

        Assert.Equal(1, (await db.Assignments.FindAsync(1))!.GroupId);
        Assert.Equal(2, (await db.Assignments.FindAsync(2))!.GroupId);
    }
}
