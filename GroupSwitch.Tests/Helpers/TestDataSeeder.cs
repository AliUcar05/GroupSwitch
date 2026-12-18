using GroupSwitch.Data.Context;
using GroupSwitch.Data.Models;

namespace GroupSwitch.Tests.Helpers;

public static class TestDataSeeder
{
    public static async Task SeedAsync(GroupSwitchDbContext context, int assignmentCount = 3)
    {
        context.StudyBlocks.Add(new StudyBlock { Id = 1, Name = "B1" });

        context.PedagogicalGroups.AddRange(
            new PedagogicalGroup { Id = 1, Name = "G1", Capacity = 1, StudyBlockId = 1 },
            new PedagogicalGroup { Id = 2, Name = "G2", Capacity = 1, StudyBlockId = 1 },
            new PedagogicalGroup { Id = 3, Name = "G3", Capacity = 1, StudyBlockId = 1 });

        context.Students.AddRange(
            new Student { Id = 1, StudentNumber = "S001", FirstName = "Bob", LastName = "Test", Email = "bob@test.be" },
            new Student { Id = 2, StudentNumber = "S002", FirstName = "Alice", LastName = "Test", Email = "alice@test.be" },
            new Student { Id = 3, StudentNumber = "S003", FirstName = "Cesar", LastName = "Test", Email = "cesar@test.be" });

        await context.SaveChangesAsync();

        for (int id = 1; id <= assignmentCount; id++)
        {
            context.Assignments.Add(new Assignment
            {
                Id = id,
                StudentId = id,
                GroupId = id,
                StudyBlockId = 1
            });
        }

        await context.SaveChangesAsync();
    }

    public static async Task AddSecondBlockAsync(GroupSwitchDbContext context)
    {
        context.StudyBlocks.Add(new StudyBlock { Id = 2, Name = "B2" });
        context.PedagogicalGroups.Add(new PedagogicalGroup
        {
            Id = 4,
            Name = "G1",
            Capacity = 20,
            StudyBlockId = 2
        });
        await context.SaveChangesAsync();
    }
}
