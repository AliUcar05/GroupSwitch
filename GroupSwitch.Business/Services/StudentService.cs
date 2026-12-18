using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    public class StudentService : IStudentService
    {
        private readonly GroupSwitchDbContext _context;

        public StudentService(GroupSwitchDbContext context)
        {
            _context = context;
        }

        public async Task<List<Student>> GetAllAsync()
        {
            return await _context.Students.ToListAsync();
        }

        public async Task<Student?> GetByIdAsync(int id)
        {
            return await _context.Students.FirstOrDefaultAsync(s => s.Id == id);
        }

        public async Task<Student> CreateAsync(Student student)
        {
            if (string.IsNullOrWhiteSpace(student.StudentNumber) ||
                string.IsNullOrWhiteSpace(student.FirstName) ||
                string.IsNullOrWhiteSpace(student.LastName) ||
                string.IsNullOrWhiteSpace(student.Email))
            {
                throw new InvalidOperationException("Cannot save the student: student number, first name, last name, and email address are required.");
            }

            bool exists = await _context.Students
                .AnyAsync(s => s.StudentNumber == student.StudentNumber);

            if (exists)
            {
                throw new InvalidOperationException($"Cannot save the student: student number {student.StudentNumber} is already assigned to another student.");
            }

            bool emailExists = await _context.Students
                .AnyAsync(s => s.Email == student.Email);

            if (emailExists)
            {
                throw new InvalidOperationException($"Cannot save the student: email address {student.Email} is already used by another student.");
            }

            _context.Students.Add(student);
            await _context.SaveChangesAsync();

            return student;
        }

        public async Task<bool> UpdateAsync(int id, Student student)
        {
            var current = await _context.Students.FirstOrDefaultAsync(s => s.Id == id);

            if (current == null)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(student.StudentNumber) ||
                string.IsNullOrWhiteSpace(student.FirstName) ||
                string.IsNullOrWhiteSpace(student.LastName) ||
                string.IsNullOrWhiteSpace(student.Email))
            {
                throw new InvalidOperationException("Cannot save the student: student number, first name, last name, and email address are required.");
            }

            bool exists = await _context.Students
                .AnyAsync(s => s.Id != id && s.StudentNumber == student.StudentNumber);

            if (exists)
            {
                throw new InvalidOperationException($"Cannot save the student: student number {student.StudentNumber} is already assigned to another student.");
            }

            bool emailExists = await _context.Students
                .AnyAsync(s => s.Id != id && s.Email == student.Email);

            if (emailExists)
            {
                throw new InvalidOperationException($"Cannot update the student: email address {student.Email} is already used by another student.");
            }

            current.StudentNumber = student.StudentNumber;
            current.FirstName = student.FirstName;
            current.LastName = student.LastName;
            current.Email = student.Email;

            await _context.SaveChangesAsync();

            return true;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var student = await _context.Students.FirstOrDefaultAsync(s => s.Id == id);

            if (student == null)
            {
                return false;
            }

            bool hasAssignments = await _context.Assignments.AnyAsync(a => a.StudentId == id);
            bool hasActivities = await _context.StudentActivities.AnyAsync(a => a.StudentId == id);
            bool hasCategories = await _context.StudentVirtualCategories.AnyAsync(a => a.StudentId == id);

            if (hasAssignments || hasActivities || hasCategories)
            {
                throw new InvalidOperationException($"Cannot delete student {id}: the student still has assignments, activity enrollments, or virtual categories.");
            }

            _context.Students.Remove(student);
            await _context.SaveChangesAsync();

            return true;
        }
    }
}