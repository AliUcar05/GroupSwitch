using GroupSwitch.Business.Interfaces;
using GroupSwitch.Business.Models;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    public class AssignmentService : IAssignmentService
    {
        private readonly GroupSwitchDbContext _context;
        private readonly ITimetableService _timetableService;

        public AssignmentService(GroupSwitchDbContext context, ITimetableService timetableService)
        {
            _context = context;
            _timetableService = timetableService;
        }

        public async Task<List<Assignment>> GetAllAsync()
        {
            return await _context.Assignments.ToListAsync();
        }

        public async Task<Assignment?> GetByIdAsync(int id)
        {
            return await _context.Assignments.FirstOrDefaultAsync(a => a.Id == id);
        }

        public async Task<Assignment> CreateAsync(Assignment assignment)
        {
            // Transaction : deux créations en même temps ne doivent pas dépasser la capacité.
            using var transaction = await _context.Database.BeginTransactionAsync();

            var student = await _context.Students.FirstOrDefaultAsync(s => s.Id == assignment.StudentId);
            var group = await _context.PedagogicalGroups.FirstOrDefaultAsync(g => g.Id == assignment.GroupId);

            if (student == null || group == null)
            {
                throw new InvalidOperationException($"Cannot create the assignment: student {assignment.StudentId} or group {assignment.GroupId} was not found. Check the IDs.");
            }

            // Le bloc vient du groupe, pas des données envoyées par le frontend.
            assignment.StudyBlockId = group.StudyBlockId;

            bool exists = await _context.Assignments.AnyAsync(a =>
                a.StudentId == assignment.StudentId && a.StudyBlockId == group.StudyBlockId);

            if (exists)
            {
                throw new InvalidOperationException($"Cannot assign student {assignment.StudentId}: the student already has an assignment in study block {group.StudyBlockId}.");
            }

            int count = await _context.Assignments.CountAsync(a => a.GroupId == group.Id);

            if (count >= group.Capacity)
            {
                throw new InvalidOperationException($"Cannot assign the student to group {group.Id}: {count} students for {group.Capacity} places.");
            }

            _context.Assignments.Add(assignment);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            return assignment;
        }

        public async Task<bool> UpdateAsync(int id, Assignment assignment)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();

            var current = await _context.Assignments.FirstOrDefaultAsync(a => a.Id == id);

            if (current == null)
            {
                return false;
            }

            if (current.StudentId != assignment.StudentId)
            {
                throw new InvalidOperationException($"Cannot update assignment {id}: it belongs to student {current.StudentId}, not student {assignment.StudentId}.");
            }

            var group = await _context.PedagogicalGroups.FirstOrDefaultAsync(g => g.Id == assignment.GroupId);

            if (group == null || group.StudyBlockId != current.StudyBlockId)
            {
                throw new InvalidOperationException($"Cannot update assignment {id}: group {assignment.GroupId} was not found or does not belong to study block {current.StudyBlockId}.");
            }

            if (current.GroupId == group.Id)
            {
                return true;
            }

            bool hasRequest = await _context.ChangeRequests.AnyAsync(r =>
                r.AssignmentId == id && r.Status == ChangeRequestStatus.Pending);

            if (hasRequest)
            {
                throw new InvalidOperationException($"Cannot update assignment {id}: a change request is still pending. The coordinator must process it first.");
            }

            int count = await _context.Assignments.CountAsync(a => a.GroupId == group.Id);

            if (count >= group.Capacity)
            {
                throw new InvalidOperationException($"Cannot join group {group.Id}: {count} students for {group.Capacity} places. Find an exchange or choose another group.");
            }

            // Même pour un changement manuel, on vérifie les horaires.
            var result = await _timetableService.CheckChangeAsync(current.StudentId, id, group.Id);

            if (result.Status != TimetableStatus.Compatible)
            {
                throw new InvalidOperationException($"Cannot move assignment {id} to group {group.Id}: timetable check ({result.Status}). {result.Reason}");
            }

            current.GroupId = group.Id;
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            return true;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var assignment = await _context.Assignments.FirstOrDefaultAsync(a => a.Id == id);

            if (assignment == null)
            {
                return false;
            }

            bool hasHistory = await _context.ChangeRequests.AnyAsync(r => r.AssignmentId == id);

            if (hasHistory)
            {
                throw new InvalidOperationException($"Cannot delete assignment {id}: its change request history must be preserved.");
            }

            _context.Assignments.Remove(assignment);
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
