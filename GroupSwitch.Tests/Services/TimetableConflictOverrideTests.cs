using GroupSwitch.Business.Hyperplanning;
using GroupSwitch.Business.Models;
using GroupSwitch.Business.Services;
using GroupSwitch.Data.Models;
using GroupSwitch.Tests.Helpers;

namespace GroupSwitch.Tests.Services;

public class TimetableConflictOverrideTests
{
    private sealed class TestClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() =>
            new(2026, 11, 30, 8, 0, 0, TimeSpan.Zero);
    }

    [Fact]
    public async Task StudentInB1AndB2_ConflictIsReported_ButCoordinatorCanAccept()
    {
        using var db = TestDbContextFactory.Create();

        db.StudyBlocks.AddRange(
            new StudyBlock { Id = 1, Name = "IODA B1" },
            new StudyBlock { Id = 2, Name = "IODA B2" });

        db.PedagogicalGroups.AddRange(
            new PedagogicalGroup
            {
                Id = 1,
                Name = "IODA B1 - G1",
                StudyBlockId = 1,
                Capacity = 20
            },
            new PedagogicalGroup
            {
                Id = 2,
                Name = "IODA B1 - G2",
                StudyBlockId = 1,
                Capacity = 20
            },
            new PedagogicalGroup
            {
                Id = 5,
                Name = "IODA B2 - G1",
                StudyBlockId = 2,
                Capacity = 20
            });

        db.Students.Add(new Student
        {
            Id = 1,
            StudentNumber = "TEST-B1B2",
            FirstName = "Etudiant",
            LastName = "Test",
            Email = "test-b1b2@example.invalid"
        });

        db.Assignments.AddRange(
            new Assignment
            {
                Id = 1,
                StudentId = 1,
                StudyBlockId = 1,
                GroupId = 1
            },
            new Assignment
            {
                Id = 2,
                StudentId = 1,
                StudyBlockId = 2,
                GroupId = 5
            });

        db.Activities.AddRange(
            new Activity
            {
                Id = 25,
                Name = "Technologie informatique",
                StudyBlockId = 1
            },
            new Activity
            {
                Id = 1,
                Name = "Bases de données I",
                StudyBlockId = 2
            });

        db.StudentActivities.AddRange(
            new StudentActivity
            {
                StudentId = 1,
                ActivityId = 25
            },
            new StudentActivity
            {
                StudentId = 1,
                ActivityId = 1
            });

        db.HyperplanningSyncs.AddRange(
            new HyperplanningSync
            {
                AcademicYear = "2026-2027",
                Promotion = "IODA B1",
                Week = 12
            },
            new HyperplanningSync
            {
                AcademicYear = "2026-2027",
                Promotion = "IODA B2",
                Week = 12
            });

        var friday = new DateTime(2026, 12, 4);

        db.ScheduledSessions.AddRange(
            new ScheduledSession
            {
                ActivityId = 25,
                PedagogicalGroupId = 2,
                StartTime = friday.AddHours(10),
                EndTime = friday.AddHours(12),
                SourceKey = "test-b1",
                AcademicYear = "2026-2027",
                HyperplanningWeek = 12
            },
            new ScheduledSession
            {
                ActivityId = 1,
                PedagogicalGroupId = 5,
                StartTime = friday.AddHours(11),
                EndTime = friday.AddHours(13),
                SourceKey = "test-b2",
                AcademicYear = "2026-2027",
                HyperplanningWeek = 12
            });

        await db.SaveChangesAsync();

        var options = new HyperplanningOptions
        {
            AcademicYear = "2026-2027",
            FromDate = friday.AddDays(-4),
            UntilExclusive = friday.AddDays(3)
        };

        var timetable = new TimetableService(
            db,
            options,
            new TestClock());

        var requestService = new ChangeRequestService(db, timetable);

        var request = await requestService.CreateAsync(
            studentId: 1,
            assignmentId: 1,
            desiredGroupId: 2,
            reason: "Je demande le passage du G1 au G2 en B1.");

        var check = await requestService.CheckTimetableAsync(request.Id);

        Assert.NotNull(check);
        Assert.Equal(TimetableStatus.Conflict, check.Status);

        Assert.Contains("Technologie informatique", check.Reason);
        Assert.Contains("Bases de données I", check.Reason);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => requestService.AcceptAsync(request.Id));

        Assert.Equal(
            1,
            (await db.Assignments.FindAsync(1))!.GroupId);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => requestService.AcceptAsync(
                request.Id,
                allowConflict: true));

        bool accepted = await requestService.AcceptAsync(
            request.Id,
            allowConflict: true,
            justification: "Conflit identifié et accepté après examen du dossier.");

        Assert.True(accepted);

        Assert.Equal(
            2,
            (await db.Assignments.FindAsync(1))!.GroupId);

        Assert.Equal(
            5,
            (await db.Assignments.FindAsync(2))!.GroupId);

        Assert.Equal(
            ChangeRequestStatus.Accepted,
            (await db.ChangeRequests.FindAsync(request.Id))!.Status);
    }

    [Fact]
    public async Task Exchange_WithConflict_RequiresCoordinatorOverride()
    {
        using var db = TestDbContextFactory.Create();

        await TestDataSeeder.SeedAsync(db, 2);

        var requests = new ChangeRequestService(
            db,
            new FakeTimetableService());

        var first = await requests.CreateAsync(
            1, 1, 2, "Échange G1-G2");

        var second = await requests.CreateAsync(
            2, 2, 1, "Échange G2-G1");

        var service = new ExchangeService(
            db,
            new FakeTimetableService(TimetableStatus.Conflict));

        var ids = new[] { first.Id, second.Id };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.ApplyCycleAsync(ids));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.ApplyCycleAsync(
                ids,
                allowConflict: true));

        await service.ApplyCycleAsync(
            ids,
            allowConflict: true,
            justification: "Conflits examinés par le coordinateur.");

        Assert.Equal(
            2,
            (await db.Assignments.FindAsync(1))!.GroupId);

        Assert.Equal(
            1,
            (await db.Assignments.FindAsync(2))!.GroupId);
    }

    [Fact]
    public async Task UnknownTimetable_CannotBeForced()
    {
        using var db = TestDbContextFactory.Create();

        await TestDataSeeder.SeedAsync(db, 1);

        var requests = new ChangeRequestService(
            db,
            new FakeTimetableService(TimetableStatus.Unknown));

        var request = await requests.CreateAsync(
            1,
            1,
            2,
            "Changement demandé");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => requests.AcceptAsync(
                request.Id,
                true,
                "Même sans horaires"));

        Assert.Equal(
            1,
            (await db.Assignments.FindAsync(1))!.GroupId);
    }
}