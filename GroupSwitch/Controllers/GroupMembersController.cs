using GroupSwitch.Api.DTOs;
using GroupSwitch.Data.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Api.Controllers
{
    [ApiController]
    [Route("api/PedagogicalGroup")]
    [Authorize]
    public class GroupMembersController : ControllerBase
    {
        private readonly GroupSwitchDbContext _context;

        public GroupMembersController(GroupSwitchDbContext context)
        {
            _context = context;
        }

        // Effectifs uniquement : accessible aux étudiants, sans données nominatives.
        // Une seule requête SQL, y compris pour les groupes vides.
        [HttpGet("counts")]
        [Authorize(Roles = "Coordinator,Student")]
        public async Task<IActionResult> GetCounts()
        {
            var counts = await _context.PedagogicalGroups
                .AsNoTracking()
                .Select(g => new GroupCountDto(
                    g.Id,
                    g.Assignments.Count))
                .ToListAsync();

            return Ok(counts);
        }

        // Seul le coordinateur peut consulter les listes nominatives.
        [HttpGet("{id:int}/students")]
        [Authorize(Roles = "Coordinator")]
        public async Task<IActionResult> GetStudents(int id)
        {
            bool exists = await _context.PedagogicalGroups
                .AnyAsync(g => g.Id == id);

            if (!exists)
                return NotFound();

            var students = await _context.Assignments
                .AsNoTracking()
                .Where(a => a.GroupId == id)
                .Join(
                    _context.Students.AsNoTracking(),
                    assignment => assignment.StudentId,
                    student => student.Id,
                    (assignment, student) => new
                    {
                        student.FirstName,
                        student.LastName
                    })
                .OrderBy(s => s.LastName)
                .ThenBy(s => s.FirstName)
                .ToListAsync();

            return Ok(students);
        }
    }
}
