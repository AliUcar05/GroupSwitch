using GroupSwitch.Business.Hyperplanning;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Business.Models;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    public class TimetableService : ITimetableService
    {
        private readonly GroupSwitchDbContext _context;
        private readonly HyperplanningOptions _options;
        private readonly TimeProvider _clock;

        public TimetableService(
            GroupSwitchDbContext context,
            HyperplanningOptions options,
            TimeProvider? clock = null)
        {
            _context = context;
            _options = options;
            _clock = clock ?? TimeProvider.System;
        }

        // Vérifier les conflits après un changement de groupe
        public async Task<TimetableCheckResult> CheckChangeAsync(
            int studentId,
            int assignmentId,
            int desiredGroupId)
        {
            // ===========================
            // 1. VERIFY ASSIGNMENT
            // ===========================

            var assignment = await _context.Assignments
                .FirstOrDefaultAsync(a =>
                    a.Id == assignmentId &&
                    a.StudentId == studentId);

            var desiredGroup = await _context.PedagogicalGroups
                .FirstOrDefaultAsync(g => g.Id == desiredGroupId);

            if (assignment == null || desiredGroup == null)
            {
                return Unknown("Assignment or group not found.");
            }

            if (assignment.StudyBlockId != desiredGroup.StudyBlockId)
            {
                return Unknown(
                    "The requested group belongs to a different study block.");
            }

            // ===========================
            // 2. GET ALL ASSIGNMENTS
            // ===========================

            var assignments = await _context.Assignments
                .Where(a => a.StudentId == studentId)
                .ToListAsync();

            // ===========================
            // 3. GET STUDENT ACTIVITIES
            // ===========================

            var studentActivities = await _context.StudentActivities
                .Include(s => s.Activity)
                .Where(s => s.StudentId == studentId)
                .ToListAsync();

            if (studentActivities.Count == 0)
            {
                return Unknown(
                    "No enrolled activities were found for this student.");
            }

            // ===========================
            // 4. SIMULATE GROUP CHANGE
            // ===========================

            // On remplace uniquement le groupe du bloc concerné.
            // Les groupes des autres blocs restent inchangés.

            var selectedGroupByBlock = assignments.ToDictionary(
                a => a.StudyBlockId,
                a => a.StudyBlockId == assignment.StudyBlockId
                    ? desiredGroupId
                    : a.GroupId
            );

            // Vérifier que chaque cours possède une affectation
            foreach (var enrollment in studentActivities)
            {
                int blockId = enrollment.Activity.StudyBlockId;

                if (!selectedGroupByBlock.ContainsKey(blockId))
                {
                    return Unknown(
                        $"No assignment was found for the study block of '{enrollment.Activity.Name}'.");
                }
            }

            // ===========================
            // 5. VERIFY GROUPS
            // ===========================

            var groupIds = selectedGroupByBlock.Values
                .Distinct()
                .ToArray();

            var groups = await _context.PedagogicalGroups
                .Where(g => groupIds.Contains(g.Id))
                .ToDictionaryAsync(g => g.Id);

            if (groups.Count != groupIds.Length ||
                groups.Values.Any(g =>
                    !selectedGroupByBlock.TryGetValue(
                        g.StudyBlockId,
                        out var id) ||
                    id != g.Id))
            {
                return Unknown(
                    "An assignment references a missing or inconsistent group.");
            }

            // ===========================
            // 6. GET STUDY BLOCKS
            // ===========================

            var blockIds = studentActivities
                .Select(a => a.Activity.StudyBlockId)
                .Distinct()
                .ToArray();

            var blocks = await _context.StudyBlocks
                .Where(b => blockIds.Contains(b.Id))
                .ToListAsync();

            if (blocks.Count != blockIds.Length ||
                blocks.Any(b =>
                    b.Name is not ("IODA B1" or "IODA B2" or "IODA B3")))
            {
                return Unknown(
                    "Study block not found or not supported by Hyperplanning.");
            }

            // ===========================
            // 7. DEFINE DATE RANGE
            // ===========================

            var tz = TimeZoneInfo.FindSystemTimeZoneById(
                "Europe/Brussels");

            var localToday = TimeZoneInfo
                .ConvertTime(_clock.GetUtcNow(), tz)
                .Date;

            var from = !_options.IncludePastSessions && localToday > _options.FromDate.Date
                ? localToday
                : _options.FromDate.Date;

            var until = _options.UntilExclusive.Date;

            if (until <= from)
            {
                return Unknown(
                    "The timetable check period has ended or is invalid.");
            }

            // ===========================
            // 8. CALCULATE WEEKS
            // ===========================

            var firstMonday = from.AddDays(
                -(((int)from.DayOfWeek + 6) % 7));

            var weeks = new List<int>();

            for (
                var monday = firstMonday;
                monday < until;
                monday = monday.AddDays(7))
            {
                int week = (int)(
                    monday - HyperplanningDateConverter.FirstMonday
                ).TotalDays / 7 + 1;

                if (week is < 1 or > 55)
                {
                    return Unknown(
                        "Date is outside the configured Hyperplanning academic year.");
                }

                weeks.Add(week);
            }

            // ===========================
            // 9. VERIFY HYPERPLANNING SYNC
            // ===========================

            var promotions = blocks
                .Select(b => b.Name)
                .ToArray();

            var syncs = await _context.HyperplanningSyncs
                .Where(s =>
                    s.AcademicYear == _options.AcademicYear &&
                    promotions.Contains(s.Promotion) &&
                    weeks.Contains(s.Week))
                .Select(s => new
                {
                    s.Promotion,
                    s.Week
                })
                .ToListAsync();

            // L'absence d'une seule semaine interdit de conclure à la compatibilité.
            // Signaler TOUTES les semaines manquantes évite de découvrir les
            // problèmes un par un après chaque nouvelle tentative de déplacement.
            var syncedWeeks = syncs
                .Select(s => (s.Promotion, s.Week))
                .ToHashSet();

            var missingWeeks = promotions
                .SelectMany(promotion => weeks
                    .Where(week => !syncedWeeks.Contains((promotion, week)))
                    .Select(week => (Promotion: promotion, Week: week)))
                .ToList();

            if (missingWeeks.Count > 0)
            {
                var details = missingWeeks
                    .GroupBy(item => item.Promotion)
                    .Select(group =>
                        $"{group.Key}: week(s) {string.Join(", ", group.Select(item => item.Week))}");

                return Unknown(
                    "Incomplete Hyperplanning synchronization. " +
                    $"Missing weeks: {string.Join(" ; ", details)}. " +
                    "Import the listed weeks before moving the student.");
            }

            // ===========================
            // 10. GET SCHEDULED SESSIONS
            // ===========================

            var activityIds = studentActivities
                .Select(s => s.ActivityId)
                .Distinct()
                .ToArray();

            var rows = await _context.ScheduledSessions
                .AsNoTracking()
                .Include(s => s.Activity)
                .Where(s =>
                    activityIds.Contains(s.ActivityId) &&
                    s.StartTime < until &&
                    s.EndTime > from &&
                    (
                        s.SourceKey == null ||
                        s.AcademicYear == _options.AcademicYear
                    ))
                .ToListAsync();

            // ===========================
            // 11. SELECT RELEVANT SESSIONS
            // ===========================
            // Le cours commun (groupe null + label vide/commun/bloc)
            // appartient à tous les groupes DU MEME BLOC.
            // Les cours G1/G2 restent spécifiques à leur groupe.
            // Les sous-groupes A/B non affectés restent indéterminés.

            var relevant = new List<ScheduledSession>();

            foreach (var enrollment in studentActivities)
            {
                int blockId = enrollment.Activity.StudyBlockId;
                int mainGroupId = selectedGroupByBlock[blockId];

                string blockName = blocks.First(b => b.Id == blockId).Name;
                string mainGroupName = groups[mainGroupId].Name;
                int? mainGroupNumber = GetGroupNumber(mainGroupName);

                var activityRows = rows
                    .Where(s => s.ActivityId == enrollment.ActivityId)
                    .ToList();

                if (activityRows.Count == 0)
                {
                    return Unknown(
                        $"No sessions found for course '{enrollment.Activity.Name}' " +
                        $"from {from:dd/MM/yyyy} to {until.AddDays(-1):dd/MM/yyyy}. " +
                        "Check that this enrolled course has sessions " +
                        "in the imported Hyperplanning data for this period.");
                }

                // Un cours sans G1/G2 = cours commun au bloc.
                var commonRows = activityRows
                    .Where(s => IsCommonSession(s, blockName))
                    .ToList();

                // Cours spécifiquement destiné à G1/G2...
                var mainRows = activityRows
                    .Where(s =>
                        (s.PedagogicalGroupId == mainGroupId &&
                         (string.IsNullOrWhiteSpace(s.HyperplanningGroupLabel) ||
                          (mainGroupNumber.HasValue &&
                           GetGroupNumber(s.HyperplanningGroupLabel) == mainGroupNumber))) ||
                        (s.PedagogicalGroupId == null &&
                         !IsCommonSession(s, blockName) &&
                         mainGroupNumber.HasValue &&
                         GetGroupNumber(s.HyperplanningGroupLabel) == mainGroupNumber))
                    .ToList();

                // Ne pas attribuer au hasard les vrais sous-groupes A/B.
                var unresolvedSubgroups = activityRows
                    .Where(s =>
                        !IsCommonSession(s, blockName) &&
                        !string.IsNullOrWhiteSpace(s.HyperplanningGroupLabel) &&
                        GetGroupNumber(s.HyperplanningGroupLabel) == null)
                    .ToList();

                if (unresolvedSubgroups.Count > 0)
                {
                    var subgroupLabels = unresolvedSubgroups
                        .Select(session => session.HyperplanningGroupLabel!.Trim())
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(label => label)
                        .ToList();

                    return Unknown(
                        $"Course '{enrollment.Activity.Name}' contains " +
                        $"Hyperplanning subgroups ({string.Join(", ", subgroupLabels)}), " +
                        "but the student's subgroup is not specified. " +
                        "The move is blocked because the exact timetable cannot be verified.");
                }

                // Les cours 100 % communs sont valides : aucun cours G1/G2 requis.
                if (commonRows.Count == 0 && mainRows.Count == 0)
                {
                    return Unknown(
                        $"No session for course '{enrollment.Activity.Name}' matches " +
                        $"destination group {mainGroupName} " +
                        $"from {from:dd/MM/yyyy} to {until.AddDays(-1):dd/MM/yyyy}. " +
                        "Check the group labels and the sessions imported from Hyperplanning.");
                }

                relevant.AddRange(commonRows);
                relevant.AddRange(mainRows);
            }

            // ===========================
            // 14. HANDLE CANCELLATIONS
            // ===========================

            var cancelled = relevant
                .Where(s => s.IsCancelled)
                .ToList();

            var active = relevant
                .Where(s =>
                    !s.IsCancelled &&
                    !cancelled.Any(c =>
                        c.ActivityId == s.ActivityId &&
                        c.PedagogicalGroupId == s.PedagogicalGroupId &&
                        c.HyperplanningGroupLabel == s.HyperplanningGroupLabel &&
                        c.StartTime == s.StartTime &&
                        c.EndTime == s.EndTime))
                .GroupBy(s => new
                {
                    s.ActivityId,
                    s.StartTime,
                    s.EndTime
                })
                .Select(g => g.First())
                .OrderBy(s => s.StartTime)
                .ToList();

            // ===========================
            // 15. DETECT CONFLICTS
            // ===========================

            for (int i = 0; i < active.Count; i++)
            {
                for (int j = i + 1; j < active.Count; j++)
                {
                    var first = active[i];
                    var second = active[j];

                    // Les séances sont triées par heure de début
                    if (second.StartTime >= first.EndTime)
                    {
                        break;
                    }

                    // Vérifier le chevauchement
                    bool conflict =
                        first.StartTime < second.EndTime &&
                        second.StartTime < first.EndTime;

                    if (conflict)
                    {
                        return new TimetableCheckResult
                        {
                            Status = TimetableStatus.Conflict,

                            Reason =
                                $"Conflict on {second.StartTime:dd/MM/yyyy}: " +
                                $"{first.Activity.Name} " +
                                $"({first.StartTime:HH:mm}-{first.EndTime:HH:mm}) / " +
                                $"{second.Activity.Name} " +
                                $"({second.StartTime:HH:mm}-{second.EndTime:HH:mm})."
                        };
                    }
                }
            }

            // ===========================
            // 16. COMPATIBLE
            // ===========================

            return new TimetableCheckResult
            {
                Status = TimetableStatus.Compatible,

                Reason =
                    $"No overlapping sessions found across " +
                    $"{weeks.Count} synchronized week(s)."
            };
        }

        // ===========================
        // HYPERPLANNING GROUP MATCHING
        // ===========================

        private static bool IsCommonSession(
            ScheduledSession session,
            string blockName)
        {
            if (session.PedagogicalGroupId != null)
                return false;

            string label = session.HyperplanningGroupLabel?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(label))
                return true;

            if (label.Equals(blockName, StringComparison.OrdinalIgnoreCase))
                return true;

            return new[]
            {
                "all", "all groups", "tous", "tous les groupes",
                "commun", "general", "général"
            }.Any(value => label.Equals(value, StringComparison.OrdinalIgnoreCase));
        }

        private static int? GetGroupNumber(string? label)
        {
            if (string.IsNullOrWhiteSpace(label))
                return null;

            // Accepte 'G1', 'IODA B1 - G1' ; refuse 'G1 - A', 'A', 'B'.
            var match = System.Text.RegularExpressions.Regex.Match(
                label.Trim(),
                @"(?:^|[\s-])G\s*(\d+)$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);

            if (match.Success && int.TryParse(match.Groups[1].Value, out int number))
                return number;

            return null;
        }

        // ===========================
        // UNKNOWN RESULT
        // ===========================

        private static TimetableCheckResult Unknown(string reason)
        {
            return new TimetableCheckResult
            {
                Status = TimetableStatus.Unknown,
                Reason = reason
            };
        }
    }
}