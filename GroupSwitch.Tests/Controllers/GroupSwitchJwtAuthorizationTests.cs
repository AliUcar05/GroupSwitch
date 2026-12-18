using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using GroupSwitch.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace GroupSwitch.Tests.Controllers;

/// <summary>
/// Real HTTP integration tests: ASP.NET Core performs the authentication and
/// authorization. No fake user or authentication handler bypasses JWT validation.
/// </summary>
public class GroupSwitchJwtAuthorizationTests
{
    private const string TestKey = "CleDeTestJWTUniquementNePasUtiliserEnProduction123456!";
    private const string Issuer = "GroupSwitch.Tests";
    private const string Audience = "GroupSwitch.Tests";
    private const string TestPassword = "MotDePasseTest123!";

    [Theory]
    [InlineData("/api/Student")]
    [InlineData("/api/ChangeRequest")]
    [InlineData("/api/Notifications")]
    [InlineData("/api/Csv/export/groups?studyBlockId=1")]
    public async Task ProtectedEndpoint_WithoutJwt_Returns401(string path)
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task InvalidJwt_Returns401()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", "invalid.jwt.token");

        using var response = await client.GetAsync("/api/Student");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ExpiredJwt_WithCorrectSignature_Returns401()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateJwt("Student", TestKey,
                DateTime.UtcNow.AddHours(-2), DateTime.UtcNow.AddMinutes(-1)));

        using var response = await client.GetAsync("/api/Student");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ForgedCoordinatorJwt_SignedWithDifferentKey_Returns401()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateJwt("Coordinator",
                "AnotherCompletelyDifferentJwtSigningKeyTest1234567890!",
                DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(15)));

        using var response = await client.GetAsync("/api/Student");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/Student")]
    [InlineData("/api/ChangeRequest")]
    [InlineData("/api/ChangeRequest/pending")]
    [InlineData("/api/StudentActivity")]
    public async Task Student_CannotReadCoordinatorResources(string path)
    {
        using var factory = new TestApiFactory();
        await factory.SeedUsersAsync();
        using var client = await LoggedInAsync(factory, "bob");

        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Student_CannotCreateCoordinatorAccount_ByManipulatingRole()
    {
        using var factory = new TestApiFactory();
        await factory.SeedUsersAsync();
        using var client = await LoggedInAsync(factory, "bob");

        using var response = await client.PostAsJsonAsync("/api/User", new
        {
            Username = "fake_admin",
            Password = TestPassword,
            Role = "Coordinator",
            StudentId = (int?)null
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GroupSwitchDbContext>();
        Assert.False(await db.Users.AnyAsync(u => u.Username == "fake_admin"));
    }

    [Fact]
    public async Task Student_CannotImportStudents_UsingDirectApiCall()
    {
        using var factory = new TestApiFactory();
        await factory.SeedUsersAsync();
        using var client = await LoggedInAsync(factory, "bob");

        using var form = new MultipartFormDataContent();
        using var csv = new ByteArrayContent(Encoding.UTF8.GetBytes(
            "StudentNumber;FirstName;LastName;Email\nX1;A;B;a@b.be\n"));
        form.Add(csv, "file", "students.csv");

        using var response = await client.PostAsync("/api/Csv/import/students", form);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Student_CannotAcceptOrRejectAnyChangeRequest()
    {
        using var factory = new TestApiFactory();
        await factory.SeedUsersAsync();
        using var client = await LoggedInAsync(factory, "bob");

        using var accept = await client.PutAsJsonAsync("/api/ChangeRequest/999/accept",
            new { AllowConflict = false });
        using var reject = await client.PutAsync("/api/ChangeRequest/999/reject", null);

        Assert.Equal(HttpStatusCode.Forbidden, accept.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, reject.StatusCode);
    }

    [Fact]
    public async Task Student_CannotViewOtherStudentActivityList()
    {
        using var factory = new TestApiFactory();
        await factory.SeedUsersAsync();  // Bob owns studentId=1.
        using var client = await LoggedInAsync(factory, "bob");

        using var own = await client.GetAsync("/api/StudentActivity/student/1");
        using var other = await client.GetAsync("/api/StudentActivity/student/2");

        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, other.StatusCode);
    }

    [Fact]
    public async Task Student_CannotCreateRequestForAnotherStudentsAssignment()
    {
        using var factory = new TestApiFactory();
        await factory.SeedUsersAsync();
        var data = await SeedRequestsOfTwoStudentsAsync(factory);
        using var client = await LoggedInAsync(factory, "bob");

        using var response = await client.PostAsJsonAsync("/api/ChangeRequest", new
        {
            AssignmentId = data.AliceAssignmentId,
            DesiredGroupId = data.OtherGroupId,
            Reason = "Trying to modify another student's assignment"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GroupSwitchDbContext>();
        Assert.Equal(2, await db.ChangeRequests.CountAsync());
    }

    [Fact]
    public async Task Student_MineContainsOnlyOwnRequests_NotOtherStudents()
    {
        using var factory = new TestApiFactory();
        await factory.SeedUsersAsync();
        var data = await SeedRequestsOfTwoStudentsAsync(factory);
        using var client = await LoggedInAsync(factory, "bob");

        using var response = await client.GetAsync("/api/ChangeRequest/mine");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var ids = json.RootElement.EnumerateArray()
            .Select(x => x.GetProperty("id").GetInt32()).ToArray();
        Assert.Contains(data.BobRequestId, ids);
        Assert.DoesNotContain(data.AliceRequestId, ids);
        Assert.Single(ids);
    }

    [Fact]
    public async Task Coordinator_CanReadProtectedStudentsEndpoint()
    {
        using var factory = new TestApiFactory();
        await factory.SeedUsersAsync();
        using var client = await LoggedInAsync(factory, "coordinateur");

        using var response = await client.GetAsync("/api/Student");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<HttpClient> LoggedInAsync(TestApiFactory factory, string username)
    {
        var client = factory.CreateClient();
        using var login = await client.PostAsJsonAsync("/api/Auth/login",
            new { Username = username, Password = TestPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var json = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var token = json.RootElement.GetProperty("token").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static string CreateJwt(string role, string secret, DateTime notBefore, DateTime expiry)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "1"),
            new Claim(ClaimTypes.Name, "bob"),
            new Claim(ClaimTypes.Role, role),
            new Claim("studentId", "1")
        };
        var jwt = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            notBefore: notBefore,
            expires: expiry,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
                SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    private static async Task<(int BobRequestId, int AliceRequestId,
        int AliceAssignmentId, int OtherGroupId)> SeedRequestsOfTwoStudentsAsync(TestApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GroupSwitchDbContext>();
        db.Students.Add(new Student
        {
            Id = 2,
            StudentNumber = "S002",
            FirstName = "Alice",
            LastName = "Test",
            Email = "alice@test.be"
        });
        db.StudyBlocks.Add(new StudyBlock { Id = 1, Name = "IODA B1" });
        db.PedagogicalGroups.AddRange(
            new PedagogicalGroup { Id = 9, Name = "IODA B1 - G1", StudyBlockId = 1, Capacity = 30 },
            new PedagogicalGroup { Id = 10, Name = "IODA B1 - G2", StudyBlockId = 1, Capacity = 30 });
        db.Assignments.AddRange(
            new Assignment { Id = 1, StudentId = 1, GroupId = 9, StudyBlockId = 1 },
            new Assignment { Id = 2, StudentId = 2, GroupId = 10, StudyBlockId = 1 });
        db.ChangeRequests.AddRange(
            new ChangeRequest
            {
                Id = 1,
                AssignmentId = 1,
                StudyBlockId = 1,
                CurrentGroupId = 9,
                DesiredGroupId = 10,
                Reason = "Bob's request"
            },
            new ChangeRequest
            {
                Id = 2,
                AssignmentId = 2,
                StudyBlockId = 1,
                CurrentGroupId = 10,
                DesiredGroupId = 9,
                Reason = "Alice's request"
            });
        await db.SaveChangesAsync();
        return (1, 2, 2, 9);
    }
}
