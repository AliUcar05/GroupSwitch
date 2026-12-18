using System.Text;
using GroupSwitch.Business.Csv;
using GroupSwitch.Business.Services;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using GroupSwitch.Tests.Helpers;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace GroupSwitch.Tests.Services;

/// <summary>
/// Vérifie les exigences 3.4 du projet : groupes, effectifs,
/// étudiants, accents, groupes vides et séparation des blocs.
/// Aucun appel réseau ni fichier PDF attendu sur disque.
/// </summary>
public class GroupExportTests
{
    private sealed class ExportFixture : IDisposable
    {
        public GroupSwitchDbContext Db { get; }
        public int B1Id { get; private set; }
        public int B2Id { get; private set; }
        public int G1Id { get; private set; }
        public int G2Id { get; private set; }
        public int EmptyGroupId { get; private set; }

        private ExportFixture(GroupSwitchDbContext db) => Db = db;

        public static async Task<ExportFixture> CreateAsync()
        {
            var result = new ExportFixture(TestDbContextFactory.Create());
            var db = result.Db;

            var b1 = new StudyBlock { Name = "IODA B1" };
            var b2 = new StudyBlock { Name = "IODA B2" };
            db.StudyBlocks.AddRange(b1, b2);

            var g1 = new PedagogicalGroup { Name = "IODA B1 - G1", Capacity = 8, StudyBlock = b1 };
            var g2 = new PedagogicalGroup { Name = "IODA B1 - G2", Capacity = 8, StudyBlock = b1 };
            var empty = new PedagogicalGroup { Name = "IODA B1 - G3", Capacity = 8, StudyBlock = b1 };
            var otherBlockGroup = new PedagogicalGroup { Name = "IODA B2 - G1", Capacity = 8, StudyBlock = b2 };
            db.PedagogicalGroups.AddRange(g1, g2, empty, otherBlockGroup);

            var emilie = new Student
            {
                StudentNumber = "S101",
                FirstName = "Émilie",
                LastName = "Van den Berg",
                Email = "emilie@example.test"
            };
            var jeanPierre = new Student
            {
                StudentNumber = "S102",
                FirstName = "Jean-Pierre",
                LastName = "D'Ö;Neil",
                Email = "jean@example.test"
            };
            var chloe = new Student
            {
                StudentNumber = "S103",
                FirstName = "Chloé",
                LastName = "Martin",
                Email = "chloe@example.test"
            };
            var noah = new Student
            {
                StudentNumber = "S104",
                FirstName = "Noah",
                LastName = "Bernard",
                Email = "noah@example.test"
            };
            var other = new Student
            {
                StudentNumber = "S999",
                FirstName = "Externe",
                LastName = "AutreBloc",
                Email = "externe@example.test"
            };
            db.Students.AddRange(emilie, jeanPierre, chloe, noah, other);
            await db.SaveChangesAsync();

            db.Assignments.AddRange(
                new Assignment { StudentId = emilie.Id, GroupId = g1.Id, StudyBlockId = b1.Id },
                new Assignment { StudentId = jeanPierre.Id, GroupId = g1.Id, StudyBlockId = b1.Id },
                new Assignment { StudentId = chloe.Id, GroupId = g1.Id, StudyBlockId = b1.Id },
                new Assignment { StudentId = noah.Id, GroupId = g2.Id, StudyBlockId = b1.Id },
                // Même étudiant également inscrit en B2 : ne doit PAS apparaître deux fois dans B1.
                new Assignment { StudentId = emilie.Id, GroupId = otherBlockGroup.Id, StudyBlockId = b2.Id },
                // Étudiant inscrit uniquement en B2 : ne doit pas apparaître dans B1.
                new Assignment { StudentId = other.Id, GroupId = otherBlockGroup.Id, StudyBlockId = b2.Id });
            await db.SaveChangesAsync();

            result.B1Id = b1.Id;
            result.B2Id = b2.Id;
            result.G1Id = g1.Id;
            result.G2Id = g2.Id;
            result.EmptyGroupId = empty.Id;
            return result;
        }

        public void Dispose() => Db.Dispose();
    }

