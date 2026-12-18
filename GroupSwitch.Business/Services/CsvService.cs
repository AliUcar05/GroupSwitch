using System.ComponentModel.DataAnnotations;
using System.Text;
using GroupSwitch.Business.Csv;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Business.Models;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services;

public class CsvService : ICsvService
{
    private readonly GroupSwitchDbContext _context;

    public CsvService(GroupSwitchDbContext context)
    {
        _context = context;
    }

    // ===========================
    // IMPORT STUDENTS
    // ===========================

    public async Task<CsvImportResult> ImportStudentsAsync(Stream file)
    {
        var rows = await ReadRowsAsync(
            file,
            "StudentNumber",
            "FirstName",
            "LastName",
            "Email"
        );

        var result = new CsvImportResult();

        // Précharger les clés pour éviter une requête SQL de doublon par ligne.
        // SaveChanges reste individuel pour conserver les erreurs par ligne.
        var existingStudents = await _context.Students
            .AsNoTracking()
            .Select(s => new { s.StudentNumber, s.Email })
            .ToListAsync();

        var numbers = new HashSet<string>(
            existingStudents.Select(s => s.StudentNumber),
            StringComparer.OrdinalIgnoreCase);

        var emails = new HashSet<string>(
            existingStudents.Select(s => s.Email),
            StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows)
        {
            if (!CheckRow(row, 4, result))
                continue;

            var v = row.Values.Select(s => s.Trim()).ToArray();

            var student = new Student
            {
                StudentNumber = v[0],
                FirstName = v[1],
                LastName = v[2],
                Email = v[3]
            };

            var validation = new List<ValidationResult>();

            if (!Validator.TryValidateObject(
                    student,
                    new ValidationContext(student),
                    validation,
                    true) ||
                v.Any(string.IsNullOrWhiteSpace))
            {
                AddError(
                    result,
                    row.Line,
                    "Missing or invalid required fields (student number, last name, first name, email)."
                );

                continue;
            }

            if (numbers.Contains(student.StudentNumber) ||
                emails.Contains(student.Email))
            {
                AddError(
                    result,
                    row.Line,
                    $"Student number or email address already in use: {v[0]}."
                );

                continue;
            }

            _context.Students.Add(student);

            try
            {
                await _context.SaveChangesAsync();
                numbers.Add(student.StudentNumber);
                emails.Add(student.Email);
                result.ImportedCount++;
            }
            catch (DbUpdateException)
            {
                _context.Entry(student).State = EntityState.Detached;

                AddError(
                    result,
                    row.Line,
                    "Cannot create the student (database constraint)."
                );
            }
        }

        return result;
    }


    // ===========================
    // IMPORT GROUPS
    // ===========================

    public async Task<CsvImportResult> ImportGroupsAsync(Stream file)
    {
        var rows = await ReadRowsAsync(file, "StudyBlock", "Group", "Capacity");
        var result = new CsvImportResult();

        foreach (var row in rows)
        {
            if (!CheckRow(row, 3, result))
                continue;

            var values = row.Values.Select(v => v.Trim()).ToArray();
            string blockName = values[0];
            string groupName = values[1];

            if (string.IsNullOrWhiteSpace(blockName) ||
                string.IsNullOrWhiteSpace(groupName))
            {
                AddError(result, row.Line, "Study block and group are required.");
                continue;
            }

            if (!int.TryParse(values[2], out int capacity) || capacity <= 0)
            {
                AddError(result, row.Line, "Capacity must be a positive integer.");
                continue;
            }

            var block = await _context.StudyBlocks.FirstOrDefaultAsync(b =>
                b.Name.ToUpper() == blockName.ToUpper());

            if (block is null)
            {
                AddError(result, row.Line, $"Study block '{blockName}' was not found.");
                continue;
            }

            bool exists = await _context.PedagogicalGroups.AnyAsync(g =>
                g.StudyBlockId == block.Id &&
                g.Name.ToUpper() == groupName.ToUpper());

            if (exists)
            {
                AddError(result, row.Line,
                    $"Group '{groupName}' already exists in {block.Name}.");
                continue;
            }

            var group = new PedagogicalGroup
            {
                Name = groupName,
                Capacity = capacity,
                StudyBlockId = block.Id
            };

            var validation = new List<ValidationResult>();
            if (!Validator.TryValidateObject(
                    group, new ValidationContext(group), validation, true))
            {
                AddError(result, row.Line,
                    "Invalid group name (maximum 50 characters) or capacity.");
                continue;
            }

            _context.PedagogicalGroups.Add(group);

            try
            {
                await _context.SaveChangesAsync();
                result.ImportedCount++;
            }
            catch (DbUpdateException)
            {
                _context.Entry(group).State = EntityState.Detached;
                AddError(result, row.Line,
                    $"Cannot import group '{groupName}'.");
            }
        }

        return result;
    }

