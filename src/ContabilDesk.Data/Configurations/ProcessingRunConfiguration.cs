using ContabilDesk.Core.Entities;
using ContabilDesk.Core.History;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ContabilDesk.Data.Configurations;

internal sealed class ProcessingRunConfiguration : IEntityTypeConfiguration<ProcessingRun>
{
    public void Configure(EntityTypeBuilder<ProcessingRun> builder)
    {
        builder.ToTable("ProcessingRuns");

        builder.HasKey(run => run.Id);

        builder.Property(run => run.Kind).HasConversion<string>().HasMaxLength(30);
        builder.Property(run => run.Origin).HasConversion<string>().HasMaxLength(10);
        builder.Property(run => run.Message).IsRequired().HasMaxLength(HistoryService.MessageMaxLength);

        builder.HasIndex(run => run.PeriodId);

        builder.HasOne<Period>().WithMany().HasForeignKey(run => run.PeriodId).OnDelete(DeleteBehavior.Restrict);
    }
}
