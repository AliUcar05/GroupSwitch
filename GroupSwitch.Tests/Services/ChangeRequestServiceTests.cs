using GroupSwitch.Business.Services;
using GroupSwitch.Data.Models;
using GroupSwitch.Tests.Helpers;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Tests.Services;

public class ChangeRequestServiceTests
{
    [Fact]
    public async Task Create_ValidRequest_IsPending()
    {
        using var context = TestDbContextFactory.Create();
        await TestDataSeeder.SeedAsync(context, 1);
        var service = new ChangeRequestService(context, new FakeTimetableService());

        var request = await service.CreateAsync(1, 1, 2, "Je veux aller en G2");

        Assert.Equal(ChangeRequestStatus.Pending, request.Status);
        Assert.Equal(1, request.CurrentGroupId);
        Assert.Equal(2, request.DesiredGroupId);
        Assert.Equal(1, await context.ChangeRequests.CountAsync());
    }

    [Fact]
    public async Task Create_RequestToAnotherBlock_Refuse()
    {
        using var context = TestDbContextFactory.Create();
        await TestDataSeeder.SeedAsync(context, 1);
        await TestDataSeeder.AddSecondBlockAsync(context);
        var service = new ChangeRequestService(context, new FakeTimetableService());

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateAsync(1, 1, 4, "Passer en B2"));

        Assert.Empty(await context.ChangeRequests.ToListAsync());
    }

    [Fact]
    public async Task Create_SecondPendingForSameAssignment_Refuse()
    {
        using var context = TestDbContextFactory.Create();
        await TestDataSeeder.SeedAsync(context, 1);
        var service = new ChangeRequestService(context, new FakeTimetableService());

        await service.CreateAsync(1, 1, 2, "Première demande");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateAsync(1, 1, 3, "Deuxième demande"));

        Assert.Single(await context.ChangeRequests.ToListAsync());
    }
}
