using GroupSwitch.Business.Hyperplanning;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Business.Models;
using GroupSwitch.Business.Services;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using GroupSwitch.Tests.Helpers;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Tests.Services;

/// <summary>
/// Exercises the real solution-search logic against an SQLite in-memory DB,
/// with controlled AI and timetable responses. No Groq or Hyperplanning network call.
/// </summary>
public class SolutionSearchServiceTests
{
    [Fact]
    public async Task FindSolutions_AiUnavailable_ReturnsCandidatesWithoutChangingRequest()
    {
        using var db = await CreateScenarioAsync();
        var service = MakeService(db,
            new StubAiService(_ => throw new HttpRequestException("Groq is offline")),
            new StubTimetableService());

        var result = await service.FindSolutionsAsync(1);

        Assert.False(result.AiAvailable);
        Assert.NotNull(result.AiWarning);
        Assert.Contains(result.Groups, g => g.GroupId == 2 && g.TechnicallyPossible);
        Assert.Equal(ChangeRequestStatus.Pending,
            (await db.ChangeRequests.AsNoTracking().SingleAsync()).Status);
        Assert.Equal(1, (await db.Assignments.AsNoTracking().SingleAsync()).GroupId);
    }

    [Fact]
    public async Task FindSolutions_FullGroup_IsNeverProposedAsDirectlyPossible()
    {
        using var db = await CreateScenarioAsync();
        var destination = await db.PedagogicalGroups.FindAsync(2);
        destination!.Capacity = 1;
        db.Assignments.Add(new Assignment
        {
            Id = 2,
            StudentId = 2,
            GroupId = 2,
            StudyBlockId = 1
        });
        await db.SaveChangesAsync();

        var timetable = new StubTimetableService();
        var result = await MakeService(db, EmptyAi(), timetable).FindSolutionsAsync(1);
        var target = Assert.Single(result.Groups.Where(g => g.GroupId == 2));

        Assert.Equal(1, target.StudentsCount);
        Assert.False(target.HasSpace);
        Assert.False(target.TechnicallyPossible);
        Assert.DoesNotContain(timetable.CheckedGroups, id => id == 2);
    }

    [Fact]
    public async Task FindSolutions_TimetableConflict_BlocksCandidateButAllowsCompatibleGroup()
    {
        using var db = await CreateScenarioAsync();
        var timetable = new StubTimetableService(groupId =>
            groupId == 2 ? TimetableStatus.Conflict : TimetableStatus.Compatible);

        var result = await MakeService(db, EmptyAi(), timetable).FindSolutionsAsync(1);

        Assert.False(Assert.Single(result.Groups.Where(g => g.GroupId == 2))
            .TechnicallyPossible);
        Assert.True(Assert.Single(result.Groups.Where(g => g.GroupId == 3))
            .TechnicallyPossible);
        Assert.Contains(result.Groups, g => g.GroupId == 2 &&
            g.TimetableStatus == TimetableStatus.Conflict);
    }

    [Fact]
    public async Task FindSolutions_UnknownTimetable_IsNotValidated()
    {
        using var db = await CreateScenarioAsync();
        var analysis = WithPreferences(new AiTimePreference
        {
            Kind = "avoid",
            Day = "Wednesday",
            StartTime = "12:00",
            EndTime = "18:00",
            Mandatory = false
        });
        var timetable = new StubTimetableService(_ => TimetableStatus.Unknown);

        var result = await MakeService(db, StaticAi(analysis), timetable)
            .FindSolutionsAsync(1);

        var target = Assert.Single(result.Groups.Where(g => g.GroupId == 2));
        Assert.False(target.TechnicallyPossible);
        Assert.Contains(target.Warnings,
            warning => warning.Contains("could not be evaluated"));
    }

    [Fact]
    public async Task FindSolutions_InvalidAiTimeCriterion_DoesNotMarkGroupCompatible()
    {
        using var db = await CreateScenarioAsync();
        var analysis = WithPreferences(new AiTimePreference
        {
            Kind = "avoid",
            Day = "Wednesday",
            StartTime = "invalid",
            EndTime = "18:00",
            Mandatory = false
        });

        var result = await MakeService(db, StaticAi(analysis),
            new StubTimetableService()).FindSolutionsAsync(1);

        Assert.All(result.Groups, group =>
        {
            Assert.False(group.TechnicallyPossible);
            Assert.Contains(group.Warnings,
                warning => warning.Contains("invalid format"));
        });
    }

