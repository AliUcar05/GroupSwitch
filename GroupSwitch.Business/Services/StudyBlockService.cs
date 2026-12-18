using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    public class StudyBlockService : IStudyBlockService
    {
        private readonly GroupSwitchDbContext _context;

        public StudyBlockService(GroupSwitchDbContext context)
        {
            _context = context;
        }

        public async Task<List<StudyBlock>> GetAllAsync()
        {
            return await _context.StudyBlocks.ToListAsync();
        }

        public async Task<StudyBlock?> GetByIdAsync(int id)
        {
            return await _context.StudyBlocks.FirstOrDefaultAsync(b => b.Id == id);
        }

        public async Task<StudyBlock> CreateAsync(StudyBlock block)
        {
            if (string.IsNullOrWhiteSpace(block.Name))
            {
                throw new InvalidOperationException("Cannot save the study block: please provide a name, such as Block 1.");
            }

            bool exists = await _context.StudyBlocks.AnyAsync(b => b.Name == block.Name);

            if (exists)
            {
                throw new InvalidOperationException($"Cannot save study block {block.Name}: a block with this name already exists.");
            }

            _context.StudyBlocks.Add(block);
            await _context.SaveChangesAsync();
            return block;
        }

        public async Task<bool> UpdateAsync(int id, StudyBlock block)
        {
            var current = await _context.StudyBlocks.FirstOrDefaultAsync(b => b.Id == id);

            if (current == null)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(block.Name))
            {
                throw new InvalidOperationException("Cannot save the study block: please provide a name, such as Block 1.");
            }

            bool exists = await _context.StudyBlocks.AnyAsync(b => b.Id != id && b.Name == block.Name);

            if (exists)
            {
                throw new InvalidOperationException($"Cannot save study block {block.Name}: a block with this name already exists.");
            }

            current.Name = block.Name;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var block = await _context.StudyBlocks.FirstOrDefaultAsync(b => b.Id == id);

            if (block == null)
            {
                return false;
            }

            bool hasGroups = await _context.PedagogicalGroups.AnyAsync(g => g.StudyBlockId == id);
            bool hasAssignments = await _context.Assignments.AnyAsync(a => a.StudyBlockId == id);
            bool hasActivities = await _context.Activities.AnyAsync(a => a.StudyBlockId == id);

            if (hasGroups || hasAssignments || hasActivities)
            {
                throw new InvalidOperationException($"Cannot delete study block {id}: it still contains groups, assignments, or activities. Remove these dependencies first.");
            }

            _context.StudyBlocks.Remove(block);
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
