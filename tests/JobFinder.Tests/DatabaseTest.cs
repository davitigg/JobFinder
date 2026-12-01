using JobFinder.Domain;
using JobFinder.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace JobFinder.Tests;

// Runs the real migrations on in-memory SQLite, so tests check the provider's SQL.
public abstract class DatabaseTest : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    protected JobFinderDbContext Db { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        Db = Fresh();
        await Db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await Db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    protected async Task SaveAsync(params Job[] jobs)
    {
        Db.Jobs.AddRange(jobs);
        await Db.SaveChangesAsync();
    }

    // A new context reads what was saved instead of what Db still tracks.
    protected JobFinderDbContext Fresh() =>
        new(new DbContextOptionsBuilder<JobFinderDbContext>().UseSqlite(_connection).Options);
}
