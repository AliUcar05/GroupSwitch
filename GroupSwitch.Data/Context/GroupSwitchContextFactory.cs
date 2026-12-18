using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace GroupSwitch.Data.Context
{
    public class GroupSwitchContextFactory : IDesignTimeDbContextFactory<GroupSwitchDbContext>
    {
        public GroupSwitchDbContext CreateDbContext(string[] args)
        {
            string working = Directory.GetCurrentDirectory();
            string[] candidates =
            {
                working,
                Path.Combine(working, "GroupSwitch"),
                Path.Combine(working, "GroupSwitch.Api"),
                Path.GetFullPath(Path.Combine(working, "..", "GroupSwitch"))
            };
            string apiPath = candidates.FirstOrDefault(p => File.Exists(Path.Combine(p, "appsettings.json")))
                ?? throw new InvalidOperationException("appsettings.json introuvable dans le dossier API GroupSwitch.");

            var config = new ConfigurationBuilder()
                .SetBasePath(apiPath)
                .AddJsonFile("appsettings.json")
                .Build();
            var connection = new SqliteConnectionStringBuilder(config.GetConnectionString("DefaultConnection"));
            if (!Path.IsPathRooted(connection.DataSource) && connection.DataSource != ":memory:")
                connection.DataSource = Path.Combine(apiPath, connection.DataSource);

            var builder = new DbContextOptionsBuilder<GroupSwitchDbContext>();
            builder.UseSqlite(connection.ToString());
            return new GroupSwitchDbContext(builder.Options);
        }
    }
}
