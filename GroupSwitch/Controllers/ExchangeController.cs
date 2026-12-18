using GroupSwitch.Api.Services;
using GroupSwitch.Api.DTOs;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Business.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroupSwitch.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Coordinator")]
    public class ExchangeController : ControllerBase
    {
        private readonly IExchangeService _service;
        private readonly NotificationService _notifications;
        private readonly ILogger<ExchangeController> _logger;

        public ExchangeController(
            IExchangeService service,
            NotificationService notifications,
            ILogger<ExchangeController> logger)
        {
            _service = service;
            _notifications = notifications;
            _logger = logger;
        }

        [HttpGet("cycles/{studyBlockId}")]
        [ProducesResponseType(typeof(List<ExchangeProposal>), StatusCodes.Status200OK)]
        public async Task<IActionResult> FindCycles(int studyBlockId)
        {
            var proposals = await _service.FindCyclesAsync(studyBlockId);

            return Ok(proposals);
        }

        [HttpPost("apply")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Apply([FromBody] ExchangeApplyRequest request)
        {
            try
            {
                await _service.ApplyCycleAsync(
                    request.RequestIds,
                    request.AllowConflict,
                    request.Justification);

                // Notifications après la validation de l'échange
                foreach (var requestId in request.RequestIds.Distinct())
                {
                    try
                    {
                        await _notifications.NotifyStatusChangedAsync(
                            requestId,
                            "Accepted");
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(
                            ex,
                            "Notification failed for request {RequestId}",
                            requestId);
                    }
                }

                return Ok(new
                {
                    message = request.AllowConflict
                        ? "Exchange applied after explicit approval by the coordinator."
                        : "Exchange applied."
                });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }
    }
}