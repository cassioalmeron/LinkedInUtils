using LinkedInUtils.Core;
using Microsoft.EntityFrameworkCore;

namespace LinkedInUtils.Tests.Mocks;

internal class TestDbContext : LinkedInUtilsDbContext
{
    private static int _count;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.UseInMemoryDatabase($"Virtual-Database-Name-{Interlocked.Increment(ref _count)}")
            .EnableSensitiveDataLogging()
            .EnableDetailedErrors();
}
