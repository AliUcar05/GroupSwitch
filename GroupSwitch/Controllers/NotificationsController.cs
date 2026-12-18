using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace GroupSwitch.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Coordinator,Student")]
    public class NotificationsController : ControllerBase
    {
        private readonly GroupSwitchDbContext _context;

        public NotificationsController(GroupSwitchDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            bool isCoordinator = User.IsInRole("Coordinator");

            int.TryParse(
                User.FindFirst("studentId")?.Value,
                out int studentId);

            if (!isCoordinator && studentId <= 0)
                return Forbid();

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(userId))
                return Forbid();

            var notifications = await _context.Notifications
                .AsNoTracking()
                .Where(n =>
                    (isCoordinator && n.ForCoordinators) ||
                    (!isCoordinator && n.StudentId == studentId))
                .OrderByDescending(n => n.CreatedAt)
                .Take(100)
                .Select(n => new
                {
                    n.Id,
                    n.Title,
                    n.Message,
                    n.ChangeRequestId,
                    n.StudyBlockId,
                    n.CreatedAt,

                    IsRead = _context.NotificationReads.Any(r =>
                        r.NotificationId == n.Id &&
                        r.UserId == userId)
                })
                .ToListAsync();

            return Ok(notifications);
        }

        [HttpPut("{id}/read")]
        public async Task<IActionResult> MarkAsRead(int id)
        {
            bool isCoordinator = User.IsInRole("Coordinator");

            int.TryParse(
                User.FindFirst("studentId")?.Value,
                out int studentId);

            if (!isCoordinator && studentId <= 0)
                return Forbid();

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(userId))
                return Forbid();

            var notification = await _context.Notifications
                .FirstOrDefaultAsync(n =>
                    n.Id == id &&
                    ((isCoordinator && n.ForCoordinators) ||
                     (!isCoordinator && n.StudentId == studentId)));

            if (notification == null)
                return NotFound();

            bool alreadyRead = await _context.NotificationReads
                .AnyAsync(r =>
                    r.NotificationId == id &&
                    r.UserId == userId);

            if (!alreadyRead)
            {
                _context.NotificationReads.Add(new NotificationRead
                {
                    NotificationId = id,
                    UserId = userId,
                    ReadAt = DateTime.UtcNow
                });

                await _context.SaveChangesAsync();
            }

            return NoContent();
        }
    }
}