    [Fact]
    public async Task FindSolutions_SoftPreferences_CountsActualViolationsPerGroup()
    {
        using var db = await CreateScenarioAsync();
        db.Activities.Add(new Activity
        {
            Id = 10,
            Name = "Méthodo et programmation I",
            StudyBlockId = 1
        });
        db.StudentActivities.Add(new StudentActivity { StudentId = 1, ActivityId = 10 });
        var wednesday = NextFutureWednesday();
        db.ScheduledSessions.AddRange(
            new ScheduledSession
            {
                ActivityId = 10,
                PedagogicalGroupId = 2,
                StartTime = wednesday.AddHours(14),
                EndTime = wednesday.AddHours(16)
            },
            new ScheduledSession
            {
                ActivityId = 10,
                PedagogicalGroupId = 3,
                StartTime = wednesday.AddHours(9),
                EndTime = wednesday.AddHours(11)
            });
        await db.SaveChangesAsync();

        var analysis = WithPreferences(new AiTimePreference
        {
            Kind = "avoid",
            Day = "Wednesday",
            StartTime = "12:00",
            EndTime = "18:00",
            Mandatory = false
        });
        var result = await MakeService(db, StaticAi(analysis),
            new StubTimetableService()).FindSolutionsAsync(1);

        var afternoon = Assert.Single(result.Groups.Where(g => g.GroupId == 2));
        var morning = Assert.Single(result.Groups.Where(g => g.GroupId == 3));
        Assert.Equal(1, afternoon.SoftPreferenceViolations);
        Assert.Equal(0, morning.SoftPreferenceViolations);
        Assert.True(afternoon.TechnicallyPossible); // A soft preference does not block.
        Assert.True(morning.TechnicallyPossible);
        Assert.True(afternoon.NeedsCoordinatorReview);
    }

    [Fact]
    public async Task FindSolutions_MandatoryTimeRestriction_BlocksCandidate()
    {
        using var db = await CreateScenarioAsync();
        db.Activities.Add(new Activity { Id = 10, Name = "Programmation", StudyBlockId = 1 });
        db.StudentActivities.Add(new StudentActivity { StudentId = 1, ActivityId = 10 });
        var wednesday = NextFutureWednesday();
        db.ScheduledSessions.Add(new ScheduledSession
        {
            ActivityId = 10,
            PedagogicalGroupId = 2,
            StartTime = wednesday.AddHours(14),
            EndTime = wednesday.AddHours(16)
        });
        await db.SaveChangesAsync();

        var analysis = WithPreferences(new AiTimePreference
        {
            Kind = "avoid",
            Day = "Wednesday",
            StartTime = "12:00",
            EndTime = "18:00",
            Mandatory = true
        });
        var result = await MakeService(db, StaticAi(analysis),
            new StubTimetableService()).FindSolutionsAsync(1);

        var destination = Assert.Single(result.Groups.Where(g => g.GroupId == 2));
        Assert.False(destination.TechnicallyPossible);
        Assert.Contains(destination.Warnings,
            warning => warning.Contains("Mandatory time restriction violated"));
    }

    [Fact]
    public async Task FindSolutions_TimePreference_AlsoChecksEnrolledCoursesOfOtherBlocks()
    {
        using var db = await CreateScenarioAsync();
        db.StudyBlocks.Add(new StudyBlock { Id = 2, Name = "IODA B2" });
        db.PedagogicalGroups.Add(new PedagogicalGroup
        {
            Id = 4,
            Name = "IODA B2 - G1",
            StudyBlockId = 2,
            Capacity = 20
        });
        db.Assignments.Add(new Assignment
        {
            Id = 4,
            StudentId = 1,
            GroupId = 4,
            StudyBlockId = 2
        });
        db.Activities.AddRange(
            new Activity { Id = 10, Name = "Méthodo et programmation I", StudyBlockId = 1 },
            new Activity { Id = 20, Name = "Dév. 2 : Plateforme.net", StudyBlockId = 2 });
        db.StudentActivities.AddRange(
            new StudentActivity { StudentId = 1, ActivityId = 10 },
            new StudentActivity { StudentId = 1, ActivityId = 20 });
        var wednesday = NextFutureWednesday();
        db.ScheduledSessions.AddRange(
            new ScheduledSession
            {
                ActivityId = 10,
                PedagogicalGroupId = 2,
                StartTime = wednesday.AddHours(9),
                EndTime = wednesday.AddHours(11)
            },
            new ScheduledSession
            {
                ActivityId = 20,
                PedagogicalGroupId = 4,
                StartTime = wednesday.AddHours(14),
                EndTime = wednesday.AddHours(16)
            });
        await db.SaveChangesAsync();

        var analysis = WithPreferences(new AiTimePreference
        {
            Kind = "avoid",
            Day = "Wednesday",
            StartTime = "12:00",
            EndTime = "18:00",
            Mandatory = false
        });
        var result = await MakeService(db, StaticAi(analysis),
            new StubTimetableService()).FindSolutionsAsync(1);

        var requested = Assert.Single(result.Groups.Where(g => g.GroupId == 2));
        Assert.Equal(1, requested.SoftPreferenceViolations);
        Assert.Equal(4, (await db.Assignments.AsNoTracking()
            .SingleAsync(a => a.StudyBlockId == 2)).GroupId);
    }

