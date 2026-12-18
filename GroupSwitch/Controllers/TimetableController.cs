using GroupSwitch.Business.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroupSwitch.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class TimetableController : ControllerBase
    {
        private readonly ITimetableService _service;

        public TimetableController(ITimetableService service)
        {
            _service = service;
        }



        [Authorize(Roles = "Coordinator")]
        [HttpGet("check")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> Check(
            [FromQuery] int studentId,
            [FromQuery] int assignmentId,
            [FromQuery] int desiredGroupId)
        {
            var result = await _service.CheckChangeAsync(
                studentId, assignmentId, desiredGroupId);

            return Ok(new
            {
                Status = result.Status.ToString(),
                Reason = result.Reason
            });
        }
    }
}