    // ===========================
    // IMPORT ACTIVITIES
    // ===========================

    public async Task<CsvImportResult> ImportActivitiesAsync(Stream file)
    {
        var rows = await ReadRowsAsync(file, "StudyBlock", "Activity");
        var result = new CsvImportResult();

        foreach (var row in rows)
        {
            if (!CheckRow(row, 2, result))
                continue;

            var values = row.Values.Select(v => v.Trim()).ToArray();
            string blockName = values[0];
            string activityName = values[1];

            if (string.IsNullOrWhiteSpace(blockName) ||
                string.IsNullOrWhiteSpace(activityName))
            {
                AddError(result, row.Line, "Study block and activity are required.");
                continue;
            }

            var block = await _context.StudyBlocks.FirstOrDefaultAsync(b =>
                b.Name.ToUpper() == blockName.ToUpper());

            if (block is null)
            {
                AddError(result, row.Line, $"Study block '{blockName}' was not found.");
                continue;
            }

            // SQLite UPPER() ne convertit pas les accents comme .NET (é, è...).
            var existingNames = await _context.Activities
                .Where(a => a.StudyBlockId == block.Id)
                .Select(a => a.Name)
                .ToListAsync();

            bool exists = existingNames.Any(name => SameText(name, activityName));

            if (exists)
            {
                AddError(result, row.Line,
                    $"Activity '{activityName}' already exists in {block.Name}.");
                continue;
            }

            var activity = new Activity
            {
                Name = activityName,
                StudyBlockId = block.Id
            };

            var validation = new List<ValidationResult>();
            if (!Validator.TryValidateObject(
                    activity, new ValidationContext(activity), validation, true))
            {
                AddError(result, row.Line,
                    "Invalid activity name (maximum 100 characters).");
                continue;
            }

            _context.Activities.Add(activity);

            try
            {
                await _context.SaveChangesAsync();
                result.ImportedCount++;
            }
            catch (DbUpdateException)
            {
                _context.Entry(activity).State = EntityState.Detached;
                AddError(result, row.Line,
                    $"Cannot import activity '{activityName}'.");
            }
        }

        return result;
    }

    // ===========================
    // IMPORT ASSIGNMENTS
    // ===========================

