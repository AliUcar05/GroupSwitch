using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    public class PedagogicalGroupService : IPedagogicalGroupService
    {
        private readonly GroupSwitchDbContext _context;

        public PedagogicalGroupService(GroupSwitchDbContext context)
        {
            _context = context;
        }

        public async Task<List<PedagogicalGroup>> GetAllAsync()
        {
            return await _context.PedagogicalGroups.ToListAsync();
        }

        public async Task<PedagogicalGroup?> GetByIdAsync(int id)
        {
            return await _context.PedagogicalGroups.FirstOrDefaultAsync(g => g.Id == id);
        }

        public async Task<PedagogicalGroup> CreateAsync(PedagogicalGroup group)
        {
            if (string.IsNullOrWhiteSpace(group.Name) || group.Capacity <= 0)
            {
                throw new InvalidOperationException($"Cannot save the group: provide a name and a capacity greater than zero (received: {group.Capacity}).");
            }

            bool blockExists = await _context.StudyBlocks.AnyAsync(b => b.Id == group.StudyBlockId);

            if (!blockExists)
            {
                throw new InvalidOperationException($"Cannot create the group: study block {group.StudyBlockId} does not exist.");
            }

            bool groupExists = await _context.PedagogicalGroups.AnyAsync(g =>
                g.StudyBlockId == group.StudyBlockId && g.Name == group.Name);

            if (groupExists)
            {
                throw new InvalidOperationException($"Cannot save group {group.Name}: this name is already used in study block {group.StudyBlockId}.");
            }

            _context.PedagogicalGroups.Add(group);
            await _context.SaveChangesAsync();
            return group;
        }

        public async Task<bool> UpdateAsync(int id, PedagogicalGroup group)
        {
            var current = await _context.PedagogicalGroups.FirstOrDefaultAsync(g => g.Id == id);

            if (current == null)
            {
                return false;
            }

            // StudyBlockId fait partie de la relation avec les affectations.
            if (current.StudyBlockId != group.StudyBlockId)
            {
                throw new InvalidOperationException($"Cannot update group {id}: it belongs to study block {current.StudyBlockId} and cannot be moved to study block {group.StudyBlockId}.");
            }

            if (string.IsNullOrWhiteSpace(group.Name) || group.Capacity <= 0)
            {
                throw new InvalidOperationException($"Cannot save the group: provide a name and a capacity greater than zero (received: {group.Capacity}).");
            }

            bool exists = await _context.PedagogicalGroups.AnyAsync(g =>
                g.Id != id && g.StudyBlockId == current.StudyBlockId && g.Name == group.Name);

            if (exists)
            {
                throw new InvalidOperationException($"Cannot rename group {id} to {group.Name}: this name is already used in study block {current.StudyBlockId}.");
            }

            int studentsCount = await _context.Assignments.CountAsync(a => a.GroupId == id);

            if (group.Capacity < studentsCount)
            {
                throw new InvalidOperationException($"Cannot set group {id} capacity to {group.Capacity}: {studentsCount} students are already assigned.");
            }

            current.Name = group.Name;
            current.Capacity = group.Capacity;

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var group = await _context.PedagogicalGroups.FirstOrDefaultAsync(g => g.Id == id);

            if (group == null)
            {
                return false;
            }

            bool hasAssignments = await _context.Assignments.AnyAsync(a => a.GroupId == id);
            bool hasRequests = await _context.ChangeRequests.AnyAsync(r =>
                r.CurrentGroupId == id || r.DesiredGroupId == id);
            bool hasSessions = await _context.ScheduledSessions.AnyAsync(s => s.PedagogicalGroupId == id);

            if (hasAssignments || hasRequests || hasSessions)
            {
                throw new InvalidOperationException($"Cannot delete group {id}: it is still linked to assignments, change requests, or scheduled sessions.");
            }

            _context.PedagogicalGroups.Remove(group);
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
