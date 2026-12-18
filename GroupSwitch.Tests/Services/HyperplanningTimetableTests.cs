using GroupSwitch.Business.Hyperplanning;
using GroupSwitch.Business.Models;
using GroupSwitch.Business.Services;
using GroupSwitch.Data.Models;
using GroupSwitch.Tests.Helpers;

namespace GroupSwitch.Tests.Services;

public class HyperplanningTimetableTests
{
    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() =>
            new(2026, 11, 2, 8, 0, 0, TimeSpan.Zero);
    }

    private static async Task<GroupSwitch.Data.Context.GroupSwitchDbContext> MakeDb()
    {
        var db = TestDbContextFactory.Create();

        db.StudyBlocks.AddRange(
            new StudyBlock { Id = 1, Name = "IODA B1" },
            new StudyBlock { Id = 2, Name = "IODA B2" }
        );

        db.PedagogicalGroups.AddRange(
            new PedagogicalGroup
            {
                Id = 1,
                Name = "IODA B1 - G1",
                Capacity = 15,
                StudyBlockId = 1
            },
            new PedagogicalGroup
            {
                Id = 2,
                Name = "IODA B1 - G2",
                Capacity = 15,
                StudyBlockId = 1
            },
            new PedagogicalGroup
            {
                Id = 5,
                Name = "IODA B2 - G1",
                Capacity = 15,
                StudyBlockId = 2
            }
        );

        db.Students.Add(new Student
        {
            Id = 1,
            StudentNumber = "T1",
            FirstName = "Test",
            LastName = "Person",
            Email = "test.person@example.com"
        });

        db.Assignments.AddRange(
            new Assignment
            {
                Id = 1,
                StudentId = 1,
                GroupId = 1,
                StudyBlockId = 1
            },
            new Assignment
            {
                Id = 2,
                StudentId = 1,
                GroupId = 5,
                StudyBlockId = 2
            }
        );

        db.Activities.AddRange(
            new Activity
            {
                Id = 1,
                Name = "Cours B1",
                StudyBlockId = 1
            },
            new Activity
            {
                Id = 2,
                Name = "Cours B2",
                StudyBlockId = 2
            }
        );

        db.StudentActivities.AddRange(
            new StudentActivity
            {
                StudentId = 1,
                ActivityId = 1
            },
            new StudentActivity
            {
                StudentId = 1,
                ActivityId = 2
            }
        );

        db.HyperplanningSyncs.AddRange(
            new HyperplanningSync
            {
                AcademicYear = "2026-2027",
                Promotion = "IODA B1",
                Week = 8
            },
            new HyperplanningSync
            {
                AcademicYear = "2026-2027",
                Promotion = "IODA B2",
                Week = 8
            }
        );

        var day = new DateTime(2026, 11, 4);

        db.ScheduledSessions.AddRange(
            new ScheduledSession
            {
                ActivityId = 1,
                PedagogicalGroupId = 2,
                StartTime = day.AddHours(9),
                EndTime = day.AddHours(11),
                SourceKey = "b1active",
                AcademicYear = "2026-2027",
                HyperplanningWeek = 8
            },
            new ScheduledSession
            {
                ActivityId = 2,
                PedagogicalGroupId = 5,
                StartTime = day.AddHours(10),
                EndTime = day.AddHours(12),
                SourceKey = "b2active",
                AcademicYear = "2026-2027",
                HyperplanningWeek = 8
            }
        );

        await db.SaveChangesAsync();

        return db;
    }

    private static TimetableService Service(
        GroupSwitch.Data.Context.GroupSwitchDbContext db) =>
        new(db, new HyperplanningOptions
        {
            AcademicYear = "2026-2027",
            FromDate = new DateTime(2026, 11, 2),
            UntilExclusive = new DateTime(2026, 11, 9)
        }, new FixedClock());

    [Fact]
    public async Task Change_IsConflict_WhenB1AndB2CoursesOverlap()
    {
        using var db = await MakeDb();

        var result = await Service(db).CheckChangeAsync(1, 1, 2);

        Assert.Equal(TimetableStatus.Conflict, result.Status);
    }
}