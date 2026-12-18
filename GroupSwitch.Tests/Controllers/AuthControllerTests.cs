using GroupSwitch.Tests.Helpers;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace GroupSwitch.Tests.Controllers;

public class AuthControllerTests
{
    [Fact]
    public async Task Login_BadPassword_Returns401()
    {
        using var factory = new TestApiFactory();
        await factory.SeedUsersAsync();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/Auth/login",
            new { Username = "bob", Password = "incorrect" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_ValidPassword_ReturnsToken()
    {
        using var factory = new TestApiFactory();
        await factory.SeedUsersAsync();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/Auth/login",
            new { Username = "bob", Password = "MotDePasseTest123!" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("token").GetString()));
    }
}
