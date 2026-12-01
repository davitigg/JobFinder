using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace JobFinder.Infrastructure.Persistence;

public static class PersistenceServices
{
    public const string ConnectionStringName = "JobFinder";

    // Resolved when a command first opens the database, so install-browser, which runs with sudo, never creates a
    // data folder owned by root.
    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration) =>
        services.AddDbContext<JobFinderDbContext>(db => db.UseSqlite(ResolveConnectionString(configuration)));

    // A relative database path is taken from the repo root, because the app runs from there but
    // `dotnet ef` runs from the project folder; both must open the same file. SQLite won't create the folder.
    public static string ResolveConnectionString(IConfiguration configuration)
    {
        var builder = new SqliteConnectionStringBuilder(
            configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Missing ConnectionStrings:{ConnectionStringName}."));

        if (!Path.IsPathRooted(builder.DataSource))
            builder.DataSource = Path.Combine(FindRepoRoot(), builder.DataSource);

        Directory.CreateDirectory(Path.GetDirectoryName(builder.DataSource)!);
        return builder.ToString();
    }

    public static string DatabasePath(IConfiguration configuration) =>
        new SqliteConnectionStringBuilder(ResolveConnectionString(configuration)).DataSource;

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "JobFinder.sln")))
                return dir.FullName;
        }
        return Directory.GetCurrentDirectory();
    }
}
