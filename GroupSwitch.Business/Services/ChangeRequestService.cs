using GroupSwitch.Business.Interfaces;
using GroupSwitch.Business.Models;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    public class ChangeRequestService : IChangeRequestService
    {
        private readonly GroupSwitchDbContext _context;
        private readonly ITimetableService _timetableService;

        public ChangeRequestService(GroupSwitchDbContext context, ITimetableService timetableService)
        {
            _context = context;
            _timetableService = timetableService;
        }

        public async Task<List<ChangeRequest>> GetAllAsync()
        {
            return await _context.ChangeRequests.ToListAsync();
        }

        public async Task<ChangeRequest?> GetByIdAsync(int id)
        {
            return await _context.ChangeRequests.FirstOrDefaultAsync(r => r.Id == id);
        }

        public async Task<List<ChangeRequest>> GetByStudentAsync(int studentId)
        {
            return await _context.ChangeRequests
                .Where(r => r.Assignment.StudentId == studentId)
                .ToListAsync();
        }

        public async Task<List<ChangeRequest>> GetPendingAsync()
        {
            return await _context.ChangeRequests
                .Where(r => r.Status == ChangeRequestStatus.Pending)
                .ToListAsync();
        }

        public async Task<ChangeRequest> CreateAsync(int studentId, int assignmentId,
            int desiredGroupId, string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                throw new InvalidOperationException("Cannot create the request: please explain why you want to change groups.");
            }

            reason = reason.Trim();

            if (reason.Length > 1000)
            {
                throw new InvalidOperationException($"Cannot create the request: the reason contains {reason.Length} characters (maximum: 1000).");
            }

            var assignment = await _context.Assignments
                .FirstOrDefaultAsync(a => a.Id == assignmentId && a.StudentId == studentId);

            if (assignment == null)
            {
                throw new InvalidOperationException($"Cannot create the request: assignment {assignmentId} does not exist or does not belong to student {studentId}.");
            }

            var group = await _context.PedagogicalGroups
                .FirstOrDefaultAsync(g => g.Id == desiredGroupId);

            if (group == null || group.StudyBlockId != assignment.StudyBlockId)
            {
                throw new InvalidOperationException($"Cannot request group {desiredGroupId}: it does not exist or does not belong to study block {assignment.StudyBlockId}.");
            }

            if (assignment.GroupId == desiredGroupId)
            {
                throw new InvalidOperationException($"Cannot create the request: student {studentId} is already in group {desiredGroupId}.");
            }

            bool alreadyPending = await _context.ChangeRequests.AnyAsync(r =>
                r.AssignmentId == assignmentId && r.Status == ChangeRequestStatus.Pending);

            if (alreadyPending)
            {
                throw new InvalidOperationException($"Cannot create a new request: assignment {assignmentId} already has a pending change request.");
            }

            // Même si le groupe est complet, on enregistre la demande.
            var request = new ChangeRequest
            {
                AssignmentId = assignment.Id,
                StudyBlockId = assignment.StudyBlockId,
                CurrentGroupId = assignment.GroupId,
                DesiredGroupId = group.Id,
                Reason = reason,
                Status = ChangeRequestStatus.Pending
            };

            _context.ChangeRequests.Add(request);
            await _context.SaveChangesAsync();

            return request;
        }

        public async Task<bool> RejectAsync(int requestId)
        {
            var request = await _context.ChangeRequests.FirstOrDefaultAsync(r => r.Id == requestId);

            if (request == null)
            {
                return false;
            }

            if (request.Status != ChangeRequestStatus.Pending)
            {
                throw new InvalidOperationException($"Cannot reject request {requestId}: its status is already {request.Status}.");
            }

            request.Status = ChangeRequestStatus.Rejected;
            await _context.SaveChangesAsync();

            return true;
        }

        public async Task<TimetableCheckResult?> CheckTimetableAsync(int requestId)
        {
            var request = await _context.ChangeRequests
                .Include(r => r.Assignment)
                .FirstOrDefaultAsync(r => r.Id == requestId);

            if (request == null)
                return null;

            if (request.Status != ChangeRequestStatus.Pending)
                throw new InvalidOperationException("This request is no longer pending.");

            return await _timetableService.CheckChangeAsync(
                request.Assignment.StudentId, request.AssignmentId, request.DesiredGroupId);
        }

        // À appeler uniquement depuis une route réservée au coordinateur.
        public async Task<bool> AcceptAsync(
            int requestId, bool allowConflict = false, string? justification = null)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();

            var request = await _context.ChangeRequests
                .Include(r => r.Assignment)
                .FirstOrDefaultAsync(r => r.Id == requestId);

            if (request == null)
            {
                return false;
            }

            if (request.Status != ChangeRequestStatus.Pending)
            {
                throw new InvalidOperationException($"Cannot accept request {requestId}: its status is already {request.Status}.");
            }

            if (request.Assignment.GroupId != request.CurrentGroupId ||
                request.Assignment.StudyBlockId != request.StudyBlockId)
            {
                throw new InvalidOperationException($"Cannot accept request {requestId}: assignment {request.AssignmentId} no longer matches source group {request.CurrentGroupId} or study block {request.StudyBlockId}.");
            }

            var group = await _context.PedagogicalGroups
                .FirstOrDefaultAsync(g => g.Id == request.DesiredGroupId);

            if (group == null || group.StudyBlockId != request.StudyBlockId)
            {
                throw new InvalidOperationException($"Cannot accept request {requestId}: destination group {request.DesiredGroupId} was not found or does not belong to study block {request.StudyBlockId}.");
            }

            int count = await _context.Assignments.CountAsync(a => a.GroupId == group.Id);

            if (count >= group.Capacity)
            {
                throw new InvalidOperationException($"Cannot accept request {requestId} directly: group {group.Id} has {count} students for {group.Capacity} places. Find a two- or three-student exchange.");
            }

            var result = await _timetableService.CheckChangeAsync(
                request.Assignment.StudentId, request.AssignmentId, group.Id);

            if (result.Status == TimetableStatus.Unknown)
            {
                throw new InvalidOperationException(
                    $"Incomplete timetable for request {requestId}: {result.Reason}. " +
                    "Check the timetable data before making a decision.");
            }

            if (result.Status == TimetableStatus.Conflict)
            {
                if (!allowConflict)
                {
                    throw new InvalidOperationException(
                        $"Timetable conflict detected for request {requestId}: {result.Reason} " +
                        "The coordinator may accept it with allowConflict=true and a justification.");
                }

                if (string.IsNullOrWhiteSpace(justification))
                {
                    throw new InvalidOperationException(
                        "A justification is required to accept a request despite a timetable conflict.");
                }
            }

            request.Assignment.GroupId = group.Id;
            request.Status = ChangeRequestStatus.Accepted;

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return true;
        }
    }
}
