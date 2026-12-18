using GroupSwitch.Api.Hubs;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Api.Services
{
    public class NotificationService
    {
        private readonly GroupSwitchDbContext _context;
        private readonly IHubContext<NotificationHub> _hub;

        public NotificationService(
            GroupSwitchDbContext context,
            IHubContext<NotificationHub> hub)
        {
            _context = context;
            _hub = hub;
        }

        public async Task NotifyCreatedAsync(int requestId)
        {
            var request = await _context.ChangeRequests
                .AsNoTracking()
                .Include(r => r.Assignment)
                .FirstAsync(r => r.Id == requestId);

            int studentId = request.Assignment.StudentId;

            _context.Notifications.AddRange(
                new Notification
                {
                    ForCoordinators = true,
                    ChangeRequestId = request.Id,
                    StudyBlockId = request.StudyBlockId,
                    Title = "New Change Request",
                    Message = $"A new change request #{request.Id} has been submitted."
                },
                new Notification
                {
                    StudentId = studentId,
                    ChangeRequestId = request.Id,
                    StudyBlockId = request.StudyBlockId,
                    Title = "Request Submitted",
                    Message = "Your change request has been submitted successfully."
                }
            );

            await _context.SaveChangesAsync();

            var data = new
            {
                requestId = request.Id,
                studyBlockId = request.StudyBlockId
            };

            await _hub.Clients.Group("coordinators")
                .SendAsync("NotificationReceived", data);

            await _hub.Clients.Group($"student-{studentId}")
                .SendAsync("NotificationReceived", data);
        }

        public async Task NotifyStatusChangedAsync(
            int requestId,
            string status)
        {
            var request = await _context.ChangeRequests
                .AsNoTracking()
                .Include(r => r.Assignment)
                .FirstAsync(r => r.Id == requestId);

            int studentId = request.Assignment.StudentId;

            string title = status == "Accepted"
                ? "Request Accepted"
                : "Request Rejected";

            string message = status == "Accepted"
                ? "Your change request has been accepted."
                : "Your change request has been rejected.";

            _context.Notifications.Add(new Notification
            {
                StudentId = studentId,
                ChangeRequestId = request.Id,
                StudyBlockId = request.StudyBlockId,
                Title = title,
                Message = message
            });

            await _context.SaveChangesAsync();

            var data = new
            {
                requestId = request.Id,
                studyBlockId = request.StudyBlockId
            };

            await _hub.Clients.Group($"student-{studentId}")
                .SendAsync("NotificationReceived", data);

            await _hub.Clients.Group("coordinators")
                .SendAsync("NotificationReceived", data);
        }
    }
}