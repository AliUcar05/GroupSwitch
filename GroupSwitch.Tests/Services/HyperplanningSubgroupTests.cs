using GroupSwitch.Business.Hyperplanning;
using GroupSwitch.Business.Models;
using GroupSwitch.Business.Services;
using GroupSwitch.Data.Models;
using GroupSwitch.Tests.Helpers;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Tests.Services;

public class HyperplanningSubgroupTests
{
    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() =>
            new(2026, 11, 30, 8, 0, 0, TimeSpan.Zero);
    }

    private const string Example = """
    {
      "promotion":"IODA B1", "week":12,
      "data": {
        "ListeCours": [
          {"N":"common-b1", "G":12, "p":8, "d":8,
            "listeC":[{"G":0,"C":{"L":"Comptabilité générale"}}]},
          {"N":"sub-b", "G":12, "p":232, "d":8,
            "listeC":[
              {"G":14,"C":[{"L":"B"}]},
              {"G":0,"C":{"L":"Technologie informatique"}}
            ]}
        ],
        "ListeAnnulationsCours": []
      }
    }
    """;

    [Fact]
    public async Task Import_B1_SubgroupB_StoresOneSubgroupSession_AndIsIdempotent()
    {
        using var db = TestDbContextFactory.Create();

        db.StudyBlocks.Add(
            new StudyBlock
            {
                Id = 1,
                Name = "IODA B1"
            });

        for (int i = 1; i <= 4; i++)
        {
            db.PedagogicalGroups.Add(
                new PedagogicalGroup
                {
                    Id = i,
                    Name = $"IODA B1 - G{i}",
                    StudyBlockId = 1,
                    Capacity = 20
                });
        }

        await db.SaveChangesAsync();

        var service = new HyperplanningImportService(
            db,
            new HyperplanningParser(),
            new HyperplanningOptions());

        Assert.Equal(
            5,
            await service.ImportAsync("IODA B1", 12, Example));

        Assert.Equal(
            5,
            await service.ImportAsync("IODA B1", 12, Example));

        Assert.Equal(
            5,
            await db.ScheduledSessions.CountAsync());

        Assert.Equal(
            2,
            await db.Activities.CountAsync());

        var subgroup = Assert.Single(
            await db.ScheduledSessions
                .Where(s => s.HyperplanningGroupLabel == "B")
                .ToListAsync());

        Assert.Null(subgroup.PedagogicalGroupId);

        Assert.Equal(
            "Technologie informatique",
            (await db.Activities.SingleAsync(
                a => a.Id == subgroup.ActivityId)).Name);

        Assert.Equal(
            4,
            await db.ScheduledSessions.CountAsync(
                s => s.Activity.Name == "Comptabilité générale"));
    }

    [Fact]
    public async Task Timetable_Check_ReturnsUnknown_WhenSubgroupCannotBeDetermined()
    {
        using var db = TestDbContextFactory.Create();

        db.StudyBlocks.AddRange(
            new StudyBlock
            {
                Id = 1,
                Name = "IODA B1"
            },
            new StudyBlock
            {
                Id = 2,
                Name = "IODA B2"
            });

        db.PedagogicalGroups.AddRange(
            new PedagogicalGroup
            {
                Id = 1,
                Name = "IODA B1 - G1",
                StudyBlockId = 1,
                Capacity = 10
            },
            new PedagogicalGroup
            {
                Id = 2,
                Name = "IODA B1 - G2",
                StudyBlockId = 1,
                Capacity = 10
            },
            new PedagogicalGroup
            {
                Id = 5,
                Name = "IODA B2 - G1",
                StudyBlockId = 2,
                Capacity = 10
            });

        db.Students.Add(new Student
        {
            Id = 1,
            StudentNumber = "TEST1",
            FirstName = "Test",
            LastName = "Student",
            Email = "test@sample.invalid"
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
            });

        db.Activities.AddRange(
            new Activity
            {
                Id = 1,
                Name = "Technologie informatique",
                StudyBlockId = 1
            },
            new Activity
            {
                Id = 2,
                Name = "Bases de données",
                StudyBlockId = 2
            });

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

        var day = new DateTime(2026, 12, 4);

        db.ScheduledSessions.AddRange(
            new ScheduledSession
            {
                ActivityId = 1,
                PedagogicalGroupId = null,
                HyperplanningGroupLabel = "B",
                StartTime = day.AddHours(10),
                EndTime = day.AddHours(12),
                SourceKey = "sub-b",
                AcademicYear = "2026-2027",
                HyperplanningWeek = 12
            },
            new ScheduledSession
            {
                ActivityId = 2,
                PedagogicalGroupId = 5,
                StartTime = day.AddHours(11),
                EndTime = day.AddHours(13),
                SourceKey = "b2",
                AcademicYear = "2026-2027",
                HyperplanningWeek = 12
            });

        await db.SaveChangesAsync();

        var options = new HyperplanningOptions
        {
            AcademicYear = "2026-2027",
            FromDate = new DateTime(2026, 11, 30),
            UntilExclusive = new DateTime(2026, 12, 7)
        };

        var service = new TimetableService(
            db,
            options,
            new FixedClock());

        var result = await service.CheckChangeAsync(1, 1, 2);

        Assert.Equal(
            TimetableStatus.Unknown,
            result.Status);

        Assert.Contains(
            "subgroup",
            result.Reason.ToLowerInvariant());

        Assert.Equal(
            1,
            (await db.Assignments.FindAsync(1))!.GroupId);

        Assert.Equal(
            5,
            (await db.Assignments.FindAsync(2))!.GroupId);
    }
}