    private static async Task<GroupSwitchDbContext> CreateScenarioAsync()
    {
        var db = TestDbContextFactory.Create();
        db.StudyBlocks.Add(new StudyBlock { Id = 1, Name = "IODA B1" });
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
                Id = 3,
                Name = "IODA B1 - G3",
                StudyBlockId = 1,
                Capacity = 20
            });
        db.Students.AddRange(
            new Student
            {
                Id = 1,
                StudentNumber = "IA-001",
                FirstName = "Léa",
                LastName = "Dupont",
                Email = "lea@example.invalid"
            },
            new Student
            {
                Id = 2,
                StudentNumber = "IA-002",
                FirstName = "Bob",
                LastName = "Martin",
                Email = "bob@example.invalid"
            });
        db.Assignments.Add(new Assignment
        {
            Id = 1,
            StudentId = 1,
            StudyBlockId = 1,
            GroupId = 1
        });
        db.ChangeRequests.Add(new ChangeRequest
        {
            Id = 1,
            AssignmentId = 1,
            StudyBlockId = 1,
            CurrentGroupId = 1,
            DesiredGroupId = 2,
            Status = ChangeRequestStatus.Pending,
            Reason = "Je voudrais éviter le mercredi après-midi."
        });
        await db.SaveChangesAsync();
        return db;
    }

    private static SolutionSearchService MakeService(
        GroupSwitchDbContext db, IAiAnalysisService ai,
        ITimetableService timetable)
        => new(db, ai, timetable, new EmptyExchangeService(),
            new HyperplanningOptions
            {
                AcademicYear = "2026-2027",
                FromDate = DateTime.UtcNow.Date.AddDays(-2),
                UntilExclusive = DateTime.UtcNow.Date.AddDays(90)
            });

    private static IAiAnalysisService EmptyAi() => StaticAi(new AiRequestAnalysis
    {
        Summary = "Aucune préférence horaire particulière."
    });

    private static IAiAnalysisService StaticAi(AiRequestAnalysis result)
        => new StubAiService(_ => Task.FromResult(result));

    private static AiRequestAnalysis WithPreferences(params AiTimePreference[] preferences)
        => new()
        {
            Summary = "Recherche de groupe avec contrainte horaire.",
            TimePreferences = preferences.ToList(),
            Preferences = new List<string> { "Éviter le mercredi après-midi" }
        };

    private static DateTime NextFutureWednesday()
    {
        var date = DateTime.UtcNow.Date.AddDays(14);
        while (date.DayOfWeek != DayOfWeek.Wednesday)
            date = date.AddDays(1);
        return date;
    }

    private sealed class StubAiService : IAiAnalysisService
    {
        private readonly Func<string, Task<AiRequestAnalysis>> _function;

        public StubAiService(Func<string, Task<AiRequestAnalysis>> function)
            => _function = function;

        public Task<AiRequestAnalysis> AnalyzeAsync(string reason)
            => _function(reason);
    }

    private sealed class StubTimetableService : ITimetableService
    {
        private readonly Func<int, TimetableStatus> _status;
        public List<int> CheckedGroups { get; } = new();

        public StubTimetableService(Func<int, TimetableStatus>? status = null)
            => _status = status ?? (_ => TimetableStatus.Compatible);

        public Task<TimetableCheckResult> CheckChangeAsync(
            int studentId, int assignmentId, int desiredGroupId)
        {
            CheckedGroups.Add(desiredGroupId);
            return Task.FromResult(new TimetableCheckResult
            {
                Status = _status(desiredGroupId),
                Reason = "Réponse d'horaire simulée, déterministe."
            });
        }
    }

    private sealed class EmptyExchangeService : IExchangeService
    {
        public Task<List<ExchangeProposal>> FindCyclesAsync(int studyBlockId)
            => Task.FromResult(new List<ExchangeProposal>());

        public Task ApplyCycleAsync(IReadOnlyCollection<int> requestIds,
            bool allowConflict = false, string? justification = null)
            => throw new NotSupportedException("Only FindCyclesAsync is used by this test.");
    }
}
