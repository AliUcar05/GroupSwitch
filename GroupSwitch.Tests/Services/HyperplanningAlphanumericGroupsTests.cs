using GroupSwitch.Business.Hyperplanning;
using GroupSwitch.Business.Services;
using GroupSwitch.Data.Models;
using GroupSwitch.Tests.Helpers;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Tests.Services;

public class HyperplanningAlphanumericGroupsTests
{
    private const string Json = """
        {"promotion":"IODA B1", "week":9,"data":{
          "ListeCours":[
            {"N":"alpha-1","G":9,"p":56,"d":8,"listeC":[
              {"G":14,"C":[{"L":"B"}]},
              {"G":0,"C":{"L":"Cours du groupe B"}}
            ]},
            {"N":"num-1","G":9,"p":77,"d":8,"listeC":[
              {"G":14,"C":[{"L":"1"}]},
              {"G":0,"C":{"L":"Cours du groupe 1"}}
            ]}
          ],"ListeAnnulationsCours":[]}}
        """;

    [Fact]
    public void Parser_Accepts_AlphanumericGroup()
    {
        var events = new HyperplanningParser().Parse(Json, 9, "IODA B1");
        Assert.Contains(events, e => e.GroupLabel == "B");
        Assert.Contains(events, e => e.GroupLabel == "1");
    }

    [Fact]
    public async Task Import_AcceptsSubgroupB_WithoutPedagogicalGroupGB()
    {
        using var db = TestDbContextFactory.Create();
        db.StudyBlocks.Add(new StudyBlock { Id = 1, Name = "IODA B1" });
        db.PedagogicalGroups.Add(new PedagogicalGroup
        {
            Id = 1,
            StudyBlockId = 1,
            Capacity = 10,
            Name = "IODA B1 - G1"
        });
        await db.SaveChangesAsync();

        var importer = new HyperplanningImportService(
            db, new HyperplanningParser(), new HyperplanningOptions());
        Assert.Equal(2, await importer.ImportAsync("IODA B1", 9, Json));

        var sessions = await db.ScheduledSessions.ToListAsync();
        Assert.Equal(2, sessions.Count);
        Assert.Contains(sessions, s => s.PedagogicalGroupId == null && s.HyperplanningGroupLabel == "B");
        Assert.Contains(sessions, s => s.PedagogicalGroupId == 1 && s.HyperplanningGroupLabel == null);
        Assert.Single(await db.HyperplanningSyncs.ToListAsync());
    }

    [Fact]
    public async Task Import_FailsSafely_WithoutNumericGroupMapping()
    {
        using var db = TestDbContextFactory.Create();
        db.StudyBlocks.Add(new StudyBlock { Id = 1, Name = "IODA B1" });
        db.PedagogicalGroups.Add(new PedagogicalGroup
        {
            Id = 1,
            StudyBlockId = 1,
            Capacity = 10,
            Name = "IODA B1 - G1"
        });
        await db.SaveChangesAsync();

        // Un groupe numerique G2 sans correspondance doit toujours etre refuse.
        string jsonWithUnknownG2 = Json.Replace("\"L\":\"1\"", "\"L\":\"2\"");
        var importer = new HyperplanningImportService(
            db, new HyperplanningParser(), new HyperplanningOptions());
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => importer.ImportAsync("IODA B1", 9, jsonWithUnknownG2));

        Assert.Contains("Group '2' has no matching pedagogical group", exception.Message);
        Assert.Empty(await db.ScheduledSessions.ToListAsync());
        Assert.Empty(await db.HyperplanningSyncs.ToListAsync());
    }

    [Fact]
    public async Task Import_RejectsNonNumericMainGroup_GB()
    {
        using var db = TestDbContextFactory.Create();
        db.StudyBlocks.Add(new StudyBlock { Id = 1, Name = "IODA B1" });
        db.PedagogicalGroups.AddRange(
            new PedagogicalGroup { Id = 1, StudyBlockId = 1, Capacity = 10, Name = "IODA B1 - G1" },
            new PedagogicalGroup { Id = 2, StudyBlockId = 1, Capacity = 10, Name = "IODA B1 - GB" });
        await db.SaveChangesAsync();

        var importer = new HyperplanningImportService(
            db, new HyperplanningParser(), new HyperplanningOptions());
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => importer.ImportAsync("IODA B1", 9, Json));

        Assert.Contains("Invalid main pedagogical group", exception.Message);
        Assert.Contains("IODA B1 - GB", exception.Message);
        Assert.Empty(await db.ScheduledSessions.ToListAsync());
        Assert.Empty(await db.HyperplanningSyncs.ToListAsync());
    }
}
