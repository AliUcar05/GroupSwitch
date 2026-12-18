using GroupSwitch.Business.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroupSwitch.Api.Controllers
{
    [ApiController]
    [Route("api/distribution")]
    [Authorize(Roles = "Coordinator")]
    public class InitialDistributionController : ControllerBase
    {
        private readonly IInitialDistributionService _service;

        public InitialDistributionController(IInitialDistributionService service)
        {
            _service = service;
        }

        // 1. PRÉVISUALISER LA RÉPARTITION
        [HttpPost("preview")]
        public async Task<IActionResult> Preview(
            [FromBody] DistributionPreviewRequest request)
        {
            if (request.StudyBlockId <= 0)
            {
                return BadRequest(new
                {
                    message = "Invalid study block ID."
                });
            }

            try
            {
                var result = await _service.PreviewAsync(
                    request.StudyBlockId,
                    request.Seed);

                return Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new
                {
                    message = ex.Message
                });
            }
        }

        // 2. ENREGISTRER LA RÉPARTITION
        [HttpPost("apply")]
        public async Task<IActionResult> Apply(
            [FromBody] DistributionApplyRequest request)
        {
            if (request.StudyBlockId <= 0 ||
                string.IsNullOrWhiteSpace(request.ExpectedPlanHash))
            {
                return BadRequest(new
                {
                    message = "Invalid distribution request."
                });
            }

            try
            {
                int assignedCount = await _service.ApplyAsync(
                    request.StudyBlockId,
                    request.Seed,
                    request.ExpectedPlanHash);

                return Ok(new
                {
                    message = "Initial distribution completed.",
                    assignedCount
                });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new
                {
                    message = ex.Message
                });
            }
        }
    }

    // 3. MODÈLE POUR LA PRÉVISUALISATION
    public class DistributionPreviewRequest
    {
        public int StudyBlockId { get; set; }

        public int Seed { get; set; }
    }

    // 4. MODÈLE POUR L'ENREGISTREMENT
    public class DistributionApplyRequest
    {
        public int StudyBlockId { get; set; }

        public int Seed { get; set; }

        public string ExpectedPlanHash { get; set; } = string.Empty;
    }
}