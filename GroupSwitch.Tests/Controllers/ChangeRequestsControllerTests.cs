using GroupSwitch.Tests.Helpers;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace GroupSwitch.Tests.Controllers;

public class ChangeRequestsControllerTests
{
    [Fact]
    public async Task GetStudents_WithoutToken_Returns401()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/Student");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ApplyExchange_WithStudentRole_Returns403()
    {
        using var factory = new TestApiFactory();
        await factory.SeedUsersAsync();
        using var client = factory.CreateClient();

        var login = await client.PostAsJsonAsync("/api/Auth/login",
            new { Username = "bob", Password = "MotDePasseTest123!" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        using var json = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var token = json.RootElement.GetProperty("token").GetString();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        var response = await client.PostAsJsonAsync("/api/Exchange/apply",
            new { RequestIds = new[] { 1, 2 } });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
