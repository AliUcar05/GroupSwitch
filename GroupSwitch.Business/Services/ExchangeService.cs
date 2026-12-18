using GroupSwitch.Business.Interfaces;
using GroupSwitch.Business.Models;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    public class ExchangeService : IExchangeService
    {
        private readonly GroupSwitchDbContext _context;
        private readonly ITimetableService _timetableService;

        public ExchangeService(GroupSwitchDbContext context, ITimetableService timetableService)
        {
            _context = context;
            _timetableService = timetableService;
        }

        public async Task<List<ExchangeProposal>> FindCyclesAsync(int studyBlockId)
        {
            // Les demandes sont les flèches entre les groupes.
            var requests = await _context.ChangeRequests
                .Include(r => r.Assignment)
                .Where(r => r.StudyBlockId == studyBlockId &&
                            r.Status == ChangeRequestStatus.Pending &&
                            r.Assignment.GroupId == r.CurrentGroupId)
                .ToListAsync();

            var proposals = new List<ExchangeProposal>();

            foreach (var first in requests)
            {
                foreach (var second in requests)
                {
                    if (first.Id == second.Id ||
                        first.Assignment.StudentId == second.Assignment.StudentId ||
                        first.CurrentGroupId == second.CurrentGroupId)
                    {
                        continue;
                    }

                    if (first.DesiredGroupId != second.CurrentGroupId)
                    {
                        continue;
                    }

                    // Échange entre 2 étudiants : G1 -> G2 -> G1
                    if (second.DesiredGroupId == first.CurrentGroupId && first.Id < second.Id)
                    {
                        var proposal = new ExchangeProposal();
                        proposal.StudyBlockId = studyBlockId;
                        proposal.RequestIds.Add(first.Id);
                        proposal.RequestIds.Add(second.Id);
                        proposals.Add(proposal);
                    }

                    // Échange entre 3 étudiants : G1 -> G2 -> G3 -> G1
                    foreach (var third in requests)
                    {
                        if (third.Id == first.Id || third.Id == second.Id ||
                            third.Assignment.StudentId == first.Assignment.StudentId ||
                            third.Assignment.StudentId == second.Assignment.StudentId ||
                            third.CurrentGroupId == first.CurrentGroupId ||
                            third.CurrentGroupId == second.CurrentGroupId)
                        {
                            continue;
                        }

                        if (second.DesiredGroupId == third.CurrentGroupId &&
                            third.DesiredGroupId == first.CurrentGroupId &&
                            first.Id < second.Id && first.Id < third.Id)
                        {
                            var proposal = new ExchangeProposal();
                            proposal.StudyBlockId = studyBlockId;
                            proposal.RequestIds.Add(first.Id);
                            proposal.RequestIds.Add(second.Id);
                            proposal.RequestIds.Add(third.Id);
                            proposals.Add(proposal);
                        }
                    }
                }
            }

            return proposals;
        }

        // Seul le coordinateur pourra appeler cette méthode depuis l'API.
        public async Task ApplyCycleAsync(IReadOnlyCollection<int> requestIds,
            bool allowConflict = false, string? justification = null)
        {
            if (requestIds == null || requestIds.Count < 2 || requestIds.Count > 3)
            {
                throw new InvalidOperationException($"Cannot apply the exchange: select exactly 2 or 3 requests (received: {requestIds?.Count ?? 0}).");
            }

            var ids = requestIds.ToList();

            // Vérifier que la même demande n'a pas été sélectionnée deux fois.
            for (int i = 0; i < ids.Count; i++)
            {
                for (int j = i + 1; j < ids.Count; j++)
                {
                    if (ids[i] == ids[j])
                    {
                        throw new InvalidOperationException($"Cannot apply the exchange: request {ids[i]} was selected more than once.");
                    }
                }
            }

            // La transaction garantit que tous les changements réussissent ensemble.
            using var transaction = await _context.Database.BeginTransactionAsync();

            var requests = await _context.ChangeRequests
                .Include(r => r.Assignment)
                .Where(r => ids.Contains(r.Id))
                .ToListAsync();

            if (requests.Count != ids.Count)
            {
                throw new InvalidOperationException($"Cannot apply the exchange: {ids.Count} requests were selected, but only {requests.Count} were found. Refresh the list.");
            }

            int studyBlockId = requests[0].StudyBlockId;

            foreach (var request in requests)
            {
                if (request.Status != ChangeRequestStatus.Pending ||
                    request.StudyBlockId != studyBlockId ||
                    request.Assignment.StudyBlockId != studyBlockId ||
                    request.Assignment.GroupId != request.CurrentGroupId)
                {
                    throw new InvalidOperationException($"Cannot apply the exchange: request {request.Id} is no longer valid (status: {request.Status}, study block: {request.StudyBlockId}, current group: {request.Assignment.GroupId}, source group: {request.CurrentGroupId}). Refresh the requests.");
                }
            }

            // Vérifier que les étudiants et groupes de départ sont différents.
            for (int i = 0; i < requests.Count; i++)
            {
                for (int j = i + 1; j < requests.Count; j++)
                {
                    if (requests[i].Assignment.StudentId == requests[j].Assignment.StudentId ||
                        requests[i].AssignmentId == requests[j].AssignmentId ||
                        requests[i].CurrentGroupId == requests[j].CurrentGroupId)
                    {
                        throw new InvalidOperationException($"Cannot apply the exchange: requests {requests[i].Id} and {requests[j].Id} involve the same student, assignment, or source group.");
                    }
                }
            }

            // Chaque étudiant doit vouloir la place libérée par un autre.
            foreach (var request in requests)
            {
                int matches = 0;

                foreach (var other in requests)
                {
                    if (request.DesiredGroupId == other.CurrentGroupId)
                    {
                        matches++;
                    }
                }

                if (matches != 1 || request.CurrentGroupId == request.DesiredGroupId)
                {
                    throw new InvalidOperationException($"Cannot apply the exchange: request {request.Id} (group {request.CurrentGroupId} to {request.DesiredGroupId}) has no matching place freed by another request.");
                }
            }

            // Vérifier les capacités existantes et la cohérence des groupes.
            foreach (var request in requests)
            {
                var group = await _context.PedagogicalGroups
                    .FirstOrDefaultAsync(g => g.Id == request.CurrentGroupId);

                if (group == null || group.StudyBlockId != studyBlockId)
                {
                    throw new InvalidOperationException($"Cannot apply the exchange: source group {request.CurrentGroupId} was not found or does not belong to study block {studyBlockId}.");
                }

                int count = await _context.Assignments.CountAsync(a => a.GroupId == group.Id);

                if (count > group.Capacity)
                {
                    throw new InvalidOperationException($"Cannot apply the exchange: group {group.Name} (ID {group.Id}) already has {count} students for {group.Capacity} places.");
                }
            }

            // Vérifier les horaires des 2 ou 3 étudiants.
            var conflicts = new List<string>();
            foreach (var request in requests)
            {
                var result = await _timetableService.CheckChangeAsync(
                    request.Assignment.StudentId, request.AssignmentId, request.DesiredGroupId);

                if (result.Status == TimetableStatus.Unknown)
                {
                    throw new InvalidOperationException(
                        $"Incomplete timetable for student {request.Assignment.StudentId}: " +
                        result.Reason);
                }

                if (result.Status == TimetableStatus.Conflict)
                {
                    conflicts.Add(
                        $"Student {request.Assignment.StudentId}, request {request.Id}: {result.Reason}");
                }
            }

            if (conflicts.Count > 0)
            {
                if (!allowConflict)
                {
                    throw new InvalidOperationException(
                        "Conflit(s) horaire(s) : " + string.Join(" | ", conflicts) +
                        " The coordinator may accept it with allowConflict=true and a justification.");
                }

                if (string.IsNullOrWhiteSpace(justification))
                {
                    throw new InvalidOperationException(
                        "A justification is required to apply an exchange despite a timetable conflict.");
                }
            }

            // Tous les contrôles sont passés : appliquer les changements.
            foreach (var request in requests)
            {
                request.Assignment.GroupId = request.DesiredGroupId;
                request.Status = ChangeRequestStatus.Accepted;
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

        }
    }
}
