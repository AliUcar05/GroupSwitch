using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using GroupSwitch.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace GroupSwitch.Tests.Controllers;

public class GroupMembersPrivacyTests
{
    [Fact]
    public async Task Student_CanSeeCountsIncludingEmptyGroups_ButNotMemberNames()
    {
        using var factory = new TestApiFactory();
        await factory.SeedUsersAsync();
        var (groupWithStudent, emptyGroup) = await SeedTwoGroupsAsync(factory);
        using var client = await LoginAsync(factory, "bob");

        using var names = await client.GetAsync(
            $"/api/PedagogicalGroup/{groupWithStudent}/students");
        Assert.Equal(HttpStatusCode.Forbidden, names.StatusCode);

        using var counts = await client.GetAsync("/api/PedagogicalGroup/counts");
        Assert.Equal(HttpStatusCode.OK, counts.StatusCode);

        using var body = JsonDocument.Parse(await counts.Content.ReadAsStringAsync());
        var groups = body.RootElement.EnumerateArray().ToList();
        Assert.Contains(groups, g =>
            g.GetProperty("groupId").GetInt32() == groupWithStudent &&
            g.GetProperty("studentCount").GetInt32() == 1);
        Assert.Contains(groups, g =>
            g.GetProperty("groupId").GetInt32() == emptyGroup &&
            g.GetProperty("studentCount").GetInt32() == 0);
    }

    [Fact]
    public async Task Coordinator_CanViewMemberNames()
    {
        using var factory = new TestApiFactory();
        await factory.SeedUsersAsync();
        var (groupWithStudent, _) = await SeedTwoGroupsAsync(factory);
        using var client = await LoginAsync(factory, "coordinateur");

        using var names = await client.GetAsync(
            $"/api/PedagogicalGroup/{groupWithStudent}/students");
        Assert.Equal(HttpStatusCode.OK, names.StatusCode);
        var json = await names.Content.ReadAsStringAsync();
        Assert.Contains("Bob", json);
    }

    [Fact]
    public async Task GroupCounts_WithoutJwt_Returns401()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        using var counts = await client.GetAsync("/api/PedagogicalGroup/counts");
        Assert.Equal(HttpStatusCode.Unauthorized, counts.StatusCode);
    }

    private static async Task<(int FirstId, int EmptyId)> SeedTwoGroupsAsync(
        TestApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GroupSwitchDbContext>();
        var block = new StudyBlock { Name = "IODA B1" };
        var g1 = new PedagogicalGroup { Name = "IODA B1 - G1", Capacity = 10, StudyBlock = block };
        var g2 = new PedagogicalGroup { Name = "IODA B1 - G2", Capacity = 10, StudyBlock = block };
        db.PedagogicalGroups.AddRange(g1, g2);
        await db.SaveChangesAsync();
        db.Assignments.Add(new Assignment
        {
            StudentId = 1,
            GroupId = g1.Id,
            StudyBlockId = block.Id
        });
        await db.SaveChangesAsync();
        return (g1.Id, g2.Id);
    }

    private static async Task<HttpClient> LoginAsync(TestApiFactory factory, string username)
    {
        var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/Auth/login", new
        {
            Username = username,
            Password = "MotDePasseTest123!"
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", payload.RootElement.GetProperty("token").GetString());
        return client;
    }
}
