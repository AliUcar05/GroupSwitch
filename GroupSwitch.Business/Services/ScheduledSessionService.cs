using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    public class ScheduledSessionService : IScheduledSessionService
    {
        private readonly GroupSwitchDbContext _context;

        public ScheduledSessionService(GroupSwitchDbContext context)
        {
            _context = context;
        }

        public async Task<List<ScheduledSession>> GetAllAsync()
        {
            return await _context.ScheduledSessions.ToListAsync();
        }

        public async Task<ScheduledSession?> GetByIdAsync(int id)
        {
            return await _context.ScheduledSessions
                .FirstOrDefaultAsync(s => s.Id == id);
        }

        private async Task CheckSessionAsync(ScheduledSession session)
        {
            if (session.EndTime <= session.StartTime)
            {
                throw new InvalidOperationException(
                    "The end time must be after the start time.");
            }

            var activity = await _context.Activities
                .Include(a => a.StudyBlock)
                .FirstOrDefaultAsync(a => a.Id == session.ActivityId);

            if (activity == null)
                throw new InvalidOperationException($"Activity {session.ActivityId} was not found.");

            bool hasMainGroup = session.PedagogicalGroupId.HasValue;
            bool hasSubgroup = !string.IsNullOrWhiteSpace(session.HyperplanningGroupLabel);

            if (hasMainGroup == hasSubgroup)
            {
                throw new InvalidOperationException(
                    "A session must have either a pedagogical group, " +
                    "or a Hyperplanning A/B subgroup, but not both.");
            }

            if (hasMainGroup)
            {
                // La présence du groupe est déjà vérifiée ci-dessus.
                // Extraire explicitement l'identifiant évite l'avertissement CS8629.
                int groupId = session.PedagogicalGroupId
                    ?? throw new InvalidOperationException("The group ID is missing.");

                var group = await _context.PedagogicalGroups
                    .FirstOrDefaultAsync(g => g.Id == groupId);

                if (group == null || group.StudyBlockId != activity.StudyBlockId)
                {
                    throw new InvalidOperationException(
                        "The pedagogical group was not found or belongs to another study block.");
                }

                session.HyperplanningGroupLabel = null;
            }
            else
            {
                var label = session.HyperplanningGroupLabel!.Trim().ToUpperInvariant();
                if (activity.StudyBlock.Name != "IODA B1" ||
                    (label != "A" && label != "B"))
                {
                    throw new InvalidOperationException(
                        "Only IODA B1 subgroups A/B are allowed.");
                }

                session.HyperplanningGroupLabel = label;
                session.PedagogicalGroupId = null;
            }
        }

        public async Task<ScheduledSession> CreateAsync(ScheduledSession session)
        {
            await CheckSessionAsync(session);
            _context.ScheduledSessions.Add(session);
            await _context.SaveChangesAsync();
            return session;
        }

        public async Task<bool> UpdateAsync(int id, ScheduledSession session)
        {
            var current = await _context.ScheduledSessions
                .FirstOrDefaultAsync(s => s.Id == id);

            if (current == null)
                return false;

            if (current.SourceKey != null)
            {
                throw new InvalidOperationException(
                    "This session comes from Hyperplanning. Reimport the week to update it.");
            }

            await CheckSessionAsync(session);

            current.ActivityId = session.ActivityId;
            current.PedagogicalGroupId = session.PedagogicalGroupId;
            current.HyperplanningGroupLabel = session.HyperplanningGroupLabel;
            current.StartTime = session.StartTime;
            current.EndTime = session.EndTime;
            current.Room = session.Room;

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var current = await _context.ScheduledSessions
                .FirstOrDefaultAsync(s => s.Id == id);

            if (current == null)
                return false;

            if (current.SourceKey != null)
            {
                throw new InvalidOperationException(
                    "This session comes from Hyperplanning. Reimport the week instead of deleting it.");
            }

            _context.ScheduledSessions.Remove(current);
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
