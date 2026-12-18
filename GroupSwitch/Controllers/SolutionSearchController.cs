using GroupSwitch.Business.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroupSwitch.Api.Controllers
{
    [Route("api/solutions")]
    [ApiController]
    [Authorize(Roles = "Coordinator")]
    public class SolutionSearchController : ControllerBase
    {
        private readonly ISolutionSearchService _service;

        public SolutionSearchController(ISolutionSearchService service)
        {
            _service = service;
        }

        [HttpPost("change-request/{requestId:int}")]
        public async Task<IActionResult> FindSolutions(int requestId)
        {
            if (requestId <= 0)
                return BadRequest(new { message = "Invalid change request ID." });

            try
            {
                var result = await _service.FindSolutionsAsync(requestId);
                return Ok(result);
            }
            catch (KeyNotFoundException)
            {
                return NotFound(new { message = "Change request not found." });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }
    }
}
