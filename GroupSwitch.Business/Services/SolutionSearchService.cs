using GroupSwitch.Business.Hyperplanning;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Business.Models;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text.Json;

namespace GroupSwitch.Business.Services
{
    // Ce service propose des solutions. Il ne modifie JAMAIS les affectations.
    public class SolutionSearchService : ISolutionSearchService
    {
        private readonly GroupSwitchDbContext _context;
        private readonly IAiAnalysisService _aiService;
        private readonly ITimetableService _timetableService;
        private readonly IExchangeService _exchangeService;
        private readonly HyperplanningOptions _options;

        public SolutionSearchService(
            GroupSwitchDbContext context,
            IAiAnalysisService aiService,
            ITimetableService timetableService,
            IExchangeService exchangeService,
            HyperplanningOptions options)
        {
            _context = context;
            _aiService = aiService;
            _timetableService = timetableService;
            _exchangeService = exchangeService;
            _options = options;
        }

        public async Task<SolutionSearchResult> FindSolutionsAsync(int changeRequestId)
        {
            var request = await _context.ChangeRequests
                .AsNoTracking()
                .Include(r => r.Assignment)
                .FirstOrDefaultAsync(r => r.Id == changeRequestId);

            if (request == null)
                throw new KeyNotFoundException("Change request not found.");

            if (request.Status != ChangeRequestStatus.Pending ||
                request.Assignment.GroupId != request.CurrentGroupId ||
                request.Assignment.StudyBlockId != request.StudyBlockId)
                throw new InvalidOperationException("The change request is no longer pending or valid.");

            var result = new SolutionSearchResult { ChangeRequestId = request.Id };

            // Si Groq est indisponible, la recherche métier fonctionne sans IA.
            try
            {
                result.Analysis = await _aiService.AnalyzeAsync(request.Reason);
                result.AiAvailable = true;
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException
                or TaskCanceledException or InvalidOperationException or ArgumentException)
            {
                result.AiWarning = "AI analysis unavailable; only the existing business rules were evaluated.";
            }

            var parsedPreferences = new List<ParsedTimePreference>();
            var analysisWarnings = new List<string>();
            foreach (var pref in result.Analysis?.TimePreferences ?? new List<AiTimePreference>())
            {
                if (TryParseTimePreference(pref, out var parsed))
                    parsedPreferences.Add(parsed!);
                else
                    analysisWarnings.Add("One AI scheduling preference has an invalid format; manual review required.");
            }

            // Groq peut mentionner "programmation" ou "mathématiques" sans
            // préciser un nom exact. On ne recherche PAS ces textes dans la DB.
            // TimetableService utilise déjà toutes les matières réellement
            // inscrites dans StudentActivities, y compris les autres blocs.
            // Les noms extraits par Groq restent uniquement informatifs
            // pour le coordinateur.

            var groups = await _context.PedagogicalGroups
                .AsNoTracking()
                .Where(g => g.StudyBlockId == request.StudyBlockId && g.Id != request.CurrentGroupId)
                .OrderBy(g => g.Name)
                .ToListAsync();

            var groupIds = groups.Select(g => g.Id).ToArray();
            var counts = await _context.Assignments
                .AsNoTracking()
                .Where(a => groupIds.Contains(a.GroupId))
                .GroupBy(a => a.GroupId)
                .Select(g => new { GroupId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.GroupId, x => x.Count);

            foreach (var group in groups)
            {
                var count = counts.GetValueOrDefault(group.Id);
                var item = new GroupSolution
                {
                    GroupId = group.Id,
                    GroupName = group.Name,
                    RequestedGroup = group.Id == request.DesiredGroupId,
                    Capacity = group.Capacity,
                    StudentsCount = count,
                    HasSpace = count < group.Capacity,
                    Warnings = new List<string>(analysisWarnings)
                };

                if (!item.RequestedGroup)
                    item.Warnings.Add("This is an alternative group; the current change request cannot be accepted for this group without a new or updated request.");

                if (result.Analysis?.HardConstraints.Count > 0)
                    item.Warnings.Add("The coordinator must review the mandatory constraints extracted from the student's reason.");

                if (!item.HasSpace)
                {
                    item.Warnings.Add("Group is full; a direct change is impossible.");
                    item.TimetableStatus = TimetableStatus.Unknown;
                    item.TimetableReason = "Timetable not checked because the group is full.";
                    result.Groups.Add(item);
                    continue;
                }

                var timetable = await _timetableService.CheckChangeAsync(
                    request.Assignment.StudentId, request.AssignmentId, group.Id);
                item.TimetableStatus = timetable.Status;
                item.TimetableReason = timetable.Reason;

                bool hardTimeViolation = false;
                bool mandatoryPreferenceUnverified = false;

                if (timetable.Status == TimetableStatus.Compatible && parsedPreferences.Count > 0)
                {
                    var (sessions, warning) = await GetStudentSessionsForGroupAsync(
                        request.Assignment.StudentId, request.StudyBlockId, group.Id);

                    if (warning != null)
                    {
                        item.Warnings.Add(warning);
                        mandatoryPreferenceUnverified = parsedPreferences.Any(p => p.Mandatory);
                    }
                    else
                    {
                        foreach (var pref in parsedPreferences)
                        {
                            int violations = CountViolations(sessions!, pref);
                            if (violations == 0) continue;

                            if (pref.Mandatory)
                            {
                                hardTimeViolation = true;
                                item.Warnings.Add($"Mandatory time restriction violated: {pref.Day} {pref.Start}-{pref.End}.");
                            }
                            else
                            {
                                item.SoftPreferenceViolations += violations;
                            }
                        }
                    }
                }

                if (timetable.Status != TimetableStatus.Compatible)
                {
                    item.Warnings.Add("Timetable conflict or incomplete data: do not treat this proposal as validated.");
                    if (parsedPreferences.Count > 0)
                        item.Warnings.Add("Time preferences could not be evaluated because the timetable is not fully verified.");
                }

                item.TechnicallyPossible = item.HasSpace &&
                    timetable.Status == TimetableStatus.Compatible &&
                    !hardTimeViolation && !mandatoryPreferenceUnverified &&
                    analysisWarnings.Count == 0;

                item.NeedsCoordinatorReview = result.Analysis == null ||
                    result.Analysis.HardConstraints.Count > 0 ||
                    item.Warnings.Count > 0 || item.SoftPreferenceViolations > 0;

                result.Groups.Add(item);
            }

            // Ne proposer que les cycles EXISTANTS identifiés par ExchangeService.
            var cycles = await _exchangeService.FindCyclesAsync(request.StudyBlockId);
            var uniqueCycles = new HashSet<string>();
            foreach (var cycle in cycles.Where(c => c.RequestIds.Contains(request.Id)))
            {
                var ids = cycle.RequestIds.Distinct().OrderBy(x => x).ToList();
                if (ids.Count != cycle.RequestIds.Count || ids.Count is < 2 or > 3)
                    continue;
                if (!uniqueCycles.Add(string.Join(",", ids))) continue;

                var cycleItem = new ExchangeSolution { RequestIds = ids };
                var participants = await _context.ChangeRequests.AsNoTracking()
                    .Include(r => r.Assignment)
                    .Where(r => ids.Contains(r.Id)).ToListAsync();

                bool allCompatible = participants.Count == ids.Count;
                if (!allCompatible)
                    cycleItem.Warnings.Add("Some exchange requests could not be found.");

                foreach (var participant in participants)
                {
                    var check = await _timetableService.CheckChangeAsync(
                        participant.Assignment.StudentId,
                        participant.AssignmentId, participant.DesiredGroupId);

                    if (check.Status != TimetableStatus.Compatible)
                    {
                        allCompatible = false;
                        cycleItem.Warnings.Add($"Request {participant.Id}: {check.Reason}");
                    }
                }

                if (parsedPreferences.Count > 0)
                    cycleItem.Warnings.Add("Time preferences still require review for this exchange; none of the students' assignments have been changed.");

                cycleItem.TimetablesCompatible = allCompatible;
                result.Exchanges.Add(cycleItem);
            }

            result.Groups = result.Groups
                .OrderByDescending(g => g.RequestedGroup)
                .ThenByDescending(g => g.TechnicallyPossible)
                .ThenBy(g => g.SoftPreferenceViolations)
                .ThenBy(g => g.GroupName)
                .ToList();

            return result;
        }

        // Reconstruire les cours pertinents de l'étudiant selon ses affectations.
        // Si les données ne sont pas assez fiables, retourner un avertissement.
        private async Task<(List<ScheduledSession>? Sessions, string? Warning)>
            GetStudentSessionsForGroupAsync(int studentId, int blockId, int proposedGroupId)
        {
            var enrollments = await _context.StudentActivities.AsNoTracking()
                .Include(sa => sa.Activity)
                .Where(sa => sa.StudentId == studentId).ToListAsync();
            if (enrollments.Count == 0)
                return (null, "No registered activities to evaluate time preferences.");

            var assignments = await _context.Assignments.AsNoTracking()
                .Where(a => a.StudentId == studentId).ToListAsync();
            var groupByBlock = assignments.ToDictionary(a => a.StudyBlockId, a => a.GroupId);
            groupByBlock[blockId] = proposedGroupId;

            var timezone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");
            var today = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, timezone).Date;
            var from = !_options.IncludePastSessions && today > _options.FromDate.Date
                ? today
                : _options.FromDate.Date;
            var until = _options.UntilExclusive.Date;
            if (from >= until)
                return (null, "Timetable verification period has already ended.");

            var activityIds = enrollments.Select(a => a.ActivityId).Distinct().ToArray();
            var rows = await _context.ScheduledSessions.AsNoTracking()
                .Where(s => activityIds.Contains(s.ActivityId) &&
                    s.StartTime < until && s.EndTime > from &&
                    (s.SourceKey == null || s.AcademicYear == _options.AcademicYear))
                .ToListAsync();

            // Comme dans TimetableService : cours communs + cours du groupe proposé.
            // StudentActivity n'a volontairement PAS de HyperplanningGroupLabel.
            var groupIds = groupByBlock.Values.Distinct().ToArray();
            var groups = await _context.PedagogicalGroups.AsNoTracking()
                .Where(g => groupIds.Contains(g.Id))
                .ToDictionaryAsync(g => g.Id);

            var blockIds = enrollments.Select(e => e.Activity.StudyBlockId)
                .Distinct().ToArray();
            var blocks = await _context.StudyBlocks.AsNoTracking()
                .Where(b => blockIds.Contains(b.Id))
                .ToDictionaryAsync(b => b.Id);

            var selected = new List<ScheduledSession>();
            foreach (var enrollment in enrollments)
            {
                int enrollmentBlockId = enrollment.Activity.StudyBlockId;
                if (!groupByBlock.TryGetValue(enrollmentBlockId, out int groupId) ||
                    !groups.TryGetValue(groupId, out var group) ||
                    group.StudyBlockId != enrollmentBlockId ||
                    !blocks.TryGetValue(enrollmentBlockId, out var block))
                {
                    return (null, $"Missing valid group assignment for '{enrollment.Activity.Name}'.");
                }

                var activityRows = rows.Where(r => r.ActivityId == enrollment.ActivityId).ToList();
                if (activityRows.Count == 0)
                    return (null, $"Missing timetable for '{enrollment.Activity.Name}'.");

                int? groupNumber = GetGroupNumber(group.Name);

                var commonRows = activityRows
                    .Where(r => IsCommonSession(r, block.Name))
                    .ToList();

                var mainRows = activityRows
                    .Where(r =>
                        (r.PedagogicalGroupId == groupId &&
                         (string.IsNullOrWhiteSpace(r.HyperplanningGroupLabel) ||
                          (groupNumber.HasValue &&
                           GetGroupNumber(r.HyperplanningGroupLabel) == groupNumber))) ||
                        (r.PedagogicalGroupId == null &&
                         !IsCommonSession(r, block.Name) &&
                         groupNumber.HasValue &&
                         GetGroupNumber(r.HyperplanningGroupLabel) == groupNumber))
                    .ToList();

                // Un sous-groupe A/B non identifié ne doit pas être deviné.
                bool unresolvedSubgroup = activityRows.Any(r =>
                    !IsCommonSession(r, block.Name) &&
                    !string.IsNullOrWhiteSpace(r.HyperplanningGroupLabel) &&
                    GetGroupNumber(r.HyperplanningGroupLabel) == null);

                if (unresolvedSubgroup)
                    return (null, $"Unresolved Hyperplanning subgroup for '{enrollment.Activity.Name}'.");

                if (commonRows.Count == 0 && mainRows.Count == 0)
                    return (null, $"No schedule for '{enrollment.Activity.Name}' in {group.Name}.");

                selected.AddRange(commonRows);
                selected.AddRange(mainRows);
            }

            var cancelled = selected.Where(s => s.IsCancelled).ToList();
            var active = selected.Where(s => !s.IsCancelled && !cancelled.Any(c =>
                    c.ActivityId == s.ActivityId &&
                    c.PedagogicalGroupId == s.PedagogicalGroupId &&
                    c.HyperplanningGroupLabel == s.HyperplanningGroupLabel &&
                    c.StartTime == s.StartTime && c.EndTime == s.EndTime))
                .DistinctBy(s => new { s.ActivityId, s.StartTime, s.EndTime })
                .ToList();

            return (active, null);
        }

