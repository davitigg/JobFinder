using JobFinder.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobFinder.Infrastructure.Persistence.Configurations;

internal sealed class JobConfiguration : IEntityTypeConfiguration<Job>
{
    public void Configure(EntityTypeBuilder<Job> job)
    {
        job.HasIndex(j => new { j.Source, j.SourceId }).IsUnique();

        // Score is required inside Assessment, so a NULL score column means "not scored yet".
        job.OwnsOne(j => j.Assessment);
        job.ToTable(table =>
        {
            table.HasCheckConstraint("CK_Jobs_Score", "\"Assessment_Score\" BETWEEN 0 AND 100");
            table.HasCheckConstraint("CK_Jobs_ScoreFailures", "\"ScoreFailures\" >= 0");
        });
    }
}
