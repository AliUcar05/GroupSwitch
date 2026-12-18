using System.Text;
using GroupSwitch.Business.Csv;
using GroupSwitch.Business.Services;
using GroupSwitch.Data.Models;
using GroupSwitch.Tests.Helpers;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Tests.Services;

public class CsvServiceTests
{
    private static MemoryStream FileStream(string content) =>
        new(Encoding.UTF8.GetBytes(content));

    [Fact]
    public async Task ImportStudents_DetectsCaseInsensitiveDuplicatesInDbAndFile()
    {
        using var db = TestDbContextFactory.Create();
        db.Students.Add(new Student
        {
            StudentNumber = "S100",
            FirstName = "Zoé",
            LastName = "Martin",
            Email = "zoe@example.com"
        });
        await db.SaveChangesAsync();

        var csv = "StudentNumber;FirstName;LastName;Email\n" +
                  "s100;Autre;Nom;autre@example.com\n" +
                  "S101;Lea;Dupond;LEA@example.com\n" +
                  "s102;Lea;Bis;lea@EXAMPLE.COM\n" +
                  "S103;Alice;Durand;alice@example.com\n";

        var result = await new CsvService(db).ImportStudentsAsync(FileStream(csv));
        Assert.Equal(2, result.ImportedCount);
        Assert.Equal(2, result.ErrorCount);
        Assert.Equal(3, await db.Students.CountAsync());
    }

    [Fact]
    public async Task ImportStudents_ContinuesAfterInvalidOrDuplicateRows()
    {
        using var db = TestDbContextFactory.Create();
        var csv = "StudentNumber;FirstName;LastName;Email\n" +
                  "S101;Léa;Dupont;lea@example.com\n" +
                  "S101;Autre;Nom;autre@example.com\n" +
                  "S102;Nora;Martin;adresse-invalide\n" +
                  "S103;Omar;Benali;omar@example.com\n";

        var result = await new CsvService(db).ImportStudentsAsync(FileStream(csv));

        Assert.Equal(2, result.ImportedCount);
        Assert.Equal(2, result.ErrorCount);
        Assert.Equal([3L, 4L], result.Errors.Select(e => e.Line));
        Assert.Equal(2, await db.Students.CountAsync());
    }

    [Fact]
    public async Task ImportAssignments_AllowsTwoBlocksButChecksCapacity()
    {
        using var db = TestDbContextFactory.Create();
        var b1 = new StudyBlock { Name = "IODA B1" };
        var b2 = new StudyBlock { Name = "IODA B2" };
        db.StudyBlocks.AddRange(b1, b2);
        db.PedagogicalGroups.AddRange(
            new PedagogicalGroup { Name = "IODA B1 - G1", Capacity = 1, StudyBlock = b1 },
            new PedagogicalGroup { Name = "IODA B2 - G1", Capacity = 2, StudyBlock = b2 });
        db.Students.AddRange(
            new Student { StudentNumber = "S101", FirstName = "Léa", LastName = "Dupont", Email = "lea@example.com" },
            new Student { StudentNumber = "S102", FirstName = "Nora", LastName = "Martin", Email = "nora@example.com" });
        await db.SaveChangesAsync();

        var csv = "StudentNumber;StudyBlock;Group\n" +
                  "S101;IODA B1;IODA B1 - G1\n" +
                  "S101;IODA B2;IODA B2 - G1\n" +
                  "S102;IODA B1;IODA B1 - G1\n" +
                  "S102;IODA B2;IODA B2 - G100\n";

        var result = await new CsvService(db).ImportAssignmentsAsync(FileStream(csv));

        Assert.Equal(2, result.ImportedCount);
        Assert.Equal(2, result.ErrorCount);
        Assert.Contains(result.Errors, e => e.Message.Contains("full"));
        Assert.Contains(result.Errors, e => e.Message.Contains("not found"));
        Assert.Equal(2, await db.Assignments.CountAsync());
    }

