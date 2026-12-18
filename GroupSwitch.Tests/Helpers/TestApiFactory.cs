using GroupSwitch.Api.Controllers;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GroupSwitch.Tests.Helpers;

public class TestApiFactory : WebApplicationFactory<AuthController>
{
    private readonly string _dbFile = Path.Combine(
        Path.GetTempPath(), $"groupswitch-tests-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production"); // Evite la création automatique de Medol.

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "CleDeTestJWTUniquementNePasUtiliserEnProduction123456!",
                ["Jwt:Issuer"] = "GroupSwitch.Tests",
                ["Jwt:Audience"] = "GroupSwitch.Tests"
            });
        });

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<GroupSwitchDbContext>>();
            services.AddDbContext<GroupSwitchDbContext>(options =>
                options.UseSqlite($"Data Source={_dbFile}"));
        });
    }

    public async Task SeedUsersAsync()
    {
        using var scope = Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<GroupSwitchDbContext>();
        await context.Database.EnsureCreatedAsync();

        context.Students.Add(new Student
        {
            Id = 1,
            StudentNumber = "S001",
            FirstName = "Bob",
            LastName = "Test",
            Email = "bob@test.be"
        });
        await context.SaveChangesAsync();

        var users = scope.ServiceProvider.GetRequiredService<IUserService>();
        await users.CreateAsync("bob", "MotDePasseTest123!", "Student", 1);
        await users.CreateAsync("coordinateur", "MotDePasseTest123!", "Coordinator", null);
    }
}
