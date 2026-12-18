using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    public class ActivityService : IActivityService
    {
        private readonly GroupSwitchDbContext _context;

        public ActivityService(GroupSwitchDbContext context)
        {
            _context = context;
        }

        public async Task<List<Activity>> GetAllAsync()
        {
            return await _context.Activities.ToListAsync();
        }

        public async Task<Activity?> GetByIdAsync(int id)
        {
            return await _context.Activities.FirstOrDefaultAsync(a => a.Id == id);
        }

        public async Task<Activity> CreateAsync(Activity activity)
        {
            if (string.IsNullOrWhiteSpace(activity.Name))
            {
                throw new InvalidOperationException("Please enter an activity name before saving.");
            }

            bool blockExists = await _context.StudyBlocks.AnyAsync(b => b.Id == activity.StudyBlockId);

            if (!blockExists)
            {
                throw new InvalidOperationException($"Cannot create the activity: study block {activity.StudyBlockId} does not exist.");
            }

            _context.Activities.Add(activity);
            await _context.SaveChangesAsync();
            return activity;
        }

        public async Task<bool> UpdateAsync(int id, Activity activity)
        {
            var current = await _context.Activities.FirstOrDefaultAsync(a => a.Id == id);

            if (current == null)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(activity.Name))
            {
                throw new InvalidOperationException("Please enter an activity name before saving.");
            }

            if (current.StudyBlockId != activity.StudyBlockId)
            {
                throw new InvalidOperationException($"Cannot move activity {id} from study block {current.StudyBlockId} to {activity.StudyBlockId}. An activity’s study block cannot be changed.");
            }

            current.Name = activity.Name;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var activity = await _context.Activities.FirstOrDefaultAsync(a => a.Id == id);

            if (activity == null)
            {
                return false;
            }

            bool usedByStudents = await _context.StudentActivities.AnyAsync(a => a.ActivityId == id);
            bool hasSessions = await _context.ScheduledSessions.AnyAsync(s => s.ActivityId == id);

            if (usedByStudents || hasSessions)
            {
                throw new InvalidOperationException($"Cannot delete activity {id}: it is still linked to students or scheduled sessions. Remove these links first.");
            }

            _context.Activities.Remove(activity);
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