    public async Task<CsvImportResult> ImportAssignmentsAsync(Stream file)
    {
        var rows = await ReadRowsAsync(
            file,
            "StudentNumber",
            "StudyBlock",
            "Group"
        );

        var result = new CsvImportResult();

        foreach (var row in rows)
        {
            if (!CheckRow(row, 3, result))
                continue;

            var v = row.Values.Select(s => s.Trim()).ToArray();

            if (v.Any(string.IsNullOrWhiteSpace))
            {
                AddError(
                    result,
                    row.Line,
                    "Student number, study block, and group are required."
                );

                continue;
            }

            string number = v[0].ToUpperInvariant();
            string blockName = v[1].ToUpperInvariant();
            string groupName = v[2].ToUpperInvariant();

            var student = await _context.Students
                .FirstOrDefaultAsync(s =>
                    s.StudentNumber.ToUpper() == number
                );

            var block = await _context.StudyBlocks
                .FirstOrDefaultAsync(b =>
                    b.Name.ToUpper() == blockName
                );

            if (student is null || block is null)
            {
                AddError(result, row.Line, "Student or study block not found.");
                continue;
            }

            var group = await _context.PedagogicalGroups
                .FirstOrDefaultAsync(g =>
                    g.StudyBlockId == block.Id &&
                    g.Name.ToUpper() == groupName
                );

            if (group is null)
            {
                AddError(
                    result,
                    row.Line,
                    $"Group '{v[2]}' was not found in study block '{v[1]}'."
                );

                continue;
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            bool exists = await _context.Assignments.AnyAsync(a =>
                a.StudentId == student.Id &&
                a.StudyBlockId == block.Id
            );

            if (exists)
            {
                AddError(
                    result,
                    row.Line,
                    $"The student already has an assignment in {block.Name}."
                );

                continue;
            }

            int count = await _context.Assignments.CountAsync(a =>
                a.GroupId == group.Id
            );

            if (count >= group.Capacity)
            {
                AddError(
                    result,
                    row.Line,
                    $"Group '{group.Name}' is full ({count}/{group.Capacity})."
                );

                continue;
            }

            var assignment = new Assignment
            {
                StudentId = student.Id,
                GroupId = group.Id,
                StudyBlockId = block.Id
            };

            _context.Assignments.Add(assignment);

            try
            {
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                result.ImportedCount++;
            }
            catch (DbUpdateException)
            {
                _context.Entry(assignment).State = EntityState.Detached;

                AddError(
                    result,
                    row.Line,
                    "Cannot save the assignment (database constraint)."
                );
            }
        }

        return result;
    }

    // ===========================
    // IMPORT STUDENT ACTIVITIES
    // ===========================

    public async Task<CsvImportResult> ImportStudentActivitiesAsync(Stream file)
    {
        // Le groupe Hyperplanning n'est plus nécessaire.
        // On importe seulement l'étudiant, son bloc et son activité.

        var rows = await ReadRowsAsync(
            file,
            "StudentNumber",
            "StudyBlock",
            "Activity"
        );

        var result = new CsvImportResult();

        foreach (var row in rows)
        {
            if (!CheckRow(row, 3, result))
                continue;

            var v = row.Values.Select(s => s.Trim()).ToArray();

            if (v.Any(string.IsNullOrWhiteSpace))
            {
                AddError(
                    result,
                    row.Line,
                    "Student number, study block, and activity are required."
                );

                continue;
            }

            string number = v[0].ToUpperInvariant();
            string blockName = v[1].ToUpperInvariant();
            string activityName = v[2].ToUpperInvariant();

            // Vérifier l'étudiant
            var student = await _context.Students
                .FirstOrDefaultAsync(s =>
                    s.StudentNumber.ToUpper() == number
                );

            // Vérifier le bloc
            var block = await _context.StudyBlocks
                .FirstOrDefaultAsync(b =>
                    b.Name.ToUpper() == blockName
                );

            if (student is null || block is null)
            {
                AddError(result, row.Line, "Student or study block not found.");
                continue;
            }

            // Vérifier que l'activité appartient au bloc
            // Comparaison côté C# pour gérer correctement les accents.
            var blockActivities = await _context.Activities
                .Where(a => a.StudyBlockId == block.Id)
                .ToListAsync();

            var activity = blockActivities
                .FirstOrDefault(a => SameText(a.Name, v[2]));

            if (activity is null)
            {
                AddError(
                    result,
                    row.Line,
                    $"Activity '{v[2]}' was not found in {v[1]}."
                );

                continue;
            }

            // Vérifier si l'étudiant suit déjà ce cours
            bool exists = await _context.StudentActivities.AnyAsync(s =>
                s.StudentId == student.Id &&
                s.ActivityId == activity.Id
            );

            if (exists)
            {
                AddError(
                    result,
                    row.Line,
                    "The student is already enrolled in this activity."
                );

                continue;
            }

            // Inscription de l'étudiant à l'activité
            var enrollment = new StudentActivity
            {
                StudentId = student.Id,
                ActivityId = activity.Id
            };

            _context.StudentActivities.Add(enrollment);

            try
            {
                await _context.SaveChangesAsync();
                result.ImportedCount++;
            }
            catch (DbUpdateException)
            {
                _context.Entry(enrollment).State = EntityState.Detached;

                AddError(
                    result,
                    row.Line,
                    "Cannot enroll the student in this activity."
                );
            }
        }

        return result;
    }

    // ===========================
    // EXPORT GROUPS
    // ===========================

    public async Task<byte[]> ExportGroupsAsync(
        int studyBlockId,
        int? groupId = null)
    {
        var block = await _context.StudyBlocks
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == studyBlockId)
            ?? throw new InvalidOperationException(
                $"Study block {studyBlockId} was not found."
            );

        var groups = await _context.PedagogicalGroups
            .AsNoTracking()
            .Include(g => g.Assignments)
            .ThenInclude(a => a.Student)
            .Where(g =>
                g.StudyBlockId == studyBlockId &&
                (groupId == null || g.Id == groupId.Value)
            )
            .OrderBy(g => g.Name)
            .ToListAsync();

        if (groupId.HasValue && groups.Count == 0)
        {
            throw new InvalidOperationException(
                $"Group {groupId.Value} does not belong to study block {studyBlockId}."
            );
        }

        var rows = new List<IEnumerable<string?>>
        {
            new[]
            {
                "StudyBlock",
                "Group",
                "Capacity",
                "Students",
                "StudentNumber",
                "LastName",
                "FirstName"
            }
        };

        foreach (var group in groups)
        {
            var students = group.Assignments
                .Select(a => a.Student)
                .OrderBy(s => s.LastName)
                .ThenBy(s => s.FirstName)
                .ToList();

            if (students.Count == 0)
            {
                rows.Add(new[]
                {
                    block.Name,
                    group.Name,
                    group.Capacity.ToString(),
                    "0",
                    "",
                    "",
                    ""
                });
            }
            else
            {
                foreach (var student in students)
                {
                    rows.Add(new[]
                    {
                        block.Name,
                        group.Name,
                        group.Capacity.ToString(),
                        students.Count.ToString(),
                        student.StudentNumber,
                        student.LastName,
                        student.FirstName
                    });
                }
            }
        }

        // UTF-8 avec BOM pour conserver les accents dans Excel
        var bom = Encoding.UTF8.GetPreamble();
        var content = Encoding.UTF8.GetBytes(CsvFormat.Write(rows));

        return bom.Concat(content).ToArray();
    }

