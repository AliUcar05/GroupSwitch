using GroupSwitch.Business.Services;
using GroupSwitch.Data.Models;
using GroupSwitch.Tests.Helpers;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Tests.Services;

public class ExchangeServiceTests
{
    [Fact]
    public async Task FindCycles_TwoStudents_FindsCycle()
    {
        using var context = TestDbContextFactory.Create();
        await TestDataSeeder.SeedAsync(context, 2);
        var requestService = new ChangeRequestService(context, new FakeTimetableService());
        var bob = await requestService.CreateAsync(1, 1, 2, "Bob : G1 vers G2");
        var alice = await requestService.CreateAsync(2, 2, 1, "Alice : G2 vers G1");
        var service = new ExchangeService(context, new FakeTimetableService());

        var cycles = await service.FindCyclesAsync(1);

        Assert.Contains(cycles, c => c.RequestIds.Count == 2 &&
            c.RequestIds.Contains(bob.Id) && c.RequestIds.Contains(alice.Id));
    }

    [Fact]
    public async Task FindCycles_ThreeStudents_FindsCycle()
    {
        using var context = TestDbContextFactory.Create();
        await TestDataSeeder.SeedAsync(context);
        var requestService = new ChangeRequestService(context, new FakeTimetableService());
        var bob = await requestService.CreateAsync(1, 1, 2, "Bob");
        var alice = await requestService.CreateAsync(2, 2, 3, "Alice");
        var cesar = await requestService.CreateAsync(3, 3, 1, "Cesar");
        var service = new ExchangeService(context, new FakeTimetableService());

        var cycles = await service.FindCyclesAsync(1);

        Assert.Contains(cycles, c => c.RequestIds.Count == 3 &&
            c.RequestIds.Contains(bob.Id) && c.RequestIds.Contains(alice.Id) &&
            c.RequestIds.Contains(cesar.Id));
    }

    [Fact]
    public async Task ApplyCycle_TwoStudents_MovesBothAndAcceptsRequests()
    {
        using var context = TestDbContextFactory.Create();
        await TestDataSeeder.SeedAsync(context, 2);
        var requestService = new ChangeRequestService(context, new FakeTimetableService());
        var bob = await requestService.CreateAsync(1, 1, 2, "Bob");
        var alice = await requestService.CreateAsync(2, 2, 1, "Alice");
        var service = new ExchangeService(context, new FakeTimetableService());

        await service.ApplyCycleAsync(new[] { bob.Id, alice.Id });

        Assert.Equal(2, (await context.Assignments.FindAsync(1))!.GroupId);
        Assert.Equal(1, (await context.Assignments.FindAsync(2))!.GroupId);
        Assert.All(await context.ChangeRequests.ToListAsync(),
            request => Assert.Equal(ChangeRequestStatus.Accepted, request.Status));
    }

    [Fact]
    public async Task ApplyCycle_ThreeStudents_MovesEveryone()
    {
        using var context = TestDbContextFactory.Create();
        await TestDataSeeder.SeedAsync(context);
        var requestService = new ChangeRequestService(context, new FakeTimetableService());
        var bob = await requestService.CreateAsync(1, 1, 2, "Bob");
        var alice = await requestService.CreateAsync(2, 2, 3, "Alice");
        var cesar = await requestService.CreateAsync(3, 3, 1, "Cesar");
        var service = new ExchangeService(context, new FakeTimetableService());

        await service.ApplyCycleAsync(new[] { bob.Id, alice.Id, cesar.Id });

        Assert.Equal(2, (await context.Assignments.FindAsync(1))!.GroupId);
        Assert.Equal(3, (await context.Assignments.FindAsync(2))!.GroupId);
        Assert.Equal(1, (await context.Assignments.FindAsync(3))!.GroupId);
        Assert.All(await context.ChangeRequests.ToListAsync(),
            request => Assert.Equal(ChangeRequestStatus.Accepted, request.Status));
    }

    [Fact]
    public async Task ApplyCycle_UnknownRequest_RefuseWithoutChanges()
    {
        using var context = TestDbContextFactory.Create();
        await TestDataSeeder.SeedAsync(context, 2);
        var requestService = new ChangeRequestService(context, new FakeTimetableService());
        var bob = await requestService.CreateAsync(1, 1, 2, "Bob");
        var service = new ExchangeService(context, new FakeTimetableService());

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ApplyCycleAsync(new[] { bob.Id, 99999 }));

        Assert.Equal(1, (await context.Assignments.FindAsync(1))!.GroupId);
        Assert.Equal(ChangeRequestStatus.Pending, (await context.ChangeRequests.FindAsync(bob.Id))!.Status);
    }

    [Fact]
    public async Task ApplyCycle_OpenCycle_RefuseWithoutChanges()
    {
        using var context = TestDbContextFactory.Create();
        await TestDataSeeder.SeedAsync(context);
        var requestService = new ChangeRequestService(context, new FakeTimetableService());
        var bob = await requestService.CreateAsync(1, 1, 2, "Bob : G1 vers G2");
        var alice = await requestService.CreateAsync(2, 2, 3, "Alice : G2 vers G3");
        var service = new ExchangeService(context, new FakeTimetableService());

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ApplyCycleAsync(new[] { bob.Id, alice.Id }));

        Assert.Equal(1, (await context.Assignments.FindAsync(1))!.GroupId);
        Assert.Equal(2, (await context.Assignments.FindAsync(2))!.GroupId);
        Assert.All(await context.ChangeRequests.ToListAsync(),
            request => Assert.Equal(ChangeRequestStatus.Pending, request.Status));
    }

    [Fact]
    public async Task ApplyCycle_Twice_RefuseSecondTime()
    {
        using var context = TestDbContextFactory.Create();
        await TestDataSeeder.SeedAsync(context, 2);
        var requestService = new ChangeRequestService(context, new FakeTimetableService());
        var bob = await requestService.CreateAsync(1, 1, 2, "Bob");
        var alice = await requestService.CreateAsync(2, 2, 1, "Alice");
        var service = new ExchangeService(context, new FakeTimetableService());
        var ids = new[] { bob.Id, alice.Id };

        await service.ApplyCycleAsync(ids);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ApplyCycleAsync(ids));

        Assert.Equal(2, (await context.Assignments.FindAsync(1))!.GroupId);
        Assert.Equal(1, (await context.Assignments.FindAsync(2))!.GroupId);
    }
}