    private static List<string[]> ParseCsv(byte[] data)
    {
        Assert.True(data.Length > 3);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, data[..3]);
        var content = Encoding.UTF8.GetString(data).TrimStart('\uFEFF');
        var rows = CsvFormat.Parse(content);
        Assert.DoesNotContain(rows, row => row.Error is not null);
        return rows.Select(row => row.Values).ToList();
    }

    private static string ExtractPdfText(byte[] bytes)
    {
        Assert.True(bytes.Length > 5);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
        using var stream = new MemoryStream(bytes);
        using var document = PdfDocument.Open(stream);
        Assert.True(document.NumberOfPages > 0);
        return string.Join("\n", document.GetPages()
            .Select(page => ContentOrderTextExtractor.GetText(page)));
    }

    [Fact]
    public async Task ExportCsv_SingleGroup_ContainsMultipleStudents()
    {
        using var fixture = await ExportFixture.CreateAsync();
        var bytes = await new CsvService(fixture.Db)
            .ExportGroupsAsync(fixture.B1Id, fixture.G1Id);
        var rows = ParseCsv(bytes);

        Assert.Equal(new[] { "StudyBlock", "Group", "Capacity", "Students", "StudentNumber", "LastName", "FirstName" }, rows[0]);
        Assert.Equal(4, rows.Count); // En-tête + trois étudiants.
        Assert.All(rows.Skip(1), row =>
        {
            Assert.Equal("IODA B1", row[0]);
            Assert.Equal("IODA B1 - G1", row[1]);
            Assert.Equal("8", row[2]);
            Assert.Equal("3", row[3]);
        });
        Assert.Equal(new[] { "S102", "S103", "S101" }, rows.Skip(1).Select(row => row[4]));
        Assert.DoesNotContain(rows.Skip(1), row => row[4] == "S104");
    }

    [Fact]
    public async Task ExportPdf_SingleGroup_ContainsMultipleStudents()
    {
        using var fixture = await ExportFixture.CreateAsync();
        var pdf = await new GroupPdfService(fixture.Db)
            .ExportGroupsPdfAsync(fixture.B1Id, fixture.G1Id);
        var text = ExtractPdfText(pdf);

        Assert.Contains("IODA B1 - G1 - 3/8 students", text);
        Assert.Contains("S101", text);
        Assert.Contains("S102", text);
        Assert.Contains("S103", text);
        Assert.DoesNotContain("IODA B1 - G2", text);
        Assert.DoesNotContain("IODA B2 - G1", text);
    }

    [Fact]
    public async Task ExportCsv_AllGroups_SameBlock_IncludesEmptyGroup()
    {
        using var fixture = await ExportFixture.CreateAsync();
        var rows = ParseCsv(await new CsvService(fixture.Db)
            .ExportGroupsAsync(fixture.B1Id));

        Assert.Equal(6, rows.Count); // En-tête + 3 en G1 + 1 en G2 + 1 ligne G3 vide.
        Assert.Equal(3, rows.Skip(1).Count(row => row[1] == "IODA B1 - G1"));
        Assert.Single(rows.Skip(1).Where(row => row[1] == "IODA B1 - G2"));

        var empty = Assert.Single(rows.Skip(1).Where(row => row[1] == "IODA B1 - G3"));
        Assert.Equal("8", empty[2]);
        Assert.Equal("0", empty[3]);
        Assert.Equal("", empty[4]);
        Assert.Equal("", empty[5]);
        Assert.Equal("", empty[6]);
    }

    [Fact]
    public async Task ExportPdf_AllGroups_SameBlock_IncludesEmptyGroup()
    {
        using var fixture = await ExportFixture.CreateAsync();
        var text = ExtractPdfText(await new GroupPdfService(fixture.Db)
            .ExportGroupsPdfAsync(fixture.B1Id));

        Assert.Contains("IODA B1 - G1 - 3/8 students", text);
        Assert.Contains("IODA B1 - G2 - 1/8 students", text);
        Assert.Contains("IODA B1 - G3 - 0/8 students", text);
        Assert.Contains("No students assigned.", text);
    }

    [Fact]
    public async Task ExportCsv_PreservesAccentsCompoundNamesAndSeparators()
    {
        using var fixture = await ExportFixture.CreateAsync();
        var rows = ParseCsv(await new CsvService(fixture.Db)
            .ExportGroupsAsync(fixture.B1Id, fixture.G1Id));

        var emilie = Assert.Single(rows.Skip(1).Where(row => row[4] == "S101"));
        Assert.Equal("Van den Berg", emilie[5]);
        Assert.Equal("Émilie", emilie[6]);

        var jeanPierre = Assert.Single(rows.Skip(1).Where(row => row[4] == "S102"));
        Assert.Equal("D'Ö;Neil", jeanPierre[5]); // Le point-virgule ne crée pas de colonne.
        Assert.Equal("Jean-Pierre", jeanPierre[6]);
    }

    [Fact]
    public async Task ExportPdf_PreservesAccentsAndCompoundNames()
    {
        using var fixture = await ExportFixture.CreateAsync();
        var text = ExtractPdfText(await new GroupPdfService(fixture.Db)
            .ExportGroupsPdfAsync(fixture.B1Id, fixture.G1Id));

        Assert.Contains("Émilie", text);
        Assert.Contains("Van den Berg", text);
        Assert.Contains("Jean-Pierre", text);
        Assert.Contains("D'Ö;Neil", text);
    }

    [Fact]
    public async Task ExportCsv_SelectedBlock_DoesNotIncludeAssignmentsOfAnotherBlock()
    {
        using var fixture = await ExportFixture.CreateAsync();
        var rows = ParseCsv(await new CsvService(fixture.Db)
            .ExportGroupsAsync(fixture.B1Id));

        Assert.DoesNotContain(rows.Skip(1), row => row[0] != "IODA B1");
        Assert.DoesNotContain(rows.Skip(1), row => row[1] == "IODA B2 - G1");
        Assert.DoesNotContain(rows.Skip(1), row => row[4] == "S999");
        Assert.Single(rows.Skip(1).Where(row => row[4] == "S101"));
    }

    [Fact]
    public async Task ExportPdf_SelectedBlock_DoesNotIncludeAssignmentsOfAnotherBlock()
    {
        using var fixture = await ExportFixture.CreateAsync();
        var text = ExtractPdfText(await new GroupPdfService(fixture.Db)
            .ExportGroupsPdfAsync(fixture.B1Id));

        Assert.DoesNotContain("IODA B2 - G1", text);
        Assert.DoesNotContain("S999", text);
        Assert.DoesNotContain("AutreBloc", text);
    }
}
