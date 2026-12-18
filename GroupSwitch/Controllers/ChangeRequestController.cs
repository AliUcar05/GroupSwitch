using GroupSwitch.Api.Services;
using GroupSwitch.Api.DTOs;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Business.Models;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroupSwitch.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class ChangeRequestController : ControllerBase
    {
        private readonly IChangeRequestService _service;
        private readonly NotificationService _notifications;
        private readonly ILogger<ChangeRequestController> _logger;

        public ChangeRequestController(
            IChangeRequestService service,
            NotificationService notifications,
            ILogger<ChangeRequestController> logger)
        {
            _service = service;
            _notifications = notifications;
            _logger = logger;
        }

        [HttpGet]
        [Authorize(Roles = "Coordinator")]
        [ProducesResponseType(typeof(List<ChangeRequestResponse>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAll()
        {
            var items = await _service.GetAllAsync();

            return Ok(items.Select(item => ToResponse(item)).ToList());
        }

        [HttpGet("{id}")]
        [Authorize(Roles = "Coordinator")]
        [ProducesResponseType(typeof(ChangeRequestResponse), StatusCodes.Status200OK)]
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

        [HttpGet("pending")]
        [Authorize(Roles = "Coordinator")]
        [ProducesResponseType(typeof(List<ChangeRequestResponse>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetPending()
        {
            var items = await _service.GetPendingAsync();

            return Ok(items.Select(item => ToResponse(item)).ToList());
        }

        [HttpGet("mine")]
        [Authorize(Roles = "Student")]
        [ProducesResponseType(typeof(List<ChangeRequestResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetMine()
        {
            var claim = User.FindFirst("studentId")?.Value;

            if (!int.TryParse(claim, out int studentId))
            {
                return Forbid();
            }

            var items = await _service.GetByStudentAsync(studentId);

            return Ok(items.Select(item => ToResponse(item)).ToList());
        }

        [HttpPost]
        [Authorize(Roles = "Student")]
        [ProducesResponseType(typeof(ChangeRequestResponse), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> Create([FromBody] ChangeRequestRequest request)
        {
            var claim = User.FindFirst("studentId")?.Value;

            if (!int.TryParse(claim, out int studentId))
            {
                return Forbid();
            }

            try
            {
                var created = await _service.CreateAsync(
                    studentId,
                    request.AssignmentId,
                    request.DesiredGroupId,
                    request.Reason);

                await SendNotificationAsync(created.Id);

                return StatusCode(
                    StatusCodes.Status201Created,
                    ToResponse(created));
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("{id}/timetable")]
        [Authorize(Roles = "Coordinator")]
        public async Task<IActionResult> CheckTimetable(int id)
        {
            try
            {
                var result = await _service.CheckTimetableAsync(id);

                if (result == null)
                {
                    return NotFound();
                }

                return Ok(new
                {
                    status = result.Status.ToString(),
                    message = result.Reason,
                    canOverride = result.Status == TimetableStatus.Conflict
                });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpPut("{id}/accept")]
        [Authorize(Roles = "Coordinator")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Accept(
            int id,
            [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)]
            AcceptChangeRequestDto? body)
        {
            try
            {
                var result = await _service.CheckTimetableAsync(id);

                if (result == null)
                {
                    return NotFound();
                }

                bool accepted = await _service.AcceptAsync(
                    id,
                    body?.AllowConflict ?? false,
                    body?.Justification);

                if (!accepted)
                {
                    return NotFound();
                }

                await SendNotificationAsync(id, "Accepted");

                bool conflict = result.Status == TimetableStatus.Conflict;

                return Ok(new
                {
                    message = conflict
                        ? "Request accepted by the coordinator despite a timetable conflict."
                        : "Request accepted.",

                    timetableStatus = result.Status.ToString(),

                    warning = conflict ? result.Reason : null,

                    justification = conflict ? body?.Justification : null
                });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpPut("{id}/reject")]
        [Authorize(Roles = "Coordinator")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Reject(int id)
        {
            try
            {
                bool rejected = await _service.RejectAsync(id);

                if (!rejected)
                {
                    return NotFound();
                }

                await SendNotificationAsync(id, "Refused");

                return NoContent();
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        // Envoi des notifications avec gestion des erreurs
        private async Task SendNotificationAsync(int requestId, string? status = null)
        {
            try
            {
                if (status == null)
                {
                    await _notifications.NotifyCreatedAsync(requestId);
                }
                else
                {
                    await _notifications.NotifyStatusChangedAsync(requestId, status);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Notification failed for request {RequestId}",
                    requestId);
            }
        }

        private static ChangeRequestResponse ToResponse(ChangeRequest item)
        {
            return new ChangeRequestResponse
            {
                Id = item.Id,
                AssignmentId = item.AssignmentId,
                StudyBlockId = item.StudyBlockId,
                CurrentGroupId = item.CurrentGroupId,
                DesiredGroupId = item.DesiredGroupId,
                Reason = item.Reason,
                Status = item.Status.ToString()
            };
        }
    }
}