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
    public class PedagogicalGroupController : ControllerBase
    {
        private readonly IPedagogicalGroupService _service;

        public PedagogicalGroupController(IPedagogicalGroupService service)
        {
            _service = service;
        }

        [HttpGet]
        [ProducesResponseType(typeof(List<PedagogicalGroupDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAll()
        {
            var items = await _service.GetAllAsync();
            var result = items.Select(item => ToResponse(item)).ToList();
            return Ok(result);
        }

        [HttpGet("{id}")]
        [ProducesResponseType(typeof(PedagogicalGroupDto), StatusCodes.Status200OK)]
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

        [Authorize(Roles = "Coordinator")]
        [HttpPost]
        [ProducesResponseType(typeof(PedagogicalGroupDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Create([FromBody] PedagogicalGroupDto request)
        {
            var item = new PedagogicalGroup
            {
                Name = request.Name,
                Capacity = request.Capacity,
                StudyBlockId = request.StudyBlockId
            };

            try
            {
                var created = await _service.CreateAsync(item);
                return CreatedAtAction(nameof(GetById), new { id = created.Id }, ToResponse(created));
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [Authorize(Roles = "Coordinator")]
        [HttpPut("{id}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Update(int id, [FromBody] PedagogicalGroupDto request)
        {
            var item = new PedagogicalGroup
            {
                Name = request.Name,
                Capacity = request.Capacity,
                StudyBlockId = request.StudyBlockId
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

        [Authorize(Roles = "Coordinator")]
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

        private static PedagogicalGroupDto ToResponse(PedagogicalGroup item)
        {
            return new PedagogicalGroupDto
            {
                Id = item.Id,
                Name = item.Name,
                Capacity = item.Capacity,
                StudyBlockId = item.StudyBlockId
            };
        }
    }
}
