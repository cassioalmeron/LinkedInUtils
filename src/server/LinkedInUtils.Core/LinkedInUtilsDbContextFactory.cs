using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LinkedInUtils.Core;

/// <summary>
/// Used only by the EF Core tools (dotnet ef) to generate migrations, which never connect to the database.
/// It configures only the Npgsql provider, with no connection string. Migrations are applied by the app
/// at startup (Database.MigrateAsync); the real connection string is read only in Program.cs.
/// </summary>
public class LinkedInUtilsDbContextFactory : IDesignTimeDbContextFactory<LinkedInUtilsDbContext>
{
    public LinkedInUtilsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<LinkedInUtilsDbContext>()
            .UseNpgsql()
            .Options;

        return new LinkedInUtilsDbContext(options);
    }
}
