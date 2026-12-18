using GroupSwitch.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Tests.Helpers;

public static class TestDbContextFactory
{
    public static GroupSwitchDbContext Create()
    {
        var options = new DbContextOptionsBuilder<GroupSwitchDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;

        var context = new GroupSwitchDbContext(options);
        context.Database.OpenConnection();
        context.Database.EnsureCreated();
        return context;
    }
}