    [Fact]
    public async Task ExportGroups_KeepsEmptyGroupsAndAccentsButNotOtherBlocks()
    {
        using var db = TestDbContextFactory.Create();
        var b1 = new StudyBlock { Name = "IODA B1" };
        var b2 = new StudyBlock { Name = "IODA B2" };
        db.StudyBlocks.AddRange(b1, b2);
        var g1 = new PedagogicalGroup { Name = "IODA B1 - G1", Capacity = 2, StudyBlock = b1 };
        var g2 = new PedagogicalGroup { Name = "IODA B1 - G2", Capacity = 3, StudyBlock = b1 };
        var g3 = new PedagogicalGroup { Name = "IODA B2 - G1", Capacity = 2, StudyBlock = b2 };
        db.PedagogicalGroups.AddRange(g1, g2, g3);
        var student = new Student { StudentNumber = "S101", FirstName = "Léa", LastName = "D'Ö;Neil", Email = "lea@example.com" };
        db.Students.Add(student);
        await db.SaveChangesAsync();
        db.Assignments.Add(new Assignment { StudentId = student.Id, GroupId = g1.Id, StudyBlockId = b1.Id });
        db.Assignments.Add(new Assignment { StudentId = student.Id, GroupId = g3.Id, StudyBlockId = b2.Id });
        await db.SaveChangesAsync();

        var data = await new CsvService(db).ExportGroupsAsync(b1.Id);
        Assert.True(data.Take(3).SequenceEqual(new byte[] { 0xEF, 0xBB, 0xBF }));
        var rows = CsvFormat.Parse(Encoding.UTF8.GetString(data).TrimStart('\uFEFF'));
        Assert.Equal(3, rows.Count);
        Assert.Equal("D'Ö;Neil", rows[1].Values[5]);
        Assert.Equal("IODA B1 - G2", rows[2].Values[1]);
        Assert.Equal("0", rows[2].Values[3]);
        Assert.DoesNotContain(rows, r => r.Values.Contains("IODA B2"));
    }

    [Fact]
    public void CsvFormat_EscapesQuotedFieldsAndProtectsFormulas()
    {
        var text = CsvFormat.Write(new List<IEnumerable<string?>>
        {
            new[] { "Nom", "Note" },
            new[] { "Nom; avec guillemet \"X\"", "=1+1" }
        });
        var rows = CsvFormat.Parse(text);
        Assert.Equal("Nom; avec guillemet \"X\"", rows[1].Values[0]);
        Assert.Equal("'=1+1", rows[1].Values[1]);
    }

    [Fact]
    public async Task ImportGroups_ImportsValidRows_AndReportsDuplicatesAndInvalidRows()
    {
        using var db = TestDbContextFactory.Create();
        db.StudyBlocks.AddRange(
            new StudyBlock { Name = "IODA B1" },
            new StudyBlock { Name = "IODA B2" });
        await db.SaveChangesAsync();

        var csv = "StudyBlock;Group;Capacity\n" +
                  "IODA B1;G1;30\n" +
                  "IODA B1;g1;30\n" +
                  "IODA B2;G1;25\n" +
                  "IODA B4;G1;20\n" +
                  "IODA B1;G2;0\n" +
                  $"IODA B1;{new string('X', 51)};30\n";

        var result = await new CsvService(db).ImportGroupsAsync(FileStream(csv));

        Assert.Equal(2, result.ImportedCount);
        Assert.Equal(4, result.ErrorCount);
        Assert.Equal(2, await db.PedagogicalGroups.CountAsync());
        Assert.Contains(result.Errors, e => e.Message.Contains("already exists"));
        Assert.Contains(result.Errors, e => e.Message.Contains("not found"));
        Assert.Contains(result.Errors, e => e.Message.Contains("capacity"));
        Assert.Contains(result.Errors, e => e.Message.Contains("50"));
    }

    [Fact]
    public async Task ImportActivities_ImportsPerBlock_AndReportsInvalidRows()
    {
        using var db = TestDbContextFactory.Create();
        db.StudyBlocks.AddRange(
            new StudyBlock { Name = "IODA B1" },
            new StudyBlock { Name = "IODA B2" });
        await db.SaveChangesAsync();

        var csv = "StudyBlock;Activity\n" +
                  "IODA B1;Mathématiques\n" +
                  "IODA B1;mathématiques\n" +
                  "IODA B2;Mathématiques\n" +
                  "IODA B4;Inconnu\n" +
                  "IODA B1;\n" +
                  $"IODA B1;{new string('X', 101)}\n";

        var result = await new CsvService(db).ImportActivitiesAsync(FileStream(csv));

        Assert.Equal(2, result.ImportedCount);
        Assert.Equal(4, result.ErrorCount);
        Assert.Equal(2, await db.Activities.CountAsync());
        Assert.Contains(result.Errors, e => e.Message.Contains("already exists"));
        Assert.Contains(result.Errors, e => e.Message.Contains("not found"));
        Assert.Contains(result.Errors, e => e.Message.Contains("required"));
        Assert.Contains(result.Errors, e => e.Message.Contains("100"));
    }

    [Fact]
    public async Task ImportGroups_RejectsInvalidHeaders()
    {
        using var db = TestDbContextFactory.Create();
        var csv = "StudyBlock;Group;IncorrectHeader\nIODA B1;G1;30\n";
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new CsvService(db).ImportGroupsAsync(FileStream(csv)));
    }
}
