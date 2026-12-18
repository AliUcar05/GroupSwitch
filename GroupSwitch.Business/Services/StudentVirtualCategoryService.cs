using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    public class StudentVirtualCategoryService : IStudentVirtualCategoryService
    {
        private readonly GroupSwitchDbContext _context;

        public StudentVirtualCategoryService(GroupSwitchDbContext context)
        {
            _context = context;
        }

        public async Task<List<StudentVirtualCategory>> GetAllAsync()
        {
            return await _context.StudentVirtualCategories.ToListAsync();
        }

        public async Task<List<StudentVirtualCategory>> GetByStudentAsync(int studentId)
        {
            return await _context.StudentVirtualCategories
                .Where(c => c.StudentId == studentId)
                .ToListAsync();
        }

        public async Task<StudentVirtualCategory> CreateAsync(int studentId, int categoryId)
        {
            bool studentExists = await _context.Students.AnyAsync(s => s.Id == studentId);
            bool categoryExists = await _context.VirtualCategories.AnyAsync(c => c.Id == categoryId);

            if (!studentExists || !categoryExists)
            {
                throw new InvalidOperationException($"Cannot assign the category: student {studentId} or category {categoryId} was not found.");
            }

            bool alreadyExists = await _context.StudentVirtualCategories.AnyAsync(c =>
                c.StudentId == studentId && c.VirtualCategoryId == categoryId);

            if (alreadyExists)
            {
                throw new InvalidOperationException($"Cannot assign category {categoryId}: student {studentId} already has it.");
            }

            var studentCategory = new StudentVirtualCategory
            {
                StudentId = studentId,
                VirtualCategoryId = categoryId
            };

            _context.StudentVirtualCategories.Add(studentCategory);
            await _context.SaveChangesAsync();
            return studentCategory;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var studentCategory = await _context.StudentVirtualCategories
                .FirstOrDefaultAsync(c => c.Id == id);

            if (studentCategory == null)
            {
                return false;
            }

            _context.StudentVirtualCategories.Remove(studentCategory);
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
