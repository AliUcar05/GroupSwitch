using GroupSwitch.Api.DTOs;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroupSwitch.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class StudentActivityController : ControllerBase
    {
        private readonly IStudentActivityService _service;

        public StudentActivityController(IStudentActivityService service)
        {
            _service = service;
        }

        // GET - Toutes les inscriptions (coordinateur)
        [HttpGet]
        [Authorize(Roles = "Coordinator")]
        public async Task<IActionResult> GetAll()
        {
            var items = await _service.GetAllAsync();

            return Ok(items.Select(ToResponse).ToList());
        }

        // GET - Cours inscrits d'un étudiant
        [HttpGet("student/{studentId}")]
        [Authorize(Roles = "Coordinator,Student")]
        public async Task<IActionResult> GetByStudent(int studentId)
        {
            if (User.IsInRole("Student") && GetConnectedStudentId() != studentId)
            {
                return Forbid();
            }

            var items = await _service.GetByStudentAsync(studentId);

            return Ok(items.Select(ToResponse).ToList());
        }

        // POST - Inscrire un étudiant à un cours
        [HttpPost]
        [Authorize(Roles = "Coordinator,Student")]
        public async Task<IActionResult> Create([FromBody] StudentActivityDto request)
        {
            // Un étudiant peut inscrire uniquement ses propres cours
            if (User.IsInRole("Student") && GetConnectedStudentId() != request.StudentId)
            {
                return Forbid();
            }

            try
            {
                var created = await _service.CreateAsync(
                    request.StudentId,
                    request.ActivityId
                );

                return StatusCode(
                    StatusCodes.Status201Created,
                    ToResponse(created)
                );
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        // DELETE - Supprimer une inscription
        [HttpDelete("{id}")]
        [Authorize(Roles = "Coordinator,Student")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                // Vérifier que l'inscription appartient à l'étudiant connecté
                if (User.IsInRole("Student"))
                {
                    int? studentId = GetConnectedStudentId();

                    if (studentId == null)
                    {
                        return Forbid();
                    }

                    var items = await _service.GetByStudentAsync(studentId.Value);

                    if (!items.Any(a => a.Id == id))
                    {
                        return NotFound();
                    }
                }

                bool deleted = await _service.DeleteAsync(id);

                return deleted ? NoContent() : NotFound();
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        // Récupérer l'identifiant de l'étudiant depuis le JWT
        private int? GetConnectedStudentId()
        {
            var studentIdClaim = User.FindFirst("studentId")?.Value;

            if (int.TryParse(studentIdClaim, out int studentId))
            {
                return studentId;
            }

            return null;
        }

        // Conversion vers DTO
        private static StudentActivityDto ToResponse(StudentActivity item)
        {
            return new StudentActivityDto
            {
                Id = item.Id,
                StudentId = item.StudentId,
                ActivityId = item.ActivityId
            };
        }
    }
}