    // ===========================
    // READ CSV
    // ===========================

    private static async Task<List<CsvRow>> ReadRowsAsync(
        Stream file,
        params string[] expectedHeaders)
    {
        using var reader = new StreamReader(
            file,
            new UTF8Encoding(false, true),
            detectEncodingFromByteOrderMarks: true,
            leaveOpen: true
        );

        string text = await reader.ReadToEndAsync();

        var rows = CsvFormat.Parse(text);

        if (rows.Count == 0 ||
            rows[0].Error is not null ||
            rows[0].Values.Length != expectedHeaders.Length ||
            !rows[0].Values
                .Select(h => h.Trim().TrimStart('\uFEFF'))
                .SequenceEqual(
                    expectedHeaders,
                    StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Invalid CSV headers. Expected columns: " +
                string.Join(";", expectedHeaders)
            );
        }

        return rows.Skip(1).ToList();
    }

    // ===========================
    // VALIDATE CSV ROW
    // ===========================

    private static bool CheckRow(
        CsvRow row,
        int columns,
        CsvImportResult result)
    {
        if (row.Error is not null)
        {
            AddError(result, row.Line, row.Error);
            return false;
        }

        if (row.Values.Length != columns)
        {
            AddError(
                result,
                row.Line,
                $"Incorrect number of columns (expected: {columns})."
            );

            return false;
        }

        return true;
    }

    private static bool SameText(string left, string right)
    {
        return string.Equals(
            left.Trim().Normalize(NormalizationForm.FormC),
            right.Trim().Normalize(NormalizationForm.FormC),
            StringComparison.OrdinalIgnoreCase);
    }

    // ===========================
    // ADD CSV ERROR
    // ===========================

    private static void AddError(
        CsvImportResult result,
        long line,
        string message)
    {
        result.Errors.Add(new CsvImportError(line, message));
    }
}