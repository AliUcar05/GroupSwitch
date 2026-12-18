using GroupSwitch.Business.Services;
using GroupSwitch.Data.Models;
using GroupSwitch.Tests.Helpers;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Tests.Services;

public class StudentServiceTests
{
    [Fact]
    public async Task Create_DuplicateStudentNumber_Refuse()
    {
        using var context = TestDbContextFactory.Create();
        await TestDataSeeder.SeedAsync(context, 0);

        var service = new StudentService(context);
        var student = new Student
        {
            StudentNumber = "S001",
            FirstName = "Autre",
            LastName = "Etudiant",
            Email = "autre@test.be"
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(student));
        Assert.Equal(3, await context.Students.CountAsync());
    }

    [Fact]
    public async Task Create_DuplicateEmail_Refuse()
    {
        using var context = TestDbContextFactory.Create();
        await TestDataSeeder.SeedAsync(context, 0);

        var service = new StudentService(context);
        var student = new Student
        {
            StudentNumber = "S999",
            FirstName = "Autre",
            LastName = "Etudiant",
            Email = "bob@test.be"
        };

        var exception = await Record.ExceptionAsync(() => service.CreateAsync(student));

        // Un refus métier ou une contrainte UNIQUE de SQLite conviennent.
        Assert.True(exception is InvalidOperationException or DbUpdateException,
            "Le projet accepte actuellement deux étudiants avec le même email : règle d'unicité à ajouter.");
    }
}
