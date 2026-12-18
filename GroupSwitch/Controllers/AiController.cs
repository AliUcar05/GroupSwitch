using GroupSwitch.Business.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace GroupSwitch.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Coordinator")]
    public class AiController : ControllerBase
    {
        private readonly IAiAnalysisService _aiService;

        public AiController(IAiAnalysisService aiService)
        {
            _aiService = aiService;
        }

        [HttpPost("analyze")]
        public async Task<IActionResult> Analyze(
            [FromBody] AnalyzeRequest request)
        {
            if (request == null ||
                string.IsNullOrWhiteSpace(request.Motif))
            {
                return BadRequest(new
                {
                    message = "The request reason is required."
                });
            }

            try
            {
                // Envoyer le motif à Groq
                var analysis = await _aiService.AnalyzeAsync(
                    request.Motif);

                // Retourner le résultat
                return Ok(analysis);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new
                {
                    message = ex.Message
                });
            }
            catch (HttpRequestException)
            {
                return StatusCode(503, new
                {
                    message = "The AI service is unavailable."
                });
            }
            catch (TaskCanceledException)
            {
                return StatusCode(503, new
                {
                    message = "The AI service request timed out."
                });
            }
            catch (JsonException)
            {
                return StatusCode(503, new
                {
                    message = "The AI service returned an invalid response."
                });
            }
            catch (InvalidOperationException)
            {
                return StatusCode(503, new
                {
                    message = "The AI service is not configured correctly."
                });
            }
        }
    }

    public class AnalyzeRequest
    {
        public string Motif { get; set; } = string.Empty;
    }
}