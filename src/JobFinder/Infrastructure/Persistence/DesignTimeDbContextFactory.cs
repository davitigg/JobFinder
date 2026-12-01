using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace JobFinder.Infrastructure.Persistence;

// Lets `dotnet ef` build the context from the same appsettings.json without starting the CLI.
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<JobFinderDbContext>
{
    public JobFinderDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json")
            .Build();

        return new JobFinderDbContext(new DbContextOptionsBuilder<JobFinderDbContext>()
            .UseSqlite(PersistenceServices.ResolveConnectionString(configuration))
            .Options);
    }
}
