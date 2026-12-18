using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using GroupSwitch.Api.Hubs;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using GroupSwitch.Tests.Helpers;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;

namespace GroupSwitch.Tests.SignalR;

/// <summary>
/// Tests the HTTP SignalR handshake and the hub's real group selection.
/// An arbitrary client-supplied studentId cannot choose the notification group.
/// </summary>
public class GroupSwitchSignalRSecurityTests
{
    [Fact]
    public async Task SignalR_NegotiateWithoutJwt_Returns401()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.PostAsync(
            "/hubs/notifications/negotiate?negotiateVersion=1", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SignalR_NegotiateWithInvalidJwt_Returns401()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", "invalid-token");

        using var response = await client.PostAsync(
            "/hubs/notifications/negotiate?negotiateVersion=1", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SignalR_NegotiateWithStudentJwt_Succeeds()
    {
        using var factory = new TestApiFactory();
        await factory.SeedUsersAsync();

        using var client = factory.CreateClient();

        using var login = await client.PostAsJsonAsync(
            "/api/Auth/login",
            new
            {
                Username = "bob",
                Password = "MotDePasseTest123!"
            });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        using var json = JsonDocument.Parse(
            await login.Content.ReadAsStringAsync());

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                json.RootElement.GetProperty("token").GetString());

        using var response = await client.PostAsync(
            "/hubs/notifications/negotiate?negotiateVersion=1", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task SignalR_StudentOnlyJoinsOwnGroup_NeverCoordinatorsOrOtherStudents()
    {
        var groups = new RecordingGroupManager();

        var hub = MakeHub(
            Principal("Student", "1"),
            groups);

        await hub.OnConnectedAsync();

        Assert.Equal(new[] { "student-1" }, groups.Added);

        Assert.DoesNotContain("student-2", groups.Added);
        Assert.DoesNotContain("coordinators", groups.Added);
    }

    [Fact]
    public async Task SignalR_CoordinatorOnlyJoinsCoordinatorsGroup()
    {
        var groups = new RecordingGroupManager();

        var hub = MakeHub(
            Principal("Coordinator", null),
            groups);

        await hub.OnConnectedAsync();

        Assert.Equal(new[] { "coordinators" }, groups.Added);

        Assert.DoesNotContain(
            groups.Added,
            g => g.StartsWith("student-"));
    }

    [Fact]
    public async Task SignalR_StudentWithoutStudentId_IsAbortedAndJoinsNoGroup()
    {
        var groups = new RecordingGroupManager();

        var context = new TestHubCallerContext(
            Principal("Student", null));

        var hub = new NotificationHub
        {
            Context = context,
            Groups = groups
        };

        await hub.OnConnectedAsync();

        Assert.True(context.WasAborted);
        Assert.Empty(groups.Added);
    }

    [Fact]
    public async Task Notifications_StudentSeesOnlyOwnNotifications_AndCannotReadOtherStudents()
    {
        using var factory = new TestApiFactory();

        await factory.SeedUsersAsync();
        await SeedNotificationsAsync(factory);

        using var client = await LoginAsync(factory, "bob");

        using var get = await client.GetAsync("/api/Notifications");

        Assert.Equal(HttpStatusCode.OK, get.StatusCode);

        using var json = JsonDocument.Parse(
            await get.Content.ReadAsStringAsync());

        var ids = json.RootElement
            .EnumerateArray()
            .Select(n => n.GetProperty("id").GetInt32())
            .ToArray();

        Assert.Equal(new[] { 1 }, ids);

        using var markSomeoneElse = await client.PutAsync(
            "/api/Notifications/2/read", null);

        using var markCoordinator = await client.PutAsync(
            "/api/Notifications/3/read", null);

        Assert.Equal(
            HttpStatusCode.NotFound,
            markSomeoneElse.StatusCode);

        Assert.Equal(
            HttpStatusCode.NotFound,
            markCoordinator.StatusCode);
    }

    [Fact]
    public async Task Notifications_CoordinatorSeesOnlyCoordinatorNotifications()
    {
        using var factory = new TestApiFactory();

        await factory.SeedUsersAsync();
        await SeedNotificationsAsync(factory);

        using var client = await LoginAsync(factory, "coordinateur");

        using var get = await client.GetAsync("/api/Notifications");

        Assert.Equal(HttpStatusCode.OK, get.StatusCode);

        using var json = JsonDocument.Parse(
            await get.Content.ReadAsStringAsync());

        var ids = json.RootElement
            .EnumerateArray()
            .Select(n => n.GetProperty("id").GetInt32())
            .ToArray();

        Assert.Equal(new[] { 3 }, ids);
    }

    private static NotificationHub MakeHub(
        ClaimsPrincipal principal,
        RecordingGroupManager groups)
    {
        return new NotificationHub
        {
            Context = new TestHubCallerContext(principal),
            Groups = groups
        };
    }

    private static ClaimsPrincipal Principal(
        string role,
        string? studentId)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, "user-1"),
            new(ClaimTypes.Role, role)
        };

        if (studentId != null)
        {
            claims.Add(new Claim("studentId", studentId));
        }

        return new ClaimsPrincipal(
            new ClaimsIdentity(claims, "test"));
    }

    private static async Task<HttpClient> LoginAsync(
        TestApiFactory factory,
        string username)
    {
        var client = factory.CreateClient();

        using var login = await client.PostAsJsonAsync(
            "/api/Auth/login",
            new
            {
                Username = username,
                Password = "MotDePasseTest123!"
            });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        using var json = JsonDocument.Parse(
            await login.Content.ReadAsStringAsync());

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                json.RootElement.GetProperty("token").GetString());

        return client;
    }

    private static async Task SeedNotificationsAsync(
        TestApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<GroupSwitchDbContext>();

        db.Notifications.AddRange(
            new Notification
            {
                Id = 1,
                StudentId = 1,
                ChangeRequestId = 11,
                StudyBlockId = 1,
                Title = "For Bob",
                Message = "Private notification"
            },
            new Notification
            {
                Id = 2,
                StudentId = 2,
                ChangeRequestId = 12,
                StudyBlockId = 1,
                Title = "For Alice",
                Message = "Private notification"
            },
            new Notification
            {
                Id = 3,
                ForCoordinators = true,
                ChangeRequestId = 13,
                StudyBlockId = 1,
                Title = "For coordinator",
                Message = "Coordinator notification"
            });

        await db.SaveChangesAsync();
    }

    private sealed class RecordingGroupManager : IGroupManager
    {
        public List<string> Added { get; } = new();

        public Task AddToGroupAsync(
            string connectionId,
            string groupName,
            CancellationToken cancellationToken = default)
        {
            Added.Add(groupName);
            return Task.CompletedTask;
        }

        public Task RemoveFromGroupAsync(
            string connectionId,
            string groupName,
            CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }
    }

    private sealed class TestHubCallerContext : HubCallerContext
    {
        public TestHubCallerContext(ClaimsPrincipal principal)
        {
            User = principal;
        }

        public bool WasAborted { get; private set; }

        public override string ConnectionId => "connection-test";

        public override string? UserIdentifier =>
            User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        public override ClaimsPrincipal? User { get; }

        // Correction CS0546 : propriété sans setter
        public override IDictionary<object, object?> Items { get; } =
            new Dictionary<object, object?>();

        public override IFeatureCollection Features { get; } =
            new FeatureCollection();

        public override CancellationToken ConnectionAborted =>
            CancellationToken.None;

        public override void Abort()
        {
            WasAborted = true;
        }
    }
}