        private static bool IsCommonSession(ScheduledSession session, string blockName)
        {
            if (session.PedagogicalGroupId != null)
                return false;

            string label = session.HyperplanningGroupLabel?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(label) ||
                label.Equals(blockName, StringComparison.OrdinalIgnoreCase))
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

            var match = System.Text.RegularExpressions.Regex.Match(
                label.Trim(),
                @"(?:^|[\s-])G\s*(\d+)$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);

            if (match.Success && int.TryParse(match.Groups[1].Value, out int number))
                return number;

            return null;
        }

        private static int CountViolations(List<ScheduledSession> sessions, ParsedTimePreference pref)
        {
            int count = 0;
            foreach (var session in sessions)
            {
                if (pref.Day != "Any" && !string.Equals(
                        session.StartTime.DayOfWeek.ToString(), pref.Day, StringComparison.OrdinalIgnoreCase))
                    continue;

                var start = session.StartTime.TimeOfDay;
                var end = session.EndTime.TimeOfDay;
                bool intersects = start < pref.End && end > pref.Start;
                bool entirelyInside = start >= pref.Start && end <= pref.End;

                if (pref.Kind == "avoid" && intersects) count++;
                if (pref.Kind == "prefer" && !entirelyInside) count++;
            }
            return count;
        }

        private static bool TryParseTimePreference(AiTimePreference source, out ParsedTimePreference? result)
        {
            result = null;
            if (source == null || source.Kind is not ("avoid" or "prefer")) return false;
            if (source.Mandatory && source.Kind != "avoid") return false;
            if (source.Day != "Any" && !Enum.TryParse<DayOfWeek>(source.Day, true, out _))
                return false;

            if (!TimeSpan.TryParseExact(source.StartTime, @"hh\:mm", CultureInfo.InvariantCulture, out var start) ||
                !TimeSpan.TryParseExact(source.EndTime, @"hh\:mm", CultureInfo.InvariantCulture, out var end) ||
                start >= end || end > TimeSpan.FromHours(24))
                return false;

            result = new ParsedTimePreference(source.Kind, source.Day, start, end, source.Mandatory);
            return true;
        }

        private sealed record ParsedTimePreference(
            string Kind, string Day, TimeSpan Start, TimeSpan End, bool Mandatory);
    }
}
