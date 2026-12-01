using JobFinder.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobFinder.Infrastructure.Persistence.Configurations;

internal sealed class JobApplicationConfiguration : IEntityTypeConfiguration<JobApplication>
{
    public void Configure(EntityTypeBuilder<JobApplication> application)
    {
        application.ToTable("Applications", table =>
            table.HasCheckConstraint("CK_Applications_Status", "\"Status\" IN ('Draft', 'Sending', 'Sent', 'Failed', 'Cancelled')"));

        application.Property(a => a.Status).HasConversion<string>();

        application.HasOne<Job>().WithMany().HasForeignKey(a => a.JobId).OnDelete(DeleteBehavior.Cascade);
        application.HasIndex(a => a.JobId);
    }
}
