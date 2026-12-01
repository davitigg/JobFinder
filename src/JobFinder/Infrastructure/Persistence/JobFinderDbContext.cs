using JobFinder.Domain;
using Microsoft.EntityFrameworkCore;

namespace JobFinder.Infrastructure.Persistence;

public sealed class JobFinderDbContext(DbContextOptions<JobFinderDbContext> options) : DbContext(options)
{
    public DbSet<Job> Jobs => Set<Job>();

    public DbSet<StoredSetting> Settings => Set<StoredSetting>();

    public DbSet<JobApplication> Applications => Set<JobApplication>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(JobFinderDbContext).Assembly);
}
