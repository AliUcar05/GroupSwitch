using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    public class StudentActivityService : IStudentActivityService
    {
        private readonly GroupSwitchDbContext _context;

        public StudentActivityService(GroupSwitchDbContext context)
        {
            _context = context;
        }

        // GET - Toutes les inscriptions
        public async Task<List<StudentActivity>> GetAllAsync()
        {
            return await _context.StudentActivities
                .AsNoTracking()
                .ToListAsync();
        }

        // GET - Inscriptions d'un étudiant
        public async Task<List<StudentActivity>> GetByStudentAsync(int studentId)
        {
            return await _context.StudentActivities
                .AsNoTracking()
                .Where(a => a.StudentId == studentId)
                .ToListAsync();
        }

        // POST - Inscrire un étudiant à un cours
        public async Task<StudentActivity> CreateAsync(int studentId, int activityId)
        {
            // Vérifier que l'étudiant existe
            bool studentExists = await _context.Students
                .AnyAsync(s => s.Id == studentId);

            if (!studentExists)
            {
                throw new InvalidOperationException(
                    $"Student {studentId} was not found.");
            }

            // Vérifier que l'activité existe
            bool activityExists = await _context.Activities
                .AnyAsync(a => a.Id == activityId);

            if (!activityExists)
            {
                throw new InvalidOperationException(
                    $"Activity {activityId} was not found.");
            }

            // Vérifier si l'étudiant suit déjà cette activité
            bool exists = await _context.StudentActivities
                .AnyAsync(a =>
                    a.StudentId == studentId &&
                    a.ActivityId == activityId);

            if (exists)
            {
                throw new InvalidOperationException(
                    $"Student {studentId} is already enrolled in activity {activityId}.");
            }

            // Créer l'inscription
            var item = new StudentActivity
            {
                StudentId = studentId,
                ActivityId = activityId
            };

            _context.StudentActivities.Add(item);

            await _context.SaveChangesAsync();

            return item;
        }

        // DELETE - Supprimer une inscription
        public async Task<bool> DeleteAsync(int id)
        {
            var item = await _context.StudentActivities
                .FirstOrDefaultAsync(a => a.Id == id);

            if (item == null)
            {
                return false;
            }

            _context.StudentActivities.Remove(item);

            await _context.SaveChangesAsync();

            return true;
        }
    }
}