using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GroupSwitch.Tests.Helpers;

namespace GroupSwitch.Tests.Controllers;

/// <summary>
/// Tests d'intégration : l'autorisation est évaluée par ASP.NET Core,
/// pas seulement par un attribut inspecté avec réflexion.
/// </summary>
public class GroupExportAuthorizationTests
{
    [Theory]
    [InlineData("/api/Csv/export/groups?studyBlockId=1")]
    [InlineData("/api/Csv/export/groups/pdf?studyBlockId=1")]
    public async Task Export_WithoutJwt_Returns401(string endpoint)
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(endpoint);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/Csv/export/groups?studyBlockId=1")]
    [InlineData("/api/Csv/export/groups/pdf?studyBlockId=1")]
    public async Task Export_StudentRole_Returns403(string endpoint)
    {
        using var factory = new TestApiFactory();
        await factory.SeedUsersAsync();
        using var client = factory.CreateClient();

        var login = await client.PostAsJsonAsync("/api/Auth/login",
            new { Username = "bob", Password = "MotDePasseTest123!" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var json = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var token = json.RootElement.GetProperty("token").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
        var response = await client.GetAsync(endpoint);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
