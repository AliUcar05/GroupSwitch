using GroupSwitch.Business.Hyperplanning;
using GroupSwitch.Business.Services;
using GroupSwitch.Data.Models;
using GroupSwitch.Tests.Helpers;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Tests.Services;

public class HyperplanningImportTests
{
    private static string SampleJson => """
    {
      "promotion":"IODA B2", "week":8,
      "data": {
        "ListeCours": [
          {"N":"commun-1","G":8,"p":112,"d":8,"listeC":[
            {"G":0,"C":{"L":"Bases de données I"}}
          ]},
          {"N":"groupe-2","G":8,"p":133,"d":8,"listeC":[
            {"G":14,"C":[{"L":"2"}]},
            {"G":0,"C":{"L":"Algorithmique III"}},
            {"G":1,"C":[{"L":"PONCHAUT"}]},
            {"G":3,"C":[{"L":"1508"}]}
          ]}
        ],
        "ListeAnnulationsCours": []
      }
    }
    """;

    [Fact]
    public async Task Import_CreatesActivitiesAndSessionsForBothGroups_WithoutDuplicates()
    {
        using var db = TestDbContextFactory.Create();
        db.StudyBlocks.Add(new StudyBlock { Id = 2, Name = "IODA B2" });
        db.PedagogicalGroups.AddRange(
            new PedagogicalGroup { Id = 5, Name = "IODA B2 - G1", StudyBlockId = 2, Capacity = 10 },
            new PedagogicalGroup { Id = 6, Name = "IODA B2 - G2", StudyBlockId = 2, Capacity = 10 });
        await db.SaveChangesAsync();

        var import = new HyperplanningImportService(db, new HyperplanningParser(),
            new HyperplanningOptions());
        Assert.Equal(3, await import.ImportAsync("IODA B2", 8, SampleJson));
        Assert.Equal(3, await import.ImportAsync("IODA B2", 8, SampleJson));

        Assert.Equal(2, await db.Activities.CountAsync());
        Assert.Equal(3, await db.ScheduledSessions.CountAsync());
        Assert.Equal(2, await db.ScheduledSessions.CountAsync(s =>
            s.Activity.Name == "Bases de données I"));
        Assert.Single(await db.ScheduledSessions.Where(s =>
            s.Activity.Name == "Algorithmique III" && s.PedagogicalGroupId == 6)
            .ToListAsync());
        Assert.Single(await db.HyperplanningSyncs.ToListAsync());
        Assert.Equal(2, (await db.HyperplanningSyncs.SingleAsync()).EventCount);
    }

    [Fact]
    public async Task Import_RejectsWrongWeekWithoutChangingDatabase()
    {
        using var db = TestDbContextFactory.Create();
        db.StudyBlocks.Add(new StudyBlock { Id = 2, Name = "IODA B2" });
        db.PedagogicalGroups.Add(new PedagogicalGroup
            { Id = 5, Name = "IODA B2 - G1", StudyBlockId = 2, Capacity = 10 });
        await db.SaveChangesAsync();
        var import = new HyperplanningImportService(db, new HyperplanningParser(),
            new HyperplanningOptions());
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            import.ImportAsync("IODA B2", 9, SampleJson));
        Assert.Empty(await db.ScheduledSessions.ToListAsync());
    }

    [Fact]
    public void ParseCancelledEvent()
    {
        const string json = """
        {"promotion":"IODA B3","week":8,"data":{
          "ListeCours":[], "ListeAnnulationsCours":[
            {"N":"cancel-1","G":8,"p":254,"d":8,"motif":"Annulation",
             "commentaire":"Panne de chauffage","listeContenus":[
               {"G":0,"C":{"L":"Programmation Réseaux"}},
               {"G":1,"C":[{"L":"PAQUET"}]} ]}
          ]}}
        """;
        var evt = Assert.Single(new HyperplanningParser().Parse(json, 8, "IODA B3"));
        Assert.True(evt.IsCancelled);
        Assert.Equal(new DateTime(2026, 11, 6, 15, 30, 0), evt.Start);
        Assert.Contains("chauffage", evt.CancellationReason);
    }
}
