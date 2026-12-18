using GroupSwitch.Api.DTOs;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class AssignmentController : ControllerBase
    {
        private readonly IAssignmentService _service;
        private readonly GroupSwitchDbContext _context;

        public AssignmentController(
            IAssignmentService service,
            GroupSwitchDbContext context)
        {
            _service = service;
            _context = context;
        }

        [HttpGet]
        [Authorize(Roles = "Coordinator")]
        [ProducesResponseType(typeof(List<AssignmentDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAll()
        {
            var items = await _service.GetAllAsync();
            var result = items.Select(item => ToResponse(item)).ToList();

            return Ok(result);
        }

        // Récupérer uniquement les affectations de l'étudiant connecté
        [HttpGet("mine")]
        [Authorize(Roles = "Student")]
        [ProducesResponseType(typeof(List<AssignmentDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetMine()
        {
            var claim = User.FindFirst("studentId")?.Value;

            if (!int.TryParse(claim, out int studentId))
            {
                return Forbid();
            }

            var assignments = await _context.Assignments
                .Where(a => a.StudentId == studentId)
                .ToListAsync();

            return Ok(assignments.Select(a => ToResponse(a)).ToList());
        }

        [HttpGet("{id}")]
        [Authorize(Roles = "Coordinator")]
        [ProducesResponseType(typeof(AssignmentDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetById(int id)
        {
            var item = await _service.GetByIdAsync(id);

            if (item == null)
            {
                return NotFound();
            }

            return Ok(ToResponse(item));
        }

        [HttpPost]
        [Authorize(Roles = "Coordinator")]
        [ProducesResponseType(typeof(AssignmentDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Create([FromBody] AssignmentDto request)
        {
            var item = new Assignment
            {
                StudentId = request.StudentId,
                GroupId = request.GroupId
            };

            try
            {
                var created = await _service.CreateAsync(item);

                return CreatedAtAction(
                    nameof(GetById),
                    new { id = created.Id },
                    ToResponse(created));
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpPut("{id}")]
        [Authorize(Roles = "Coordinator")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Update(int id, [FromBody] AssignmentDto request)
        {
            var item = new Assignment
            {
                StudentId = request.StudentId,
                GroupId = request.GroupId
            };

            try
            {
                bool updated = await _service.UpdateAsync(id, item);

                if (!updated)
                {
                    return NotFound();
                }

                return NoContent();
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "Coordinator")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                bool deleted = await _service.DeleteAsync(id);

                if (!deleted)
                {
                    return NotFound();
                }

                return NoContent();
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        private static AssignmentDto ToResponse(Assignment item)
        {
            return new AssignmentDto
            {
                Id = item.Id,
                StudentId = item.StudentId,
                GroupId = item.GroupId,
                StudyBlockId = item.StudyBlockId
            };
        }
    }
}