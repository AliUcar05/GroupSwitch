using GroupSwitch.Api.DTOs;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroupSwitch.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Coordinator")]
    public class StudentVirtualCategoryController : ControllerBase
    {
        private readonly IStudentVirtualCategoryService _service;

        public StudentVirtualCategoryController(IStudentVirtualCategoryService service)
        {
            _service = service;
        }

        [HttpGet]
        [ProducesResponseType(typeof(List<StudentVirtualCategoryDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAll()
        {
            var items = await _service.GetAllAsync();
            var result = items.Select(item => ToResponse(item)).ToList();
            return Ok(result);
        }

        [HttpGet("student/{studentId}")]
        [ProducesResponseType(typeof(List<StudentVirtualCategoryDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetByStudent(int studentId)
        {
            var items = await _service.GetByStudentAsync(studentId);
            var result = items.Select(item => ToResponse(item)).ToList();
            return Ok(result);
        }

        [HttpPost]
        [ProducesResponseType(typeof(StudentVirtualCategoryDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Create([FromBody] StudentVirtualCategoryDto request)
        {
            try
            {
                var created = await _service.CreateAsync(request.StudentId, request.VirtualCategoryId);
                return StatusCode(StatusCodes.Status201Created, ToResponse(created));
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpDelete("{id}")]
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

        private static StudentVirtualCategoryDto ToResponse(StudentVirtualCategory item)
        {
            return new StudentVirtualCategoryDto
            {
                Id = item.Id,
                StudentId = item.StudentId,
                VirtualCategoryId = item.VirtualCategoryId
            };
        }
    }
}
