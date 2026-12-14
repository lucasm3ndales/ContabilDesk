using ContabilDesk.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ContabilDesk.Data.Configurations;

internal sealed class IssueConfiguration : IEntityTypeConfiguration<Issue>
{
    public void Configure(EntityTypeBuilder<Issue> builder)
    {
        builder.ToTable("Issues");

        builder.HasKey(issue => issue.Id);

        builder.Property(issue => issue.Area).HasConversion<string>().HasMaxLength(20);
        builder.Property(issue => issue.Severity).HasConversion<string>().HasMaxLength(10);
        builder.Property(issue => issue.Code).IsRequired().HasMaxLength(40);
        builder.Property(issue => issue.Description).IsRequired().HasMaxLength(500);
        builder.Property(issue => issue.Note).IsRequired().HasMaxLength(500);

        builder.Ignore(issue => issue.IsUntouched);

        builder.HasIndex(issue => issue.PeriodId);

        builder.HasOne<Period>().WithMany().HasForeignKey(issue => issue.PeriodId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Document>().WithMany().HasForeignKey(issue => issue.DocumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StatementEntry>().WithMany().HasForeignKey(issue => issue.StatementEntryId).OnDelete(DeleteBehavior.SetNull);
    }
}
