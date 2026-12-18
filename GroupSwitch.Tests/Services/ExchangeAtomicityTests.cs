using GroupSwitch.Business.Services;
using GroupSwitch.Data.Models;
using GroupSwitch.Tests.Helpers;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Tests.Services;

/// <summary>
/// Verifies that a three-student exchange is entirely rolled back when the
/// database fails during SaveChangesAsync, after one assignment was updated.
/// </summary>
public class ExchangeAtomicityTests
{
    [Fact]
    public async Task ApplyCycle_WhenSecondAssignmentUpdateFails_RollsBackAllChanges()
    {
        // Three students in B1: Bob G1, Alice G2, Cesar G3.
        using var db = TestDbContextFactory.Create();
        await TestDataSeeder.SeedAsync(db);

        // Bob also belongs to a different study block. This must not change.
        await TestDataSeeder.AddSecondBlockAsync(db);
        db.Assignments.Add(new Assignment
        {
            Id = 4,
            StudentId = 1,
            GroupId = 4,
            StudyBlockId = 2
        });
        await db.SaveChangesAsync();

        var requestService = new ChangeRequestService(db, new FakeTimetableService());
        var bob = await requestService.CreateAsync(1, 1, 2, "Bob: G1 -> G2");
        var alice = await requestService.CreateAsync(2, 2, 3, "Alice: G2 -> G3");
        var cesar = await requestService.CreateAsync(3, 3, 1, "Cesar: G3 -> G1");
        var requestIds = new[] { bob.Id, alice.Id, cesar.Id };

        // SQLite trigger: allow the first assignment UPDATE, then force an
        // error on the second one. A pre-validation failure would not test
        // transaction atomicity; this simulates a failure DURING SaveChanges.
        await db.Database.ExecuteSqlRawAsync(
            "CREATE TABLE \"AtomicityTestCounter\" (\"Value\" INTEGER NOT NULL);");
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO \"AtomicityTestCounter\" (\"Value\") VALUES (0);");
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER "FailOnSecondAssignmentUpdate"
            BEFORE UPDATE OF "GroupId" ON "Assignments"
            WHEN OLD."StudyBlockId" = 1 AND NEW."GroupId" <> OLD."GroupId"
            BEGIN
                UPDATE "AtomicityTestCounter"
                SET "Value" = "Value" + 1;

                SELECT CASE
                    WHEN (SELECT "Value" FROM "AtomicityTestCounter") = 2
                    THEN RAISE(ABORT, 'Injected failure on second assignment update')
                END;
            END;
            """);

        var service = new ExchangeService(db, new FakeTimetableService());

        // The exchange really starts writing, but the database rejects the
        // second UPDATE. No partial changes should remain after rollback.
        var error = await Assert.ThrowsAsync<DbUpdateException>(() =>
            service.ApplyCycleAsync(requestIds));
        Assert.Contains("Injected failure on second assignment update", error.ToString());

        // AsNoTracking() reads the *database state*, not entities previously
        // modified in EF Core's ChangeTracker before SaveChanges failed.
        var assignments = await db.Assignments
            .AsNoTracking()
            .ToDictionaryAsync(a => a.Id, a => a.GroupId);

        Assert.Equal(1, assignments[1]); // Bob stays in B1 G1
        Assert.Equal(2, assignments[2]); // Alice stays in B1 G2
        Assert.Equal(3, assignments[3]); // Cesar stays in B1 G3
        Assert.Equal(4, assignments[4]); // Bob's B2 assignment is unchanged

        var requests = await db.ChangeRequests
            .AsNoTracking()
            .Where(r => requestIds.Contains(r.Id))
            .ToListAsync();

        Assert.Equal(3, requests.Count);
        Assert.All(requests,
            request => Assert.Equal(ChangeRequestStatus.Pending, request.Status));
    }
}
