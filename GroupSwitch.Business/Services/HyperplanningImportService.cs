using System.Security.Cryptography;
using System.Text;
using GroupSwitch.Business.Hyperplanning;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    public class HyperplanningImportService : IHyperplanningImportService
    {
        private readonly GroupSwitchDbContext _context;
        private readonly HyperplanningParser _parser;
        private readonly HyperplanningOptions _options;

        public HyperplanningImportService(
            GroupSwitchDbContext context,
            HyperplanningParser parser,
            HyperplanningOptions options)
        {
            _context = context;
            _parser = parser;
            _options = options;
        }

        public async Task<int> ImportAsync(
            string promotion,
            int week,
            string json,
            bool confirmEmptyWeek = false,
            CancellationToken cancellationToken = default)
        {
            if (promotion is not ("IODA B1" or "IODA B2" or "IODA B3"))
                throw new InvalidOperationException($"Promotion '{promotion}' is not supported.");

            if (week is < 1 or > 55)
                throw new InvalidOperationException("Invalid Hyperplanning week number.");

            var block = await _context.StudyBlocks
                .SingleOrDefaultAsync(b => b.Name == promotion, cancellationToken);

            if (block == null)
                throw new InvalidOperationException($"Study block '{promotion}' was not found in the database.");

            var parsed = _parser.Parse(json, week, promotion);

            if (parsed.Count == 0 && !confirmEmptyWeek)
                throw new InvalidOperationException(
                    "No courses found: explicitly confirm that the week is empty.");

            var groups = await _context.PedagogicalGroups
                .Where(g => g.StudyBlockId == block.Id)
                .ToListAsync(cancellationToken);

            var byLabel = new Dictionary<string, PedagogicalGroup>(
                StringComparer.OrdinalIgnoreCase);

            string prefix = promotion + " - G";
            foreach (var group in groups)
            {
                if (!group.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"Nom de groupe inattendu : {group.Name}.");

                var label = group.Name[prefix.Length..].Trim().ToUpperInvariant();
                if (!int.TryParse(label, out var number) || number <= 0 ||
                    !byLabel.TryAdd(label, group))
                {
                    throw new InvalidOperationException(
                        $"Invalid main pedagogical group: '{group.Name}'.");
                }
            }

            if (byLabel.Count == 0)
                throw new InvalidOperationException($"No pedagogical groups found for {promotion}.");

            foreach (var label in parsed.Select(e => e.GroupLabel)
                         .OfType<string>()
                         .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (promotion == "IODA B1" && (label == "A" || label == "B"))
                    continue;

                if (!byLabel.ContainsKey(label))
                    throw new InvalidOperationException(
                        $"Group '{label}' has no matching pedagogical group in {promotion}.");
            }

            await using var transaction = await _context.Database
                .BeginTransactionAsync(cancellationToken);

            var existingActivities = await _context.Activities
                .Where(a => a.StudyBlockId == block.Id)
                .ToListAsync(cancellationToken);

            var activityByName = new Dictionary<string, Activity>(
                StringComparer.OrdinalIgnoreCase);

            foreach (var activity in existingActivities)
            {
                if (!activityByName.TryAdd(activity.Name.Trim(), activity))
                    throw new InvalidOperationException(
                        $"Duplicate activity in {promotion}: {activity.Name}.");
            }

            var now = DateTime.UtcNow;
            var imported = new List<ScheduledSession>();

            foreach (var evt in parsed)
            {
                string title = evt.Subject.Trim();
                if (title.Length is < 1 or > 100)
                    throw new InvalidOperationException($"Invalid course name: '{title}'.");

                if (evt.Rooms?.Length > 100 || evt.Teachers?.Length > 300 ||
                    evt.CancellationReason?.Length > 300)
                {
                    throw new InvalidOperationException(
                        $"Metadata is too long for course '{title}'.");
                }

                if (!activityByName.TryGetValue(title, out var activity))
                {
                    activity = new Activity { Name = title, StudyBlockId = block.Id };
                    activityByName.Add(title, activity);
                    _context.Activities.Add(activity);
                }

                // Les sous-groupes A/B ne sont pas des PedagogicalGroups.
                // Leur appartenance est renseignée dans StudentActivity.
                if (evt.GroupLabel is "A" or "B")
                {
                    imported.Add(CreateSession(evt, activity, now,
                        promotion, week, null, evt.GroupLabel));
                }
                else
                {
                    // Sans G:14 : cours commun, répliqué pour les groupes principaux.
                    var recipients = evt.GroupLabel is null
                        ? byLabel.Values.ToArray()
                        : new[] { byLabel[evt.GroupLabel] };

                    foreach (var group in recipients)
                    {
                        imported.Add(CreateSession(evt, activity, now,
                            promotion, week, group.Id, null));
                    }
                }
            }

            if (imported.Select(s => s.SourceKey).Distinct().Count() != imported.Count)
                throw new InvalidOperationException(
                    "Duplicate Hyperplanning session IDs in the response.");

            // Filtre sur l'ACTIVITÉ : indispensable, car les sous-groupes A/B
            // ont PedagogicalGroupId = null.
            var oldSessions = await _context.ScheduledSessions
                .Where(s => s.AcademicYear == _options.AcademicYear &&
                            s.HyperplanningWeek == week &&
                            s.SourceKey != null &&
                            s.Activity.StudyBlockId == block.Id)
                .ToListAsync(cancellationToken);

            var oldByKey = oldSessions.ToDictionary(s => s.SourceKey!);
            var currentKeys = imported.Select(s => s.SourceKey!).ToHashSet();

            foreach (var session in imported)
            {
                if (oldByKey.TryGetValue(session.SourceKey!, out var old))
                {
                    old.Activity = session.Activity;
                    old.PedagogicalGroupId = session.PedagogicalGroupId;
                    old.HyperplanningGroupLabel = session.HyperplanningGroupLabel;
                    old.StartTime = session.StartTime;
                    old.EndTime = session.EndTime;
                    old.Room = session.Room;
                    old.Teacher = session.Teacher;
                    old.IsCancelled = session.IsCancelled;
                    old.CancellationReason = session.CancellationReason;
                    old.ImportedAtUtc = now;
                }
                else
                {
                    _context.ScheduledSessions.Add(session);
                }
            }

            // Les lignes manuelles (SourceKey null) sont conservées.
            _context.ScheduledSessions.RemoveRange(
                oldSessions.Where(s => !currentKeys.Contains(s.SourceKey!)));

            var sync = await _context.HyperplanningSyncs.SingleOrDefaultAsync(s =>
                s.AcademicYear == _options.AcademicYear &&
                s.Promotion == promotion && s.Week == week, cancellationToken);

            if (sync == null)
            {
                sync = new HyperplanningSync
                {
                    AcademicYear = _options.AcademicYear,
                    Promotion = promotion,
                    Week = week
                };
                _context.HyperplanningSyncs.Add(sync);
            }

            sync.ImportedAtUtc = now;
            sync.EventCount = parsed.Count;

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return imported.Count;
        }

        private ScheduledSession CreateSession(
            ParsedHyperplanningEvent evt,
            Activity activity,
            DateTime now,
            string promotion,
            int week,
            int? groupId,
            string? subgroup)
        {
            // Garde les clés des groupes numériques de l'ancienne version pour
            // mettre à jour les séances déjà importées, sans doublon.
            string target = groupId.HasValue
                ? groupId.Value.ToString()
                : $"AB:{subgroup}";

            var key = MakeKey(_options.AcademicYear, promotion, week,
                evt.ExternalId, target, evt.IsCancelled);

            return new ScheduledSession
            {
                Activity = activity,
                PedagogicalGroupId = groupId,
                HyperplanningGroupLabel = subgroup,
                StartTime = evt.Start,
                EndTime = evt.End,
                Room = evt.Rooms,
                Teacher = evt.Teachers,
                SourceKey = key,
                AcademicYear = _options.AcademicYear,
                HyperplanningWeek = week,
                ExternalId = evt.ExternalId,
                IsCancelled = evt.IsCancelled,
                CancellationReason = evt.CancellationReason,
                ImportedAtUtc = now
            };
        }

        private static string MakeKey(
            string year, string promotion, int week,
            string externalId, string target, bool cancelled)
        {
            var raw = $"{year}|{promotion}|{week}|{externalId}|{target}|{cancelled}";
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
        }
    }
}
