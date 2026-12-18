using GroupSwitch.Business.Services;
using GroupSwitch.Data.Models;
using GroupSwitch.Tests.Helpers;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Tests.Services;

public class AssignmentServiceTests
{
    [Fact]
    public async Task Create_SameStudentSameBlock_Refuse()
    {
        using var context = TestDbContextFactory.Create();
        await TestDataSeeder.SeedAsync(context, 1);
        var service = new AssignmentService(context, new FakeTimetableService());

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(
            new Assignment { StudentId = 1, GroupId = 2 }));

        Assert.Single(await context.Assignments.ToListAsync());
    }

    [Fact]
    public async Task Create_FullGroup_Refuse()
    {
        using var context = TestDbContextFactory.Create();
        await TestDataSeeder.SeedAsync(context, 1);
        var service = new AssignmentService(context, new FakeTimetableService());

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(
            new Assignment { StudentId = 2, GroupId = 1 }));

        Assert.Equal(1, await context.Assignments.CountAsync(a => a.GroupId == 1));
    }

    [Fact]
    public async Task Update_DifferentBlock_Refuse()
    {
        using var context = TestDbContextFactory.Create();
        await TestDataSeeder.SeedAsync(context, 1);
        await TestDataSeeder.AddSecondBlockAsync(context);
        var service = new AssignmentService(context, new FakeTimetableService());

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateAsync(1,
            new Assignment { StudentId = 1, GroupId = 4 }));

        var assignment = await context.Assignments.SingleAsync();
        Assert.Equal(1, assignment.GroupId);
        Assert.Equal(1, assignment.StudyBlockId);
    }
}
