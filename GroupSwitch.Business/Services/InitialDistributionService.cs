using GroupSwitch.Business.Interfaces;
using GroupSwitch.Business.Models;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GroupSwitch.Business.Services
{
    public class InitialDistributionService : IInitialDistributionService
    {
        private readonly GroupSwitchDbContext _context;

        public InitialDistributionService(GroupSwitchDbContext context)
        {
            _context = context;
        }

        public async Task<InitialDistributionPreview> PreviewAsync(int studyBlockId, int seed)
        {
            // 1. Récupérer le bloc et ses groupes.
            var block = await _context.StudyBlocks
                .AsNoTracking()
                .FirstOrDefaultAsync(b => b.Id == studyBlockId);

            if (block == null)
                throw new InvalidOperationException("Study block not found.");

            var groups = await _context.PedagogicalGroups
                .AsNoTracking()
                .Where(g => g.StudyBlockId == studyBlockId)
                .OrderBy(g => g.Id)
                .ToListAsync();

            if (groups.Count == 0)
                throw new InvalidOperationException("No groups found for this study block.");

            // 2. Récupérer les étudiants qui suivent une matière de ce bloc.
            var eligibleStudentIds = await _context.StudentActivities
                .AsNoTracking()
                .Where(sa => sa.Activity.StudyBlockId == studyBlockId)
                .Select(sa => sa.StudentId)
                .Distinct()
                .ToListAsync();

            // 3. Exclure ceux qui possèdent déjà une affectation dans ce bloc.
            var assignments = await _context.Assignments
                .AsNoTracking()
                .Where(a => a.StudyBlockId == studyBlockId)
                .ToListAsync();

            var assignedStudentIds = assignments
                .Select(a => a.StudentId)
                .ToHashSet();

            var studentIdsToAssign = eligibleStudentIds
                .Where(id => !assignedStudentIds.Contains(id))
                .ToList();

            var students = await _context.Students
                .AsNoTracking()
                .Where(s => studentIdsToAssign.Contains(s.Id))
                .OrderBy(s => s.Id)
                .ToListAsync();

            // 4. Charger les catégories virtuelles des étudiants concernés.
            var participantIds = eligibleStudentIds
                .Concat(assignments.Select(a => a.StudentId))
                .Distinct()
                .ToList();

            var categoryLinks = await _context.StudentVirtualCategories
                .AsNoTracking()
                .Where(sc => participantIds.Contains(sc.StudentId))
                .Select(sc => new
                {
                    sc.StudentId,
                    sc.VirtualCategoryId
                })
                .ToListAsync();

            var categoriesByStudent = categoryLinks
                .GroupBy(sc => sc.StudentId)
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(sc => sc.VirtualCategoryId)
                                  .Distinct()
                                  .ToList());

            // 5. Calculer les effectifs actuels des groupes.
            var beforeLoads = groups.ToDictionary(
                g => g.Id,
                g => assignments.Count(a => a.GroupId == g.Id));

            var currentLoads = new Dictionary<int, int>(beforeLoads);

            // 6. Compter les catégories des étudiants déjà affectés.
            var categoryLoads = groups.ToDictionary(
                g => g.Id,
                g => new Dictionary<int, int>());

            foreach (var assignment in assignments)
            {
                if (!categoryLoads.ContainsKey(assignment.GroupId))
                    continue;

                if (!categoriesByStudent.TryGetValue(assignment.StudentId, out var categories))
                    continue;

                foreach (var categoryId in categories)
                {
                    var counts = categoryLoads[assignment.GroupId];
                    counts[categoryId] = counts.GetValueOrDefault(categoryId) + 1;
                }
            }

            // 7. Vérifier qu'il y a suffisamment de places.
            if (groups.Any(g => beforeLoads[g.Id] > g.Capacity))
                throw new InvalidOperationException("A group already exceeds its capacity.");

            int availablePlaces = groups.Sum(g => g.Capacity - currentLoads[g.Id]);

            if (students.Count > availablePlaces)
                throw new InvalidOperationException("Not enough places to assign all students.");

            // 8. Fixer un effectif cible équilibré pour chaque groupe.
            var targetLoads = new Dictionary<int, int>(beforeLoads);

            for (int i = 0; i < students.Count; i++)
            {
                var targetGroup = groups
                    .Where(g => targetLoads[g.Id] < g.Capacity)
                    .OrderBy(g => targetLoads[g.Id])
                    .ThenBy(g => g.Id)
                    .First();

                targetLoads[targetGroup.Id]++;
            }

            // 9. Mélanger les étudiants avec un résultat reproductible.
            var random = new Random(seed);

            for (int i = students.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (students[i], students[j]) = (students[j], students[i]);
            }

            // Les étudiants avec le plus de catégories passent en premier.
            var orderedStudents = students
                .OrderByDescending(s => categoriesByStudent.TryGetValue(s.Id, out var categories)
                    ? categories.Count
                    : 0)
                .ToList();

            // 10. Préparer la prévisualisation.
            var preview = new InitialDistributionPreview
            {
                StudyBlockId = block.Id,
                StudyBlockName = block.Name,
                Seed = seed,
                EligibleStudents = eligibleStudentIds.Count,
                AlreadyAssigned = eligibleStudentIds.Count(id => assignedStudentIds.Contains(id)),
                ToAssign = students.Count
            };

            // 11. Placer les étudiants sans toucher à la base.
            foreach (var student in orderedStudents)
            {
                var categories = categoriesByStudent.GetValueOrDefault(student.Id)
                    ?? new List<int>();

                var availableGroups = groups
                    .Where(g => currentLoads[g.Id] < targetLoads[g.Id])
                    .ToList();

                var selectedGroup = availableGroups
                    .OrderBy(g => categories.Sum(categoryId =>
                        categoryLoads[g.Id].GetValueOrDefault(categoryId)))
                    .ThenBy(g => currentLoads[g.Id])
                    .ThenBy(g => g.Id)
                    .First();

                preview.Placements.Add(new InitialDistributionPlacement
                {
                    StudentId = student.Id,
                    StudentName = $"{student.FirstName} {student.LastName}",
                    GroupId = selectedGroup.Id,
                    GroupName = selectedGroup.Name
                });

                currentLoads[selectedGroup.Id]++;

                foreach (var categoryId in categories)
                {
                    var counts = categoryLoads[selectedGroup.Id];
                    counts[categoryId] = counts.GetValueOrDefault(categoryId) + 1;
                }
            }

            // 12. Renvoyer les effectifs avant / après.
            preview.Groups = groups
                .Select(g => new InitialDistributionGroupLoad
                {
                    GroupId = g.Id,
                    GroupName = g.Name,
                    Capacity = g.Capacity,
                    Before = beforeLoads[g.Id],
                    After = currentLoads[g.Id]
                })
                .ToList();

            // 13. Calculer une empreinte stable de la proposition.
            var planData = new
            {
                StudyBlockId = preview.StudyBlockId,
                Seed = preview.Seed,
                EligibleStudents = eligibleStudentIds.OrderBy(id => id).ToList(),
                ExistingAssignments = assignments
                    .OrderBy(a => a.Id)
                    .Select(a => new { a.Id, a.StudentId, a.GroupId, a.StudyBlockId })
                    .ToList(),
                Categories = categoryLinks
                    .OrderBy(c => c.StudentId)
                    .ThenBy(c => c.VirtualCategoryId)
                    .Select(c => new { c.StudentId, c.VirtualCategoryId })
                    .ToList(),
                Groups = preview.Groups.OrderBy(g => g.GroupId).ToList(),
                Placements = preview.Placements.OrderBy(p => p.StudentId).ToList()
            };

            string json = JsonSerializer.Serialize(planData);
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            byte[] hash = SHA256.HashData(bytes);
            preview.PlanHash = Convert.ToHexString(hash);

            return preview;
        }

        public async Task<int> ApplyAsync(int studyBlockId, int seed, string expectedPlanHash)
        {
            // 1. Une confirmation doit contenir l'empreinte de la prévisualisation.
            if (string.IsNullOrWhiteSpace(expectedPlanHash))
                throw new InvalidOperationException("PlanHash is required.");

            // 2. Recalculer et enregistrer dans une transaction.
            await using var transaction = await _context.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

            var preview = await PreviewAsync(studyBlockId, seed);

            // 3. Refuser si la proposition a changé depuis la prévisualisation.
            if (!string.Equals(preview.PlanHash, expectedPlanHash,
                StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "The distribution has changed. Please generate a new preview.");
            }

            if (preview.Placements.Count == 0)
            {
                await transaction.CommitAsync();
                return 0;
            }

            // 4. Créer les nouvelles affectations.
            foreach (var placement in preview.Placements)
            {
                var assignment = new Assignment
                {
                    StudentId = placement.StudentId,
                    GroupId = placement.GroupId,
                    StudyBlockId = studyBlockId
                };

                _context.Assignments.Add(assignment);
            }

            // 5. Tout enregistrer ou tout annuler en cas d'erreur.
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return preview.Placements.Count;
        }
    }
}
