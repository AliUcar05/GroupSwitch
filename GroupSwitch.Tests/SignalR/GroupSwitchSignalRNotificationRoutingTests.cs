using GroupSwitch.Api.Hubs;
using GroupSwitch.Api.Services;
using GroupSwitch.Data.Models;
using GroupSwitch.Tests.Helpers;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Tests.SignalR;

/// <summary>
/// Confirms NotificationService publishes only to the authorized SignalR groups,
/// rather than Clients.All or another student's private group.
/// </summary>
public class GroupSwitchSignalRNotificationRoutingTests
{
    [Fact]
    public async Task RequestCreated_SendsOnlyToCoordinatorsAndConcernedStudent()
    {
        using var db = TestDbContextFactory.Create();
        await SeedRequestAsync(db);
        var hub = new RecordingHubContext();
        var service = new NotificationService(db, hub);

        await service.NotifyCreatedAsync(1);

        Assert.Equal(new[] { "coordinators", "student-1" }, hub.ClientsRecorder.GroupNames);
        Assert.DoesNotContain("student-2", hub.ClientsRecorder.GroupNames);
        Assert.False(hub.ClientsRecorder.BroadcastToAll);
        Assert.All(hub.ClientsRecorder.Messages, m =>
            Assert.Equal("NotificationReceived", m));
        Assert.Equal(2, await db.Notifications.CountAsync());
    }

    [Fact]
    public async Task RequestStatusChanged_SendsOnlyToConcernedStudentAndCoordinators()
    {
        using var db = TestDbContextFactory.Create();
        await SeedRequestAsync(db);
        var hub = new RecordingHubContext();
        var service = new NotificationService(db, hub);

        await service.NotifyStatusChangedAsync(1, "Accepted");

        Assert.Equal(new[] { "student-1", "coordinators" },
            hub.ClientsRecorder.GroupNames);
        Assert.DoesNotContain("student-2", hub.ClientsRecorder.GroupNames);
        Assert.False(hub.ClientsRecorder.BroadcastToAll);
        var notification = await db.Notifications.SingleAsync();
        Assert.Equal(1, notification.StudentId);
        Assert.False(notification.ForCoordinators);
    }

    [Fact]
    public async Task MissingRequest_DoesNotPublishAnySignalREvent()
    {
        using var db = TestDbContextFactory.Create();
        var hub = new RecordingHubContext();
        var service = new NotificationService(db, hub);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.NotifyCreatedAsync(999));

        Assert.Empty(hub.ClientsRecorder.GroupNames);
        Assert.Empty(hub.ClientsRecorder.Messages);
        Assert.False(hub.ClientsRecorder.BroadcastToAll);
    }

    private static async Task SeedRequestAsync(GroupSwitch.Data.Context.GroupSwitchDbContext db)
    {
        db.Students.Add(new Student
        {
            Id = 1,
            StudentNumber = "S001",
            FirstName = "Bob",
            LastName = "Test",
            Email = "bob@example.test"
        });
        db.StudyBlocks.Add(new StudyBlock { Id = 1, Name = "IODA B1" });
        db.PedagogicalGroups.AddRange(
            new PedagogicalGroup { Id = 1, StudyBlockId = 1, Name = "G1", Capacity = 10 },
            new PedagogicalGroup { Id = 2, StudyBlockId = 1, Name = "G2", Capacity = 10 });
        db.Assignments.Add(new Assignment
        {
            Id = 1,
            StudentId = 1,
            GroupId = 1,
            StudyBlockId = 1
        });
        db.ChangeRequests.Add(new ChangeRequest
        {
            Id = 1,
            AssignmentId = 1,
            StudyBlockId = 1,
            CurrentGroupId = 1,
            DesiredGroupId = 2,
            Reason = "Move to another group"
        });
        await db.SaveChangesAsync();
    }

    private sealed class RecordingHubContext : IHubContext<NotificationHub>
    {
        public RecordingHubClients ClientsRecorder { get; } = new();
        public IHubClients Clients => ClientsRecorder;
        public IGroupManager Groups { get; } = new NoopGroupManager();
    }

    private sealed class NoopGroupManager : IGroupManager
    {
        public Task AddToGroupAsync(string connectionId, string groupName,
            CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RemoveFromGroupAsync(string connectionId, string groupName,
            CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class RecordingHubClients : IHubClients
    {
        public List<string> GroupNames { get; } = new();
        public List<string> Messages { get; } = new();
        public bool BroadcastToAll { get; private set; }

        public IClientProxy All
        {
            get
            {
                BroadcastToAll = true;
                return new Recorder(Messages);
            }
        }

        public IClientProxy Group(string groupName)
        {
            GroupNames.Add(groupName);
            return new Recorder(Messages);
        }

        // Any non-group recipient is deliberately marked as unrestricted.
        // These methods are unused by the current NotificationService.
        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => All;
        public IClientProxy Client(string connectionId) => All;
        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => All;
        public IClientProxy GroupExcept(string groupName,
            IReadOnlyList<string> excludedConnectionIds) => All;
        public IClientProxy Groups(IReadOnlyList<string> groupNames) => All;
        public IClientProxy User(string userId) => All;
        public IClientProxy Users(IReadOnlyList<string> userIds) => All;
    }

    private sealed class Recorder : IClientProxy
    {
        private readonly List<string> _messages;
        public Recorder(List<string> messages) => _messages = messages;
        public Task SendCoreAsync(string method, object?[] args,
            CancellationToken cancellationToken = default)
        {
            _messages.Add(method);
            return Task.CompletedTask;
        }
    }
}
