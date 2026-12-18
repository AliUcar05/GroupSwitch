using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Context;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GroupSwitch.Business.Services;

public class GroupPdfService : IGroupPdfService
{
    private readonly GroupSwitchDbContext _context;

    // Titres des colonnes
    private static readonly string[] ColumnTitles =
    {
        "Student number",
        "Last name",
        "First name"
    };

    public GroupPdfService(GroupSwitchDbContext context)
    {
        _context = context;

        // Licence gratuite pour les projets éligibles
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public async Task<byte[]> ExportGroupsPdfAsync(
        int studyBlockId,
        int? groupId = null)
    {
        // ========================================
        // 1. RÉCUPÉRER LE BLOC
        // ========================================

        var block = await _context.StudyBlocks
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == studyBlockId);

        if (block == null)
        {
            throw new InvalidOperationException(
                "Study block not found.");
        }

        // ========================================
        // 2. RÉCUPÉRER LES GROUPES
        // ========================================

        var groups = await _context.PedagogicalGroups
            .AsNoTracking()
            .Include(g => g.Assignments)
            .ThenInclude(a => a.Student)
            .Where(g =>
                g.StudyBlockId == studyBlockId &&
                (groupId == null || g.Id == groupId))
            .OrderBy(g => g.Name)
            .ToListAsync();

        if (groupId != null && groups.Count == 0)
        {
            throw new InvalidOperationException(
                "Group not found in the selected study block.");
        }

        // ========================================
        // 3. GÉNÉRER LE DOCUMENT PDF
        // ========================================

        var document = QuestPDF.Fluent.Document.Create(container =>
        {
            container.Page(page =>
            {
                // Configuration de la page
                page.Size(PageSizes.A4);
                page.Margin(35);

                page.DefaultTextStyle(style =>
                    style.FontSize(10));

                // ========================================
                // HEADER
                // ========================================

                page.Header().Column(header =>
                {
                    header.Item()
                        .Text("GroupSwitch - Pedagogical Groups")
                        .FontSize(18)
                        .Bold()
                        .FontColor(Colors.Blue.Darken3);

                    header.Item()
                        .Text($"Study Block: {block.Name}")
                        .FontSize(12);

                    header.Item()
                        .Text(
                            $"Generated on {DateTime.Now:dd/MM/yyyy HH:mm}")
                        .FontSize(9)
                        .FontColor(Colors.Grey.Darken1);
                });

                // ========================================
                // CONTENT
                // ========================================

                page.Content()
                    .PaddingTop(20)
                    .Column(column =>
                    {
                        if (groups.Count == 0)
                        {
                            column.Item()
                                .Text("No groups found.");
                        }

                        foreach (var group in groups)
                        {
                            // Étudiants du groupe
                            var students = group.Assignments
                                .Select(a => a.Student)
                                .OrderBy(s => s.LastName)
                                .ThenBy(s => s.FirstName)
                                .ToList();

                            // Section du groupe
                            column.Item()
                                .EnsureSpace(65)
                                .Column(section =>
                                {
                                    // Nom du groupe
                                    section.Item()
                                        .PaddingTop(15)
                                        .PaddingBottom(10)
                                        .Text(
                                            $"{group.Name} - " +
                                            $"{students.Count}/{group.Capacity} students")
                                        .FontSize(12)
                                        .Bold()
                                        .FontColor(Colors.Blue.Darken3);

                                    // Tableau
                                    section.Item().Table(table =>
                                    {
                                        // Colonnes
                                        table.ColumnsDefinition(columns =>
                                        {
                                            columns.RelativeColumn(2);
                                            columns.RelativeColumn(3);
                                            columns.RelativeColumn(3);
                                        });

                                        // En-têtes du tableau
                                        table.Header(header =>
                                        {
                                            foreach (var title in ColumnTitles)
                                            {
                                                header.Cell()
                                                    .Background(Colors.Grey.Lighten3)
                                                    .Padding(6)
                                                    .Text(title)
                                                    .Bold();
                                            }
                                        });

                                        // Aucun étudiant
                                        if (students.Count == 0)
                                        {
                                            table.Cell()
                                                .ColumnSpan(3)
                                                .Padding(10)
                                                .Text("No students assigned.");
                                        }
                                        else
                                        {
                                            // Étudiants
                                            foreach (var student in students)
                                            {
                                                // Matricule
                                                table.Cell()
                                                    .BorderBottom(1)
                                                    .BorderColor(Colors.Grey.Lighten2)
                                                    .Padding(6)
                                                    .Text(student.StudentNumber);

                                                // Nom
                                                table.Cell()
                                                    .BorderBottom(1)
                                                    .BorderColor(Colors.Grey.Lighten2)
                                                    .Padding(6)
                                                    .Text(student.LastName);

                                                // Prénom
                                                table.Cell()
                                                    .BorderBottom(1)
                                                    .BorderColor(Colors.Grey.Lighten2)
                                                    .Padding(6)
                                                    .Text(student.FirstName);
                                            }
                                        }
                                    });
                                });
                        }
                    });

                // ========================================
                // FOOTER
                // ========================================

                page.Footer()
                    .AlignCenter()
                    .Text(text =>
                    {
                        text.Span("Page ");
                        text.CurrentPageNumber();
                        text.Span(" / ");
                        text.TotalPages();
                    });
            });
        });

        // ========================================
        // 4. RETOURNER LE PDF
        // ========================================

        return document.GeneratePdf();
    }
}