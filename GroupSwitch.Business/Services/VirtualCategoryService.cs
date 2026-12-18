using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    public class VirtualCategoryService : IVirtualCategoryService
    {
        private readonly GroupSwitchDbContext _context;

        public VirtualCategoryService(GroupSwitchDbContext context)
        {
            _context = context;
        }

        public async Task<List<VirtualCategory>> GetAllAsync()
        {
            return await _context.VirtualCategories.ToListAsync();
        }

        public async Task<VirtualCategory?> GetByIdAsync(int id)
        {
            return await _context.VirtualCategories.FirstOrDefaultAsync(c => c.Id == id);
        }

        public async Task<VirtualCategory> CreateAsync(VirtualCategory category)
        {
            if (string.IsNullOrWhiteSpace(category.Name))
            {
                throw new InvalidOperationException("Cannot save the virtual category: a name is required.");
            }

            bool exists = await _context.VirtualCategories.AnyAsync(c => c.Name == category.Name);

            if (exists)
            {
                throw new InvalidOperationException($"Cannot save virtual category {category.Name}: a category with this name already exists.");
            }

            _context.VirtualCategories.Add(category);
            await _context.SaveChangesAsync();
            return category;
        }

        public async Task<bool> UpdateAsync(int id, VirtualCategory category)
        {
            var current = await _context.VirtualCategories.FirstOrDefaultAsync(c => c.Id == id);

            if (current == null)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(category.Name))
            {
                throw new InvalidOperationException("Cannot save the virtual category: a name is required.");
            }

            bool exists = await _context.VirtualCategories.AnyAsync(c =>
                c.Id != id && c.Name == category.Name);

            if (exists)
            {
                throw new InvalidOperationException($"Cannot save virtual category {category.Name}: a category with this name already exists.");
            }

            current.Name = category.Name;
            current.Description = category.Description;

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var category = await _context.VirtualCategories.FirstOrDefaultAsync(c => c.Id == id);

            if (category == null)
            {
                return false;
            }

            bool used = await _context.StudentVirtualCategories.AnyAsync(c => c.VirtualCategoryId == id);

            if (used)
            {
                throw new InvalidOperationException($"Cannot delete virtual category {id}: it is still assigned to students.");
            }

            _context.VirtualCategories.Remove(category);
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
